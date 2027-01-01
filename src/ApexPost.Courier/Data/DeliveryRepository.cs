using System.Reflection;
using System.Text.Json;
using ApexPost.Courier.Models;

namespace ApexPost.Courier.Data;

/// <summary>Reads the 6 deliveries from the embedded JSON file. Which ones are delivered is remembered in Preferences.</summary>
public sealed class DeliveryRepository
{
    private const string DeliveredKey = "delivered-ids";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<List<Delivery>> GetTodayAsync()
    {
        await Task.Delay(400); // pretend to wait for a server, so pull to refresh has something to show

        await using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("deliveries.json")
            ?? throw new InvalidOperationException("deliveries.json is not embedded in the app.");
        var list = await JsonSerializer.DeserializeAsync<List<Delivery>>(stream, JsonOptions) ?? [];

        var delivered = DeliveredIds();
        foreach (var delivery in list)
        {
            delivery.Delivered = delivered.Contains(delivery.Id);
        }

        return list;
    }

    public void MarkDelivered(Delivery delivery)
    {
        var ids = DeliveredIds();
        ids.Add(delivery.Id);
        Preferences.Default.Set(DeliveredKey, string.Join(",", ids));
        delivery.Delivered = true;
    }

    private static HashSet<int> DeliveredIds() => Preferences.Default.Get(DeliveredKey, string.Empty)
        .Split(',', StringSplitOptions.RemoveEmptyEntries)
        .Select(int.Parse)
        .ToHashSet();
}
