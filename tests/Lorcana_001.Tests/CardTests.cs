using System.Text.Json;
using Lorcana_001.Models;
using Lorcana_001.Services;
using Xunit;

namespace Lorcana_001.Tests
{
    public class CardTests
    {
        [Theory]
        [InlineData("Image_Uris", "Collector_Number")] // saved card files
        [InlineData("image_uris", "collector_number")] // Lorcast API
        public void ReadsBothSavedAndApiNames(string imagesName, string numberName)
        {
            var json = $$$"""{"{{{imagesName}}}":{"Digital":{"Large":"x"}},"{{{numberName}}}":"7"}""";

            var card = JsonSerializer.Deserialize<Card>(json, JsonStore.Options)!;

            Assert.Equal("x", card.ImageUris?.Digital?.Large);
            Assert.Equal("7", card.CollectorNumber);
        }

        [Fact]
        public void SavedNamesAreUnchanged()
        {
            var json = JsonSerializer.Serialize(new Card(), JsonStore.Options);

            foreach (var name in new[] { "Released_At", "Move_Cost", "Collector_Number", "Flavor_Text", "Tcgplayer_Id", "Image_Uris" })
            {
                Assert.Contains($"\"{name}\"", json);
            }
        }

        [Theory]
        [InlineData("elsa")]       // name
        [InlineData(" Queen ")]    // version, with stray spaces
        [InlineData("chapter")]    // set
        [InlineData("ruby")]       // one ink of a dual ink card
        [InlineData("character")]  // type
        public void SearchMatches(string term)
        {
            var card = new Card
            {
                Name = "Elsa",
                Version = "Snow Queen",
                Set = new SetInfo { Name = "The First Chapter" },
                Inks = new() { "Amethyst", "Ruby" },
                Type = new() { "Character" },
            };

            Assert.True(CardSearch.Matches(card, term));
            Assert.False(CardSearch.Matches(card, "Maui"));
        }

        [Fact]
        public void ImageFallsBackFromDownloadedToRemoteToPlaceholder()
        {
            using var root = new TestWebRoot();
            var images = new CardImageService(root);
            var card = new Card { Id = "a" };

            Assert.Equal("/placeholder.png", images.GetSource(card));

            card.ImageUris = new ImageUris { Digital = new DigitalUris { Small = "small" } };
            Assert.Equal("small", images.GetSource(card));

            card.ImageUris.Digital.LocalImage = "/custom-images/a.png";
            Assert.Equal("/custom-images/a.png", images.GetSource(card));

            var folder = Path.Combine(root.WebRootPath, "images", "cards");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "a.avif"), "");
            Assert.Equal("/images/cards/a.avif", images.GetSource(card));
        }
    }
}
