using System.Net;
using System.Text.Json;
using Lorcana_001.Models;

namespace Lorcana_001.Services
{
    public class DataManagementService
    {
        public const string LorcastClientName = "lorcast";
        private const string ApiUrl = "https://api.lorcast.com/v0/";
        // A full refresh is due after this long
        public static readonly TimeSpan RefreshInterval = TimeSpan.FromHours(24);
        // After a failed or partial sync, wait this long before trying again
        public static readonly TimeSpan RetryInterval = TimeSpan.FromHours(1);

        private const int MaxAttempts = 3;
        // Stop downloading images for this sync after this many failures in a row
        private const int MaxConsecutiveImageFailures = 5;

        private readonly IHttpClientFactory _httpFactory;
        private readonly ILogger<DataManagementService> _logger;
        private readonly string _cardDataPath;
        private readonly string _metaDataPath;
        private readonly string _imageFolder;

        // Only one sync runs at a time
        private readonly SemaphoreSlim _syncLock = new(1, 1);
        private readonly object _backgroundGate = new();
        private Task? _backgroundSync;

        // Overridable so tests don't have to wait on real delays
        internal Func<TimeSpan, Task> Delay { get; set; } = Task.Delay;

        public DataManagementService(IHttpClientFactory httpFactory, IWebHostEnvironment env, ILogger<DataManagementService> logger)
        {
            _httpFactory = httpFactory;
            _logger = logger;

            _cardDataPath = env.DataFile("lorcastapi.json");
            _metaDataPath = env.DataFile("metadata.json");
            _imageFolder = env.CardImageFolder();
        }

        // The background refresh started by the last LoadCardsAsync call, if any (exposed for tests)
        internal Task? BackgroundSync => _backgroundSync;

        public async Task<List<Card>> LoadCardsAsync()
        {
            var meta = await GetMetaDataAsync();

            if (ShouldRefresh(meta))
            {
                if (File.Exists(_cardDataPath))
                {
                    // Serve the cached cards now and refresh behind the scenes,
                    // so a slow API never holds up the page.
                    StartBackgroundRefresh();
                }
                else
                {
                    // Nothing cached yet, so there is nothing to show until a sync finishes.
                    await RefreshAllDataAsync();
                }
            }

            return await ReadCachedCardsAsync();
        }

        internal static bool ShouldRefresh(MetaData meta)
        {
            var now = DateTime.UtcNow;
            if (meta.LastAttempt is DateTime attempt && now - attempt < RetryInterval) return false;
            if (meta.LastFullSync == null) return true;
            return now - meta.LastFullSync.Value > RefreshInterval;
        }

        private void StartBackgroundRefresh()
        {
            lock (_backgroundGate)
            {
                if (_backgroundSync is { IsCompleted: false }) return;

                _backgroundSync = Task.Run(async () =>
                {
                    try
                    {
                        await RefreshAllDataAsync();
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Background Lorcast sync failed");
                    }
                });
            }
        }

        public Task RefreshAllDataAsync() => RefreshAllDataAsync(force: false);

        private async Task RefreshAllDataAsync(bool force)
        {
            await _syncLock.WaitAsync();
            try
            {
                // Another caller may have finished a sync while we waited for the lock.
                if (!force && !ShouldRefresh(await GetMetaDataAsync())) return;

                await SyncAsync();
            }
            finally
            {
                _syncLock.Release();
            }
        }

        private async Task SyncAsync()
        {
            _logger.LogInformation("Syncing with Lorcast API...");

            var http = _httpFactory.CreateClient(LorcastClientName);
            var meta = await GetMetaDataAsync();
            meta.LastAttempt = DateTime.UtcNow;

            // The API says which sets exist, so new ones are picked up by themselves
            var sets = (await FetchAsync<SetList>(http, "sets", "the set list"))?.Results;
            if (sets is not { Count: > 0 })
            {
                _logger.LogWarning("No set list from Lorcast; keeping existing card data. Will retry after {Interval}.", RetryInterval);
                await SaveMetaDataAsync(meta);
                return;
            }

            var cached = await ReadCachedCardsAsync();
            var allCards = new List<Card>();
            var freshCards = new List<Card>();
            var failedSets = new List<string>();

            foreach (var set in sets)
            {
                // Keep the API happy
                await Delay(TimeSpan.FromMilliseconds(100));

                var path = $"sets/{Uri.EscapeDataString(set.Id ?? set.Code ?? "")}/cards";
                var setCards = await FetchAsync<List<Card>>(http, path, $"set {set.Code}");

                if (setCards != null)
                {
                    allCards.AddRange(setCards);
                    freshCards.AddRange(setCards);
                    _logger.LogInformation("Added {Count} cards from set {Set}.", setCards.Count, set.Code);
                }
                else
                {
                    // Keep what we already had for this set instead of dropping it.
                    var kept = cached.Where(c => c.Set?.Code == set.Code).ToList();
                    allCards.AddRange(kept);
                    failedSets.Add(set.Code ?? "");
                    _logger.LogWarning("Set {Set} could not be fetched; kept {Count} cached cards.", set.Code, kept.Count);
                }
            }

            meta.FailedSetCodes = failedSets;

            if (failedSets.Count == sets.Count)
            {
                // The API is down or unreachable: leave the cache exactly as it was.
                _logger.LogWarning("Lorcast sync failed for every set; keeping existing card data. Will retry after {Interval}.", RetryInterval);
                await SaveMetaDataAsync(meta);
                return;
            }

            await JsonStore.WriteAsync(_cardDataPath, allCards);

            meta.TotalCardsStored = allCards.Count;
            meta.ApiSchemaVersion = 0;
            if (failedSets.Count == 0)
            {
                meta.LastFullSync = meta.LastAttempt;
            }
            await SaveMetaDataAsync(meta);

            if (failedSets.Count == 0)
                _logger.LogInformation("Sync complete: {Count} cards.", allCards.Count);
            else
                _logger.LogWarning("Partial sync: sets {Sets} failed and will be retried after {Interval}.", string.Join(", ", failedSets), RetryInterval);

            // Card data is saved, so images can be downloaded afterwards without holding it up.
            await DownloadImagesAsync(http, freshCards);
        }

        // Returns null if it could not be fetched after retrying.
        private async Task<T?> FetchAsync<T>(HttpClient http, string path, string what) where T : class
        {
            for (int attempt = 1; attempt <= MaxAttempts; attempt++)
            {
                try
                {
                    var json = await http.GetStringAsync(ApiUrl + path);
                    return JsonSerializer.Deserialize<T>(json, JsonStore.Options);
                }
                catch (Exception ex) when (IsTransient(ex) && attempt < MaxAttempts)
                {
                    var backoff = TimeSpan.FromSeconds(Math.Pow(2, attempt - 1));
                    _logger.LogWarning("Fetching {What}: attempt {Attempt} failed ({Error}); retrying in {Backoff}.",
                        what, attempt, Describe(ex), backoff);
                    await Delay(backoff);
                }
                catch (Exception ex)
                {
                    _logger.LogError("Could not fetch {What}: {Error}", what, Describe(ex));
                    return null;
                }
            }

            return null;
        }

        // Timeouts, network failures, 5xx and 429 may succeed on retry; 4xx and bad JSON won't.
        private static bool IsTransient(Exception ex) => ex switch
        {
            TaskCanceledException => true,
            HttpRequestException { StatusCode: null } => true,
            HttpRequestException { StatusCode: HttpStatusCode.TooManyRequests } => true,
            HttpRequestException { StatusCode: >= HttpStatusCode.InternalServerError } => true,
            _ => false,
        };

        private static string Describe(Exception ex) =>
            ex is TaskCanceledException ? "request timed out" : ex.Message;

        private async Task DownloadImagesAsync(HttpClient http, List<Card> cards)
        {
            int consecutiveFailures = 0;

            foreach (var card in cards)
            {
                var result = await EnsureImageAsync(http, card.ImageUris?.Digital?.Large, card.Id);
                if (result == false)
                {
                    if (++consecutiveFailures >= MaxConsecutiveImageFailures)
                    {
                        _logger.LogWarning("Stopping image downloads after {Count} failures in a row; the rest will be tried on the next sync.", consecutiveFailures);
                        return;
                    }
                }
                else if (result == true)
                {
                    consecutiveFailures = 0;
                }
            }
        }

        // true = downloaded, false = failed, null = nothing to do
        private async Task<bool?> EnsureImageAsync(HttpClient http, string? imageUrl, string cardId)
        {
            if (string.IsNullOrEmpty(imageUrl)) return null;

            // Use .avif because that's what Lorcast serves by default
            string localPath = Path.Combine(_imageFolder, $"{cardId}.avif");

            // Check if we already have it
            if (File.Exists(localPath)) return null;

            try
            {
                Directory.CreateDirectory(_imageFolder);
                var imageBytes = await http.GetByteArrayAsync(imageUrl);
                await File.WriteAllBytesAsync(localPath, imageBytes);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogWarning("Image skip for {CardId}: {Error}", cardId, Describe(ex));
                return false;
            }
        }

        private Task<List<Card>> ReadCachedCardsAsync() => JsonStore.ReadAsync<List<Card>>(_cardDataPath);

        public Task<MetaData> GetMetaDataAsync() => JsonStore.ReadAsync<MetaData>(_metaDataPath);

        private Task SaveMetaDataAsync(MetaData meta) => JsonStore.WriteAsync(_metaDataPath, meta);

        // Refresh now, regardless of when the last sync ran
        public Task ForceSyncAsync() => RefreshAllDataAsync(force: true);
    }
}
