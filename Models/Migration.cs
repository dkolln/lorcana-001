namespace Lorcana_001.Models
{
    // The old structure from your .bak files
    public class LegacyInventoryItem
    {
        public string CardKey { get; set; } = ""; // e.g., "ARI_158"
        public int Count { get; set; }
        public int FoilCount { get; set; }

        public int TotalCount => Count + FoilCount;
    }

    public class LegacyApiCard
    {
        public string Name { get; set; } = "";
        public string Unique_ID { get; set; } = ""; // e.g., "ARI-158"
        public int? Card_Num { get; set; }
        public string Set_ID { get; set; } = "";
        public string Image { get; set; } = "";
    }

    // A helper class to "Join" them together for the UI
    public class LegacyMigrationItem
    {
        public LegacyInventoryItem Inventory { get; set; } = new();
        public LegacyApiCard Metadata { get; set; } = new(); // old metadata
        public Card NewCard { get; set; }                    // new card metadata
        public bool Processed { get; set; } = false;
    }

}
