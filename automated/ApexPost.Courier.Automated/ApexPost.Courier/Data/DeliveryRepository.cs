using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using ApexPost.Courier.Models;
using Newtonsoft.Json;
using Microsoft.Maui.Storage;

namespace ApexPost.Courier.Data
{
    /// <summary>Reads the 6 deliveries from the embedded JSON file. Which ones are delivered is remembered in Preferences.</summary>
    public class DeliveryRepository
    {
        private const string DeliveredKey = "delivered-ids";

        public async Task<List<Delivery>> GetTodayAsync()
        {
            await Task.Delay(400); // pretend to wait for a server, so pull to refresh has something to show

            var assembly = typeof(DeliveryRepository).GetTypeInfo().Assembly;
            using (var stream = assembly.GetManifestResourceStream("ApexPost.Courier.Data.deliveries.json"))
            using (var reader = new StreamReader(stream))
            {
                var list = JsonConvert.DeserializeObject<List<Delivery>>(reader.ReadToEnd());
                var delivered = Preferences.Get(DeliveredKey, string.Empty).Split(',');
                foreach (var delivery in list)
                {
                    delivery.Delivered = delivered.Contains(delivery.Id.ToString());
                }

                return list;
            }
        }

        public void MarkDelivered(Delivery delivery)
        {
            var ids = Preferences.Get(DeliveredKey, string.Empty).Split(',').Where(s => s.Length > 0).ToList();
            if (!ids.Contains(delivery.Id.ToString()))
            {
                ids.Add(delivery.Id.ToString());
            }

            Preferences.Set(DeliveredKey, string.Join(",", ids));
            delivery.Delivered = true;
        }
    }
}
