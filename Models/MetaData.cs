namespace Lorcana_001.Models
{
    public class MetaData
    {
        public DateTime? LastFullSync { get; set; }
        public int TotalCardsStored { get; set; }
        public decimal ApiSchemaVersion {get; set;}
    }
}
