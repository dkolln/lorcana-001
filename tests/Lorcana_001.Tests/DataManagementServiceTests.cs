using System.Net;
using System.Text.Json;
using Lorcana_001.Models;
using Lorcana_001.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Lorcana_001.Tests
{
    public class DataManagementServiceTests : IDisposable
    {
        private const int SetCount = 11; // how many sets the fake API offers

        private readonly string _root;
        private readonly string _cardPath;
        private readonly string _metaPath;

        public DataManagementServiceTests()
        {
            _root = Path.Combine(Path.GetTempPath(), "lorcana-tests-" + Guid.NewGuid());
            Directory.CreateDirectory(Path.Combine(_root, "data"));
            _cardPath = Path.Combine(_root, "data", "lorcastapi.json");
            _metaPath = Path.Combine(_root, "data", "metadata.json");
        }

        public void Dispose()
        {
            try { Directory.Delete(_root, recursive: true); } catch { }
        }

        [Fact]
        public async Task TimedOutSetKeepsItsCachedCards()
        {
            WriteCache(Card("old-1", "1"), Card("old-3", "3"));

            // Set 3 hangs past the client timeout on every attempt; all others respond.
            var handler = new FakeHandler(async (setNumber, ct) =>
            {
                if (setNumber == 3) await Task.Delay(Timeout.Infinite, ct);
                return Json(Card($"new-{setNumber}", setNumber.ToString()));
            });
            var service = CreateService(handler, timeout: TimeSpan.FromMilliseconds(100));

            await service.ForceSyncAsync();

            var ids = ReadCache().Select(c => c.Id).ToList();
            Assert.Contains("old-3", ids);      // kept from the cache
            Assert.DoesNotContain("old-1", ids); // replaced by fresh data
            Assert.Contains("new-1", ids);
            Assert.Equal(SetCount, ids.Count);

            var meta = ReadMeta();
            Assert.Null(meta.LastFullSync);      // partial sync doesn't count as full
            Assert.NotNull(meta.LastAttempt);
            Assert.Equal(new List<string> { "3" }, meta.FailedSetCodes);
            Assert.Equal(3, handler.CallsFor(3)); // retried before giving up
        }

        [Fact]
        public async Task WhenEverySetFailsTheCacheIsLeftUntouched()
        {
            WriteCache(Card("old-1", "1"), Card("old-2", "2"));
            var before = File.ReadAllText(_cardPath);

            var handler = new FakeHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)));
            var service = CreateService(handler);

            await service.ForceSyncAsync();

            Assert.Equal(before, File.ReadAllText(_cardPath));
            var meta = ReadMeta();
            Assert.Null(meta.LastFullSync);
            Assert.Equal(SetCount, meta.FailedSetCodes.Count);
        }

        [Fact]
        public async Task TransientFailureIsRetried()
        {
            int set1Calls = 0;
            var handler = new FakeHandler((setNumber, _) =>
            {
                if (setNumber == 1 && Interlocked.Increment(ref set1Calls) == 1)
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadGateway));
                return Task.FromResult(Json(Card($"new-{setNumber}", setNumber.ToString())));
            });
            var service = CreateService(handler);

            await service.ForceSyncAsync();

            Assert.Contains("new-1", ReadCache().Select(c => c.Id));
            var meta = ReadMeta();
            Assert.NotNull(meta.LastFullSync);
            Assert.Empty(meta.FailedSetCodes);
        }

        [Fact]
        public async Task NotFoundIsNotRetried()
        {
            var handler = new FakeHandler((setNumber, _) => Task.FromResult(setNumber == 2
                ? new HttpResponseMessage(HttpStatusCode.NotFound)
                : Json(Card($"new-{setNumber}", setNumber.ToString()))));
            var service = CreateService(handler);

            await service.ForceSyncAsync();

            Assert.Equal(1, handler.CallsFor(2));
            Assert.Equal(new List<string> { "2" }, ReadMeta().FailedSetCodes);
        }

        [Fact]
        public async Task StaleCacheIsServedWithoutWaitingForTheApi()
        {
            WriteCache(Card("old-1", "1"));
            WriteMeta(new MetaData { LastFullSync = DateTime.UtcNow.AddDays(-2) });

            var release = new TaskCompletionSource();
            var handler = new FakeHandler(async (setNumber, _) =>
            {
                await release.Task; // API stalls until the test lets it go
                return Json(Card($"new-{setNumber}", setNumber.ToString()));
            });
            var service = CreateService(handler);

            var load = service.LoadCardsAsync();
            var finished = await Task.WhenAny(load, Task.Delay(TimeSpan.FromSeconds(5)));

            Assert.Same(load, finished);
            Assert.Equal(new[] { "old-1" }, (await load).Select(c => c.Id));

            // Let the background refresh finish and check it updated the cache.
            release.SetResult();
            await service.BackgroundSync!;
            Assert.Contains("new-1", ReadCache().Select(c => c.Id));
        }

        [Fact]
        public void RecentFailedAttemptDelaysTheNextRetry()
        {
            var stale = DateTime.UtcNow.AddDays(-2);

            Assert.True(DataManagementService.ShouldRefresh(new MetaData { LastFullSync = stale }));
            Assert.False(DataManagementService.ShouldRefresh(new MetaData { LastFullSync = stale, LastAttempt = DateTime.UtcNow.AddMinutes(-5) }));
            Assert.True(DataManagementService.ShouldRefresh(new MetaData { LastFullSync = stale, LastAttempt = DateTime.UtcNow.AddHours(-2) }));
            Assert.False(DataManagementService.ShouldRefresh(new MetaData { LastFullSync = DateTime.UtcNow.AddHours(-1) }));
        }

        [Fact]
        public async Task EverySetTheApiListsIsFetched()
        {
            var handler = new FakeHandler((setNumber, _) => Task.FromResult(Json(Card($"new-{setNumber}", setNumber.ToString())))) { Sets = 27 };
            var service = CreateService(handler);

            await service.ForceSyncAsync();

            Assert.Equal(27, ReadCache().Count);
        }

        [Fact]
        public async Task WithoutASetListTheCacheIsLeftUntouched()
        {
            WriteCache(Card("old-1", "1"));
            var before = File.ReadAllText(_cardPath);
            var handler = new FakeHandler((_, _) => Task.FromResult(Json(Card("new", "1")))) { Sets = 0 };

            await CreateService(handler).ForceSyncAsync();

            Assert.Equal(before, File.ReadAllText(_cardPath));
            Assert.Null(ReadMeta().LastFullSync);
        }

        // --- helpers ---

        private DataManagementService CreateService(FakeHandler handler, TimeSpan? timeout = null)
        {
            var factory = new FakeHttpClientFactory(handler, timeout ?? TimeSpan.FromSeconds(5));
            return new DataManagementService(factory, new FakeEnv(_root), NullLogger<DataManagementService>.Instance)
            {
                Delay = _ => Task.CompletedTask,
            };
        }

        private static Card Card(string id, string setCode) =>
            new() { Id = id, Name = id, Set = new SetInfo { Code = setCode } };

        private static HttpResponseMessage Json(params Card[] cards) =>
            new(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(cards)) };

        private void WriteCache(params Card[] cards) => File.WriteAllText(_cardPath, JsonSerializer.Serialize(cards));
        private void WriteMeta(MetaData meta) => File.WriteAllText(_metaPath, JsonSerializer.Serialize(meta));
        private List<Card> ReadCache() => JsonSerializer.Deserialize<List<Card>>(File.ReadAllText(_cardPath))!;
        private MetaData ReadMeta() => JsonSerializer.Deserialize<MetaData>(File.ReadAllText(_metaPath))!;

        private class FakeHandler : HttpMessageHandler
        {
            private readonly Func<int, CancellationToken, Task<HttpResponseMessage>> _respond;
            private readonly Dictionary<int, int> _calls = new();

            public FakeHandler(Func<int, CancellationToken, Task<HttpResponseMessage>> respond) => _respond = respond;

            // Sets are numbered from 1, and each one's id is its number
            public int Sets { get; init; } = SetCount;

            public int CallsFor(int setNumber)
            {
                lock (_calls) return _calls.GetValueOrDefault(setNumber);
            }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
            {
                // URLs look like /v0/sets or /v0/sets/{n}/cards
                if (request.RequestUri!.AbsolutePath == "/v0/sets")
                {
                    var results = Enumerable.Range(1, Sets).Select(n => new SetInfo { Id = $"{n}", Code = $"{n}" }).ToList();
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent(JsonSerializer.Serialize(new SetList { Results = results }))
                    });
                }

                var setNumber = int.Parse(request.RequestUri!.Segments[3].TrimEnd('/'));
                lock (_calls) _calls[setNumber] = _calls.GetValueOrDefault(setNumber) + 1;
                return _respond(setNumber, ct);
            }
        }

        private class FakeHttpClientFactory : IHttpClientFactory
        {
            private readonly HttpMessageHandler _handler;
            private readonly TimeSpan _timeout;

            public FakeHttpClientFactory(HttpMessageHandler handler, TimeSpan timeout)
            {
                _handler = handler;
                _timeout = timeout;
            }

            public HttpClient CreateClient(string name) =>
                new(_handler, disposeHandler: false) { BaseAddress = new Uri("http://cards.test"), Timeout = _timeout };
        }

        private class FakeEnv : IWebHostEnvironment
        {
            public FakeEnv(string webRoot) => WebRootPath = webRoot;

            public string WebRootPath { get; set; }
            public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
            public string ApplicationName { get; set; } = "Lorcana_001.Tests";
            public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
            public string ContentRootPath { get; set; } = "";
            public string EnvironmentName { get; set; } = "Test";
        }
    }
}
