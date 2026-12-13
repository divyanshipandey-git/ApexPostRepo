using System.Text.Json;
using System.Text.Json.Serialization;
using Couchbase.Lite;
using Couchbase.Lite.Query;
using Microsoft.Extensions.Logging;
using ApexPost.Courier.Domain;
using ApexPost.Courier.Offline.Security;

namespace ApexPost.Courier.Offline.Persistence;

/// <summary>
/// Couchbase Lite implementation of IScanRepository.
/// </summary>
public sealed class CouchbaseScanRepository : IScanRepository
{
    private readonly CourierDatabase _database;
    private readonly JsonSerializerOptions _jsonOptions;
    private readonly ILogger<CouchbaseScanRepository>? _logger;
    private readonly IFieldProtector? _protector;

    /// <summary>Document fields that hold free text which may contain personal data; they are encrypted when a protector is supplied.</summary>
    private static readonly string[] SensitiveFields = ["notes", "location"];

    // SQL++ statements. Every value is bound through a named parameter ($name), never concatenated.
    // "_default" is the Couchbase Lite default collection.
    private const string SelectAllSql =
        "SELECT * FROM _default AS s";

    private const string SelectByTrackingNumberSql =
        "SELECT * FROM _default AS s WHERE s.trackingNumber = $trackingNumber ORDER BY s.scannedAtUtc ASC";

    private const string SelectBySyncStatusSql =
        "SELECT * FROM _default AS s WHERE s.syncStatus = $syncStatus ORDER BY s.scannedAtUtc ASC";

    private const string CountByTypeForCourierSql =
        "SELECT s.scanType AS scanType, COUNT(*) AS total FROM _default AS s " +
        "WHERE s.courierId = $courierId GROUP BY s.scanType";

    public CouchbaseScanRepository(CourierDatabase database, ILogger<CouchbaseScanRepository>? logger = null, IFieldProtector? protector = null)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _logger = logger;
        _protector = protector;
        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            Converters = { new JsonStringEnumConverter() }
        };
    }

    public async Task<ShipmentScan> CreateAsync(ShipmentScan scan, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scan);

        var document = new MutableDocument(scan.Id);
        document.SetData(ToDocumentData(scan));

        await Task.Run(() => _database.DefaultCollection.Save(document), cancellationToken);
        return scan;
    }

    public async Task<ShipmentScan?> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;

        var document = await Task.Run(() => _database.DefaultCollection.GetDocument(id), cancellationToken);
        if (document == null) return null;

        return DeserializeScan(document);
    }

    public async Task<ShipmentScan> UpdateAsync(ShipmentScan scan, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scan);

        var document = await Task.Run(() => _database.DefaultCollection.GetDocument(scan.Id), cancellationToken)
            ?? throw new InvalidOperationException($"Scan with ID {scan.Id} not found");

        var mutableDoc = document.ToMutable();
        mutableDoc.SetData(ToDocumentData(scan));

        await Task.Run(() => _database.DefaultCollection.Save(mutableDoc), cancellationToken);
        return scan;
    }

    public async Task DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(id)) return;

        var document = await Task.Run(() => _database.DefaultCollection.GetDocument(id), cancellationToken);
        if (document != null)
        {
            await Task.Run(() => _database.DefaultCollection.Delete(document), cancellationToken);
        }
    }

    public async Task<IReadOnlyList<ShipmentScan>> ListAllAsync(CancellationToken cancellationToken = default)
    {
        using var query = _database.Database.CreateQuery(SelectAllSql);
        return await ExecuteQueryAsync(query, cancellationToken);
    }

    public async Task<IReadOnlyList<ShipmentScan>> GetByTrackingNumberAsync(string trackingNumber, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(trackingNumber);

        using var query = _database.Database.CreateQuery(SelectByTrackingNumberSql);
        query.Parameters = new Parameters().SetString("trackingNumber", trackingNumber);

        return await ExecuteQueryAsync(query, cancellationToken);
    }

    public async Task<IReadOnlyList<ShipmentScan>> GetBySyncStatusAsync(SyncStatus syncStatus, CancellationToken cancellationToken = default)
    {
        using var query = _database.Database.CreateQuery(SelectBySyncStatusSql);
        query.Parameters = new Parameters().SetString("syncStatus", syncStatus.ToString());

        return await ExecuteQueryAsync(query, cancellationToken);
    }

    public async Task<IReadOnlyDictionary<ScanType, int>> GetScanCountsByTypeForCourierAsync(string courierId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(courierId);

        using var query = _database.Database.CreateQuery(CountByTypeForCourierSql);
        query.Parameters = new Parameters().SetString("courierId", courierId);

        var results = new Dictionary<ScanType, int>();

        await Task.Run(() =>
        {
            using var result = query.Execute();
            foreach (var row in result)
            {
                var scanTypeStr = row.GetString("scanType");
                var count = row.GetInt("total");
                if (Enum.TryParse<ScanType>(scanTypeStr, out var scanType))
                {
                    results[scanType] = count;
                }
                else
                {
                    _logger?.LogWarning("Ignoring scan count row with unknown scanType {ScanType}", scanTypeStr);
                }
            }
        }, cancellationToken);

        return results;
    }

    private async Task<IReadOnlyList<ShipmentScan>> ExecuteQueryAsync(IQuery query, CancellationToken cancellationToken)
    {
        var scans = new List<ShipmentScan>();

        await Task.Run(() =>
        {
            using var result = query.Execute();
            foreach (var row in result)
            {
                var dict = row.GetDictionary(0);
                if (dict != null)
                {
                    var scan = DeserializeFromDictionaryObject(dict);
                    if (scan != null) scans.Add(scan);
                }
            }
        }, cancellationToken);

        return scans;
    }

    /// <summary>Serializes a scan to document data, encrypting the sensitive free-text fields when a protector is configured.</summary>
    private Dictionary<string, object?> ToDocumentData(ShipmentScan scan)
    {
        var json = JsonSerializer.Serialize(scan, _jsonOptions);
        var data = JsonSerializer.Deserialize<Dictionary<string, object?>>(json, _jsonOptions)!;
        if (_protector is null) return data;

        foreach (var field in SensitiveFields)
        {
            if (data.TryGetValue(field, out var value) && AsText(value) is { Length: > 0 } text)
                data[field] = _protector.Protect(text);
        }
        return data;
    }

    private ShipmentScan? DeserializeScan(Document document)
    {
        var dict = document.ToDictionary();
        return DeserializeFromDictionary(dict, document.Id);
    }

    private ShipmentScan? DeserializeFromDictionaryObject(DictionaryObject dict)
    {
        var standardDict = new Dictionary<string, object?>();
        foreach (var key in dict.Keys)
        {
            standardDict[key] = dict.GetValue(key);
        }

        return DeserializeFromDictionary(standardDict, standardDict.TryGetValue("id", out var id) ? id?.ToString() : null);
    }

    // JSON round-tripping yields JsonElement values rather than strings.
    private static string? AsText(object? value) => value switch
    {
        string s => s,
        System.Text.Json.JsonElement { ValueKind: System.Text.Json.JsonValueKind.String } e => e.GetString(),
        _ => null
    };

    private void UnprotectSensitiveFields(Dictionary<string, object?> dict)
    {
        if (_protector is null) return;
        foreach (var field in SensitiveFields)
        {
            if (dict.TryGetValue(field, out var value) && value is string text)
                dict[field] = _protector.Unprotect(text);
        }
    }

    /// <summary>
    /// Converts a stored document into a <see cref="ShipmentScan"/>. A document that cannot be read is
    /// logged (with its id) and skipped; it is never swallowed silently.
    /// </summary>
    private ShipmentScan? DeserializeFromDictionary(Dictionary<string, object?> dict, string? documentId)
    {
        try
        {
            UnprotectSensitiveFields(dict);
            var json = JsonSerializer.Serialize(dict, _jsonOptions);
            var scan = JsonSerializer.Deserialize<ShipmentScan>(json, _jsonOptions);
            if (scan is null)
            {
                _logger?.LogError("Scan document {DocumentId} deserialized to null and was skipped", documentId ?? "(unknown)");
            }

            return scan;
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidOperationException or System.Security.Cryptography.CryptographicException or FormatException)
        {
            _logger?.LogError(ex, "Scan document {DocumentId} is corrupt and could not be read; it was skipped", documentId ?? "(unknown)");
            return null;
        }
    }
}
