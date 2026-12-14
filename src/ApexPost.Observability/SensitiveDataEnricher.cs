using System.Text.RegularExpressions;
using Serilog.Core;
using Serilog.Events;

namespace ApexPost.Observability;

/// <summary>
/// Last line of defence against sensitive data in logs. It runs on every event, before any sink, and
/// (1) replaces the value of any property whose NAME looks sensitive (password, token, api key, authorization,
/// signature, recipient name/phone/address, notes, GPS ...), including inside destructured objects, and
/// (2) scrubs JWT-shaped and "Bearer ..." text from string VALUES.
/// Conventions still apply: do not log secrets or personal data in the first place.
/// </summary>
public sealed partial class SensitiveDataEnricher : ILogEventEnricher
{
    public const string Mask = "***";

    [GeneratedRegex(@"(password|passwd|pwd|secret|token|apikey|api-key|api_key|authorization|signingkey|connectionstring|credential|signature|recipient(name|phone|address)|(street|home|postal|mailing)address|phone|e-?mail|notes|latitude|longitude)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SensitiveName();

    [GeneratedRegex(@"eyJ[A-Za-z0-9_-]{5,}\.[A-Za-z0-9_-]{5,}\.[A-Za-z0-9_-]*", RegexOptions.CultureInvariant)]
    private static partial Regex JwtShape();

    [GeneratedRegex(@"(?i)\b(bearer|basic)\s+[A-Za-z0-9._~+/=-]{8,}", RegexOptions.CultureInvariant)]
    private static partial Regex AuthScheme();

    [GeneratedRegex(@"(?i)(password|pwd|apikey|api_key|secret|signingkey)\s*=\s*[^;\s]+", RegexOptions.CultureInvariant)]
    private static partial Regex KeyValueSecret();

    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        foreach (var property in logEvent.Properties.ToArray())
        {
            var cleaned = Clean(property.Key, property.Value);
            if (!ReferenceEquals(cleaned, property.Value))
            {
                logEvent.AddOrUpdateProperty(new LogEventProperty(property.Key, cleaned));
            }
        }
    }

    /// <summary>Exposed so other code (and tests) can scrub plain strings with the same rules.</summary>
    public static string ScrubText(string text) =>
        KeyValueSecret().Replace(AuthScheme().Replace(JwtShape().Replace(text, Mask), m => $"{m.Groups[1].Value} {Mask}"), m => $"{m.Value[..m.Value.IndexOf('=')]}={Mask}");

    private static LogEventPropertyValue Clean(string name, LogEventPropertyValue value)
    {
        if (name.Length > 0 && SensitiveName().IsMatch(name)) return new ScalarValue(Mask);

        return value switch
        {
            ScalarValue { Value: string text } => CleanText(value, text),
            StructureValue structure => CleanStructure(structure, value),
            SequenceValue sequence => CleanSequence(sequence, value),
            DictionaryValue dictionary => CleanDictionary(dictionary),
            _ => value
        };
    }

    private static LogEventPropertyValue CleanText(LogEventPropertyValue original, string text)
    {
        var scrubbed = ScrubText(text);
        return scrubbed == text ? original : new ScalarValue(scrubbed);
    }

    private static LogEventPropertyValue CleanStructure(StructureValue structure, LogEventPropertyValue original)
    {
        var changed = false;
        var members = new List<LogEventProperty>(structure.Properties.Count);
        foreach (var p in structure.Properties)
        {
            var c = Clean(p.Name, p.Value);
            var same = ReferenceEquals(c, p.Value);
            changed |= !same;
            members.Add(same ? p : new LogEventProperty(p.Name, c));
        }

        return changed ? new StructureValue(members, structure.TypeTag) : original;
    }

    private static LogEventPropertyValue CleanSequence(SequenceValue sequence, LogEventPropertyValue original)
    {
        var items = sequence.Elements.Select(e => Clean(string.Empty, e)).ToArray();
        return items.Where((c, i) => !ReferenceEquals(c, sequence.Elements[i])).Any() ? new SequenceValue(items) : original;
    }

    private static LogEventPropertyValue CleanDictionary(DictionaryValue dictionary)
    {
        var pairs = dictionary.Elements.Select(kv =>
            new KeyValuePair<ScalarValue, LogEventPropertyValue>(kv.Key,
                kv.Key.Value is string key && SensitiveName().IsMatch(key) ? new ScalarValue(Mask) : Clean(string.Empty, kv.Value))).ToArray();
        return new DictionaryValue(pairs);
    }
}
