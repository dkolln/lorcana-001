namespace Lorcana_001.Models
{
    /// <summary>
    /// A player's deck, stored as card ids and copy counts.
    /// </summary>
    public class Deck
    {
        public const int MinimumSize = 60;
        public const int MaxCopies = 4;

        public string Name { get; set; } = "";
        public Dictionary<string, int> Cards { get; set; } = new(); // card id -> copies

        public int Size => Cards.Values.Sum();

        public bool IsValid()
        {
            // TODO: enforce the two-ink limit
            // TODO: only allow cards the player actually owns
            return Size >= MinimumSize && Cards.Values.All(n => n <= MaxCopies);
        }
    }
}
