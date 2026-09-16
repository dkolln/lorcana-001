using System.Text.Json.Serialization;

namespace Lorcana_001.Models
{
    public class SetResponse
    {
        [JsonPropertyName("results")]
        public List<Card> Results { get; set; }
    }

    public class Card
    {
        // Core Identity
        public string Id { get; set; }
        public string Name { get; set; }
        public string Version { get; set; }
        public string Layout { get; set; }
        public string Released_At { get; set; }

        // Gameplay Stats
        public int Cost { get; set; }
        public bool Inkwell { get; set; }
        public string Ink { get; set; }
        public List<string> Inks { get; set; }
        public List<string> Type { get; set; }
        public List<string> Classifications { get; set; }
        public string Text { get; set; }
        public List<string> Keywords { get; set; }
        public int? Move_Cost { get; set; } // Locations use this
        public int? Strength { get; set; }
        public int? Willpower { get; set; }
        public int? Lore { get; set; }

        // Printing / Collectibility
        public string Rarity { get; set; }
        public List<string> Illustrators { get; set; }
        public string Collector_Number { get; set; }
        public string Lang { get; set; }
        public string Flavor_Text { get; set; }
        public long? Tcgplayer_Id { get; set; }

        // Nested Objects
        public ImageUris Image_Uris { get; set; }
        public Legalities Legalities { get; set; }
        public SetInfo Set { get; set; }
        public Prices Prices { get; set; }
    }

    public class ImageUris
    {
        public DigitalUris Digital { get; set; }
    }

    public class DigitalUris
    {
        public string Small { get; set; }
        public string Normal { get; set; }
        public string Large { get; set; }
        // Your custom property for local storage
        public string LocalImage { get; set; }
    }

    public class Legalities
    {
        public string Core { get; set; }
    }

    public class SetInfo
    {
        public string Id { get; set; }
        public string Code { get; set; }
        public string Name { get; set; }
    }

    public class Prices
    {
        [JsonPropertyName("usd")]
        public string Usd { get; set; }

        [JsonPropertyName("usd_foil")]
        public string UsdFoil { get; set; }
    }
}