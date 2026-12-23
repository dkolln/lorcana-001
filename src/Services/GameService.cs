using Lorcana_001.Models;

namespace Lorcana_001.Services
{
    /// <summary>
    /// Runs a two player game against the computer. Work in progress.
    /// </summary>
    public class GameService
    {
        private const int OpeningHandSize = 7;

        private readonly ILogger<GameService> _logger;
        private readonly Random _random = new();

        public GameState State { get; private set; } = new();

        public GameService(ILogger<GameService> logger)
        {
            _logger = logger;
        }

        /// <summary>
        /// Shuffles both decks and deals the opening hands.
        /// </summary>
        public void StartGame(List<Card> playerDeck, List<Card> computerDeck)
        {
            State = new GameState();
            State.Players[0].DrawPile = playerDeck.OrderBy(_ => _random.Next()).ToList();
            State.Players[1].DrawPile = computerDeck.OrderBy(_ => _random.Next()).ToList();

            foreach (var player in State.Players)
            {
                for (int i = 0; i < OpeningHandSize; i++) Draw(player);
            }

            // TODO: let each player mulligan
        }

        private void Draw(PlayerState player)
        {
            var card = player.DrawPile[0];
            player.DrawPile.RemoveAt(0);
            player.Hand.Add(card);
        }

        public bool InkCard(Card card)
        {
            var player = State.Active;
            if (player.HasInkedThisTurn || !card.Inkwell || !player.Hand.Remove(card)) return false;

            player.Inkwell.Add(card);
            player.HasInkedThisTurn = true;
            return true;
        }

        public bool PlayCard(Card card)
        {
            var player = State.Active;
            if (card.Cost > player.AvailableInk || !player.Hand.Remove(card)) return false;

            player.SpentInk += card.Cost;
            // TODO: actions, songs, items and locations need their own handling
            player.Board.Add(new CardInPlay { Card = card });
            return true;
        }

        public void Quest(CardInPlay character)
        {
            if (!character.IsDry || character.Exerted)
                throw new InvalidOperationException("That character can't quest right now.");

            character.Exerted = true;
            State.Active.Lore += character.Card.Lore ?? 0;
            _logger.LogInformation("{Player} now has {Lore} lore", State.Active.Name, State.Active.Lore);
        }

        public void Challenge(CardInPlay attacker, CardInPlay defender)
        {
            // TODO: damage, banishing and keywords (Evasive, Bodyguard, Challenger, Resist)
            throw new NotImplementedException();
        }

        public void EndTurn()
        {
            State.ActiveIndex = 1 - State.ActiveIndex;
            State.TurnNumber++;
            StartTurn();
        }

        private void StartTurn()
        {
            var player = State.Active;
            player.SpentInk = 0;
            player.HasInkedThisTurn = false;

            foreach (var character in player.Board)
            {
                character.Exerted = false;
                character.IsDry = true;
            }

            Draw(player);
        }

        public void TakeComputerTurn()
        {
            var inkable = State.Active.Hand.FirstOrDefault(c => c.Inkwell);
            if (inkable != null) InkCard(inkable);

            // TODO: play cards, quest and challenge
            EndTurn();
        }
    }
}
