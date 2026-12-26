using System.Net;
using System.Text.Json.Nodes;

namespace CardApi
{
    /// <summary>
    /// Copies every set, card and card image from Lorcast. It can be run again after a
    /// failure and picks up where it stopped.
    /// </summary>
    public class SnapshotDownloader
    {
        private const int MaxAttempts = 3;
        private const int ImagesAtOnce = 4;

        private readonly HttpClient _http;
        private readonly Snapshot _snapshot;
        private readonly ILogger _logger;

        // Overridable so tests don't have to wait on real delays
        public Func<TimeSpan, Task> Delay { get; set; } = Task.Delay;

        public SnapshotDownloader(HttpClient http, Snapshot snapshot, ILogger logger)
        {
            _http = http;
            _snapshot = snapshot;
            _logger = logger;
        }

        /// <summary>
        /// Returns true if the snapshot is complete. A finished snapshot is left alone, and
        /// no network is needed, unless <paramref name="refresh"/> is set.
        /// </summary>
        public async Task<bool> RunAsync(bool refresh = false)
        {
            if (_snapshot.IsComplete && !refresh)
            {
                _logger.LogInformation("The card snapshot is already there.");
                return true;
            }

            if (File.Exists(_snapshot.CompleteMarkerPath)) File.Delete(_snapshot.CompleteMarkerPath);

            var setList = await GetAsync("v0/sets", r => r.Content.ReadAsStringAsync());
            var sets = setList == null ? null : JsonNode.Parse(setList)?["results"]?.AsArray();
            if (sets is not { Count: > 0 })
            {
                _logger.LogError("Could not get the list of sets. Is there an internet connection?");
                return false;
            }

            var failures = 0;
            var cardCount = 0;

            foreach (var set in sets)
            {
                var id = (string?)set?["id"];
                var code = (string?)set?["code"];

                // Lorcast asks for 50 to 100 milliseconds between API requests
                await Delay(TimeSpan.FromMilliseconds(100));

                var json = Snapshot.IsSafeId(id)
                    ? await GetAsync($"v0/sets/{id}/cards", r => r.Content.ReadAsStringAsync())
                    : null;
                if (json == null)
                {
                    failures++;
                    continue;
                }

                await SaveAsync(_snapshot.SetPath(id!), path => File.WriteAllTextAsync(path, json));

                var cards = JsonNode.Parse(json)!.AsArray();
                cardCount += cards.Count;
                _logger.LogInformation("Set {Set}: {Count} cards.", code, cards.Count);

                // The image server has no rate limit, so fetch a few at a time
                await Parallel.ForEachAsync(cards, new ParallelOptions { MaxDegreeOfParallelism = ImagesAtOnce }, async (card, _) =>
                {
                    if (!await SaveImageAsync(card)) Interlocked.Increment(ref failures);
                });
            }

            if (failures > 0)
            {
                _logger.LogError("{Count} downloads failed. Run it again to fetch what is missing.", failures);
                return false;
            }

            await SaveAsync(_snapshot.SetListPath, path => File.WriteAllTextAsync(path, setList));
            await SaveAsync(_snapshot.CompleteMarkerPath, path => File.WriteAllTextAsync(path,
                $"{DateTime.UtcNow:O}: {sets.Count} sets, {cardCount} cards{Environment.NewLine}"));

            _logger.LogInformation("Snapshot complete: {Sets} sets, {Cards} cards.", sets.Count, cardCount);
            return true;
        }

        // False only if it is worth trying again later
        private async Task<bool> SaveImageAsync(JsonNode? card)
        {
            var id = (string?)card?["id"];
            var digital = card?["image_uris"]?["digital"];
            var url = (string?)(digital?["large"] ?? digital?["normal"] ?? digital?["small"]);
            if (!Snapshot.IsSafeId(id) || url == null) return true;

            var path = _snapshot.ImagePath(id!);
            if (File.Exists(path)) return true;

            var missing = false;
            var bytes = await GetAsync(url, r => r.Content.ReadAsByteArrayAsync(), () => missing = true);
            if (bytes == null) return missing; // an image the server doesn't have won't appear by retrying

            await SaveAsync(path, temp => File.WriteAllBytesAsync(temp, bytes));
            return true;
        }

        private async Task<T?> GetAsync<T>(string url, Func<HttpResponseMessage, Task<T>> read, Action? notFound = null) where T : class
        {
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    using var response = await _http.GetAsync(url);
                    if (response.StatusCode == HttpStatusCode.NotFound)
                    {
                        _logger.LogWarning("Not found: {Url}", url);
                        notFound?.Invoke();
                        return null;
                    }

                    response.EnsureSuccessStatusCode();
                    return await read(response);
                }
                catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
                {
                    if (attempt >= MaxAttempts)
                    {
                        _logger.LogWarning("Giving up on {Url}: {Error}", url, ex.Message);
                        return null;
                    }

                    // Back off further when the server says there are too many requests
                    var tooMany = ex is HttpRequestException { StatusCode: HttpStatusCode.TooManyRequests };
                    await Delay(TimeSpan.FromSeconds(tooMany ? 10 * attempt : attempt));
                }
            }
        }

        // Write to a temp file first, so a half-downloaded file is never taken as finished
        private static async Task SaveAsync(string path, Func<string, Task> write)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var tempPath = path + ".tmp";
            await write(tempPath);
            File.Move(tempPath, path, overwrite: true);
        }
    }
}
