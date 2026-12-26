using System.Text.Json.Serialization;

namespace Lorcana_001.Models
{
    // The JSON names with underscores match the saved card files. Reading ignores case,
    // so they also match the Lorcast API.
    public class Card
    {
        // Core Identity
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string? Version { get; set; }
        public string? Layout { get; set; }

        [JsonPropertyName("Released_At")]
        public string? ReleasedAt { get; set; }

        // Gameplay Stats
        public int Cost { get; set; }
        public bool Inkwell { get; set; }
        public string? Ink { get; set; }
        public List<string>? Inks { get; set; }
        public List<string>? Type { get; set; }
        public List<string>? Classifications { get; set; }
        public string? Text { get; set; }
        public List<string>? Keywords { get; set; }

        [JsonPropertyName("Move_Cost")]
        public int? MoveCost { get; set; } // Locations use this

        public int? Strength { get; set; }
        public int? Willpower { get; set; }
        public int? Lore { get; set; }

        // Printing / Collectibility
        public string? Rarity { get; set; }
        public List<string>? Illustrators { get; set; }

        [JsonPropertyName("Collector_Number")]
        public string? CollectorNumber { get; set; }

        public string? Lang { get; set; }

        [JsonPropertyName("Flavor_Text")]
        public string? FlavorText { get; set; }

        [JsonPropertyName("Tcgplayer_Id")]
        public long? TcgplayerId { get; set; }

        // Nested Objects
        [JsonPropertyName("Image_Uris")]
        public ImageUris? ImageUris { get; set; }

        public Legalities? Legalities { get; set; }
        public SetInfo? Set { get; set; }
        public Prices? Prices { get; set; }
    }

    public class ImageUris
    {
        public DigitalUris? Digital { get; set; }
    }

    public class DigitalUris
    {
        public string? Small { get; set; }
        public string? Normal { get; set; }
        public string? Large { get; set; }

        // Your custom property for local storage
        public string? LocalImage { get; set; }
    }

    public class Legalities
    {
        public string? Core { get; set; }
    }

    public class SetInfo
    {
        public string? Id { get; set; }
        public string? Code { get; set; }
        public string? Name { get; set; }
    }

    // What the API returns when asked for the sets
    public class SetList
    {
        public List<SetInfo> Results { get; set; } = new();
    }

    public class Prices
    {
        [JsonPropertyName("usd")]
        public string? Usd { get; set; }

        [JsonPropertyName("usd_foil")]
        public string? UsdFoil { get; set; }
    }
}
