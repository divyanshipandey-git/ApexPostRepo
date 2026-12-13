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

        switch (value)
        {
            case ScalarValue { Value: string text }:
                var scrubbed = ScrubText(text);
                return ReferenceEquals(scrubbed, text) || scrubbed == text ? value : new ScalarValue(scrubbed);

            case StructureValue structure:
                var changed = false;
                var members = new List<LogEventProperty>(structure.Properties.Count);
                foreach (var p in structure.Properties)
                {
                    var c = Clean(p.Name, p.Value);
                    changed |= !ReferenceEquals(c, p.Value);
                    members.Add(ReferenceEquals(c, p.Value) ? p : new LogEventProperty(p.Name, c));
                }
                return changed ? new StructureValue(members, structure.TypeTag) : value;

            case SequenceValue sequence:
                var items = sequence.Elements.Select(e => Clean(string.Empty, e)).ToArray();
                return items.Where((c, i) => !ReferenceEquals(c, sequence.Elements[i])).Any() ? new SequenceValue(items) : value;

            case DictionaryValue dictionary:
                var pairs = dictionary.Elements.Select(kv =>
                    new KeyValuePair<ScalarValue, LogEventPropertyValue>(kv.Key,
                        kv.Key.Value is string key && SensitiveName().IsMatch(key) ? new ScalarValue(Mask) : Clean(string.Empty, kv.Value))).ToArray();
                return new DictionaryValue(pairs);

            default:
                return value;
        }
    }
}
