namespace Lorcana_001.Models
{
    public class CardInPlay
    {
        public Card Card { get; set; } = null!;
        public int Damage { get; set; }
        public bool Exerted { get; set; }
        public bool IsDry { get; set; } // false on the turn it was played
    }

    public class PlayerState
    {
        public string Name { get; set; } = "";
        public List<Card> DrawPile { get; set; } = new();
        public List<Card> Hand { get; set; } = new();
        public List<Card> Inkwell { get; set; } = new();
        public List<CardInPlay> Board { get; set; } = new();
        public List<Card> Discard { get; set; } = new();
        public int Lore { get; set; }
        public int SpentInk { get; set; }
        public bool HasInkedThisTurn { get; set; }

        public int AvailableInk => Inkwell.Count - SpentInk;
    }

    public class GameState
    {
        public const int WinningLore = 20;

        public PlayerState[] Players { get; } = { new() { Name = "You" }, new() { Name = "Computer" } };
        public int ActiveIndex { get; set; }
        public int TurnNumber { get; set; } = 1;

        public PlayerState Active => Players[ActiveIndex];
        public PlayerState? Winner => Players.FirstOrDefault(p => p.Lore >= WinningLore);
    }
}
