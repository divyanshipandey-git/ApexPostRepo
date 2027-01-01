using Newtonsoft.Json;
using Microsoft.Maui.Controls.Compatibility;
using Microsoft.Maui.Controls;
using Microsoft.Maui;

namespace ApexPost.Courier.Models
{
    public class Delivery
    {
        [JsonProperty("id")]
        public int Id { get; set; }

        [JsonProperty("trackingNumber")]
        public string TrackingNumber { get; set; }

        [JsonProperty("recipient")]
        public string Recipient { get; set; }

        [JsonProperty("address")]
        public string Address { get; set; }

        [JsonProperty("window")]
        public string Window { get; set; }

        [JsonProperty("parcels")]
        public int Parcels { get; set; }

        [JsonProperty("delivered")]
        public bool Delivered { get; set; }

        [JsonIgnore]
        public string StatusText => Delivered ? "Delivered" : "On the way";

        [JsonIgnore]
        public Color StatusColor => Delivered ? Color.FromArgb("#2E7D32") : Color.FromArgb("#E65100");
    }
}
