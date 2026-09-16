namespace Lorcana_001.Models
{
    public class Inventory
    {
        public List<InventoryItem> Items { get; set; } = new();
    }

    public class InventoryItem
    {
        public string CardKey { get; set; } // The Lorcast ID
        public int Count { get; set; }
        public int FoilCount { get; set; }

        // Price Tracking
        public string LastKnownPrice { get; set; }
        public string LastKnownFoilPrice { get; set; }
        public DateTime? PriceLastUpdated { get; set; }
    }


}
