namespace Lorcana_001.Models
{
    public class MetaData
    {
        // Last sync in which every set was fetched successfully
        public DateTime? LastFullSync { get; set; }

        // Last sync attempt of any kind, used to back off while the API is failing
        public DateTime? LastAttempt { get; set; }

        // Sets that could not be fetched on the last attempt (their cached cards were kept)
        public List<string> FailedSetCodes { get; set; } = new();

        public int TotalCardsStored { get; set; }
        public decimal ApiSchemaVersion {get; set;}
    }
}
