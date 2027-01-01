using Couchbase.Lite;

namespace ApexPost.Branch.Data;

/// <summary>Small helpers so the repositories read optional values the same way.</summary>
internal static class DocumentReading
{
    public static string? OptionalString(this Document doc, string key) => doc.Contains(key) ? doc.GetString(key) : null;

    public static double? OptionalDouble(this Document doc, string key) => doc.Contains(key) && doc.GetValue(key) is not null ? doc.GetDouble(key) : null;

    public static DateTimeOffset? OptionalDate(this Document doc, string key) => doc.Contains(key) && doc.GetValue(key) is not null ? doc.GetDate(key) : null;

    public static IMutableDictionary SetOptional(this IMutableDictionary doc, string key, string? value) => value is null ? doc.Remove(key) : doc.SetString(key, value);

    public static IMutableDictionary SetOptional(this IMutableDictionary doc, string key, double? value) => value is null ? doc.Remove(key) : doc.SetDouble(key, value.Value);

    public static IMutableDictionary SetOptional(this IMutableDictionary doc, string key, DateTimeOffset? value) => value is null ? doc.Remove(key) : doc.SetDate(key, value.Value);

    /// <summary>Ends a chain of setters: the chain starts with a <see cref="MutableDocument"/>, so the cast cannot fail.</summary>
    public static MutableDocument Done(this IMutableDictionary doc) => (MutableDocument)doc;
}
