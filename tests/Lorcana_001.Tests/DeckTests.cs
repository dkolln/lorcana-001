using Lorcana_001.Models;
using Xunit;

namespace Lorcana_001.Tests
{
    public class DeckTests
    {
        [Fact]
        public void EmptyDeckIsInvalid()
        {
            Assert.False(new Deck().IsValid());
        }

        [Fact]
        public void SizeAddsUpCopies()
        {
            var deck = new Deck();
            deck.Cards["a"] = 4;
            deck.Cards["b"] = 2;

            Assert.Equal(6, deck.Size);
        }

        // TODO: tests for GameService and InventoryService
    }
}
