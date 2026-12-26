using System.Text.Json;
using Lorcana_001.Models;
using Lorcana_001.Services;
using Xunit;

namespace Lorcana_001.Tests
{
    public class InventoryServiceTests : IDisposable
    {
        private readonly TestWebRoot _root = new();

        private string InventoryPath => _root.DataFile("inventory.json");

        public void Dispose() => _root.Dispose();

        [Fact]
        public async Task ChangingACountWithoutLoadingFirstKeepsSavedCards()
        {
            File.WriteAllText(InventoryPath, """[{"CardKey":"a","Count":2,"FoilCount":1}]""");

            await new InventoryService(InventoryPath).AdjustCountAsync("b", 1, 0);

            var saved = ReadSaved();
            Assert.Equal(new[] { "a", "b" }, saved.Select(i => i.CardKey));
            Assert.Equal(2, saved[0].Count);
            Assert.Equal(1, saved[0].FoilCount);
        }

        [Fact]
        public async Task DamagedFileIsNeverOverwritten()
        {
            File.WriteAllText(InventoryPath, """[{"CardKey":"a","Cou""");
            var service = new InventoryService(InventoryPath);

            await Assert.ThrowsAsync<JsonException>(() => service.AdjustCountAsync("b", 1, 0));

            Assert.Equal("""[{"CardKey":"a","Cou""", File.ReadAllText(InventoryPath));
        }

        [Fact]
        public async Task ChangesMadeAtTheSameTimeAreAllKept()
        {
            var service = new InventoryService(InventoryPath);

            await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => service.AdjustCountAsync("a", 1, 0)));

            Assert.Equal(20, service.GetCount("a"));
            Assert.Equal(20, ReadSaved().Single().Count);
        }

        [Fact]
        public async Task CountsStopAtZeroAndPricesAreRecorded()
        {
            var service = new InventoryService(InventoryPath);
            var card = new Card { Id = "a", Prices = new Prices { Usd = "1.50", UsdFoil = "4.00" } };

            await service.AdjustCountAsync("a", 0, 1, card);
            await service.AdjustCountAsync("a", -1, -5);

            var item = ReadSaved().Single();
            Assert.Equal(0, item.Count);
            Assert.Equal(0, item.FoilCount);
            Assert.Equal("1.50", item.LastKnownPrice);
            Assert.Equal("4.00", item.LastKnownFoilPrice);
        }

        private List<InventoryItem> ReadSaved() =>
            JsonSerializer.Deserialize<List<InventoryItem>>(File.ReadAllText(InventoryPath))!;
    }
}
