using System.Net;
using System.Text.Json;
using Lorcana_001.Models;
using Lorcana_001.Services;
using Microsoft.Extensions.Logging.Abstractions;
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
        public async Task ImagesComeFromThisAppAndAreDownloadedOnFirstUse()
        {
            using var root = new TestWebRoot();
            var api = new FakeImageApi();
            var images = new CardImageService(root, api, NullLogger<CardImageService>.Instance);
            var card = new Card { Id = "a" };

            Assert.Equal("/placeholder.png", images.GetSource(card));
            Assert.Null(await images.EnsureDownloadedAsync(card));

            card.ImageUris = new ImageUris { Digital = new DigitalUris { Small = "http://cards.test/a.avif" } };
            Assert.Equal("/images/cards/a.avif", images.GetSource(card)); // never the remote address
            Assert.Equal(0, api.Requests); // showing a page downloads nothing by itself

            var path = await images.EnsureDownloadedAsync(card);
            await images.EnsureDownloadedAsync(card);
            Assert.True(File.Exists(path));
            Assert.Equal(1, api.Requests);
        }

        [Fact]
        public void ACustomImageWinsUntilTheCardImageIsDownloaded()
        {
            using var root = new TestWebRoot();
            var images = new CardImageService(root, new FakeImageApi(), NullLogger<CardImageService>.Instance);
            var card = new Card { Id = "a", ImageUris = new ImageUris { Digital = new DigitalUris { LocalImage = "/custom-images/a.png" } } };

            Assert.Equal("/custom-images/a.png", images.GetSource(card));
        }

        private class FakeImageApi : HttpMessageHandler, IHttpClientFactory
        {
            public int Requests { get; private set; }

            public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
            {
                Requests++;
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(new byte[] { 1 }) });
            }
        }
    }
}
