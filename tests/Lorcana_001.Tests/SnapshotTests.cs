using System.Net;
using System.Text.Json.Nodes;
using CardApi;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Lorcana_001.Tests
{
    public class SnapshotTests : IDisposable
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), "lorcana-snapshot-" + Guid.NewGuid());

        public void Dispose()
        {
            try { Directory.Delete(_folder, recursive: true); } catch { }
        }

        [Fact]
        public async Task DownloadedSetsAreServedWithLocalImageAddresses()
        {
            var lorcast = new FakeLorcast();
            var snapshot = new Snapshot(_folder);

            Assert.True(await Downloader(lorcast, snapshot).RunAsync());

            var json = await snapshot.ReadSetAsync("P1", "http://card-api:8080"); // by code
            var card = JsonNode.Parse(json!)!.AsArray()[0]!;
            Assert.Equal("http://card-api:8080/images/crd_1.avif", (string?)card["image_uris"]!["digital"]!["large"]);
            Assert.Equal(json, await snapshot.ReadSetAsync("set_a", "http://card-api:8080")); // or by id
            Assert.Null(await snapshot.ReadSetAsync("nope", "http://card-api:8080"));
            Assert.True(File.Exists(snapshot.ImagePath("crd_1")));
        }

        [Fact]
        public async Task AFinishedSnapshotNeedsNoNetwork()
        {
            var lorcast = new FakeLorcast();
            var snapshot = new Snapshot(_folder);
            await Downloader(lorcast, snapshot).RunAsync();
            lorcast.Offline = true;

            Assert.True(await Downloader(lorcast, snapshot).RunAsync());
        }

        [Fact]
        public async Task AFailedImageLeavesTheSnapshotIncompleteUntilRunAgain()
        {
            var lorcast = new FakeLorcast { ImagesFail = true };
            var snapshot = new Snapshot(_folder);

            Assert.False(await Downloader(lorcast, snapshot).RunAsync());
            Assert.False(snapshot.IsComplete);

            lorcast.ImagesFail = false;
            Assert.True(await Downloader(lorcast, snapshot).RunAsync());
            Assert.True(snapshot.IsComplete);
        }

        private static SnapshotDownloader Downloader(FakeLorcast lorcast, Snapshot snapshot) =>
            new(new HttpClient(lorcast) { BaseAddress = new Uri("http://lorcast.test") }, snapshot, NullLogger.Instance)
            {
                Delay = _ => Task.CompletedTask,
            };

        private class FakeLorcast : HttpMessageHandler
        {
            public bool Offline { get; set; }
            public bool ImagesFail { get; set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
            {
                if (Offline) throw new HttpRequestException("offline");

                var path = request.RequestUri!.AbsolutePath;
                if (path == "/v0/sets") return Ok(new StringContent("""{"results":[{"id":"set_a","code":"P1"}]}"""));
                if (path == "/v0/sets/set_a/cards")
                {
                    return Ok(new StringContent("""[{"id":"crd_1","image_uris":{"digital":{"large":"http://lorcast.test/1.avif?5"}}}]"""));
                }
                if (ImagesFail) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadGateway));
                return Ok(new ByteArrayContent(new byte[] { 1 }));
            }

            private static Task<HttpResponseMessage> Ok(HttpContent content) =>
                Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        }
    }
}
