using Lorcana_001.Models;
using Lorcana_001.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Lorcana_001.Tests
{
    public class GameServiceTests
    {
        private readonly GameService _game = new(NullLogger<GameService>.Instance);

        [Fact]
        public void QuestingIsRefusedUntilTheCharacterCanQuest()
        {
            var character = new CardInPlay { Card = new Card { Lore = 2 } };
            _game.State.Active.Board.Add(character);

            Assert.False(_game.Quest(character)); // just played

            character.IsDry = true;
            Assert.True(_game.Quest(character));
            Assert.False(_game.Quest(character)); // already exerted
            Assert.Equal(2, _game.State.Active.Lore);
        }

        [Fact]
        public void OnlyTheActivePlayersCharactersCanQuest()
        {
            var character = new CardInPlay { Card = new Card { Lore = 2 }, IsDry = true };
            _game.State.Players[1].Board.Add(character);

            Assert.False(_game.Quest(character));
            Assert.Equal(0, _game.State.Active.Lore);
        }

        [Fact]
        public void RunningOutOfCardsDoesNotCrash()
        {
            var deck = Enumerable.Range(0, 3).Select(i => new Card { Id = $"{i}" }).ToList();

            _game.StartGame(deck, deck);
            _game.EndTurn();

            Assert.Equal(3, _game.State.Active.Hand.Count);
        }
    }
}
