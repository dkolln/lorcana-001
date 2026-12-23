using System.Text.Json;
using System.Text.Json.Serialization;
using Lorcana_001.Models;

namespace Lorcana_001.Services
{
    public class DataManagementService
    {
        private readonly HttpClient _http;
        private readonly string _cardDataPath;
        private readonly string _metaDataPath;
        private readonly IWebHostEnvironment _env;

        // Lorcast Base URL
        private const string BaseApiUrl = "https://api.lorcast.com/v0/sets";


        public DataManagementService(HttpClient http, IWebHostEnvironment env)
        {
            _http = http;
            _env = env;

            var dataFolder = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "data");
            Directory.CreateDirectory(dataFolder);

            _cardDataPath = Path.Combine(dataFolder, "lorcastapi.json");
            _metaDataPath = Path.Combine(dataFolder, "metadata.json");
            _env = env;
        }

        public async Task<List<Card>> LoadCardsAsync()
        {
            var meta = await GetMetaDataAsync();

            if (ShouldRefresh(meta))
            {
                await RefreshAllDataAsync();
            }

            if (!File.Exists(_cardDataPath)) return new List<Card>();

            var json = await File.ReadAllTextAsync(_cardDataPath);
            return JsonSerializer.Deserialize<List<Card>>(json) ?? new List<Card>();
        }

        private bool ShouldRefresh(MetaData meta)
        {
            if (meta.LastFullSync == null) return true;
            return (DateTime.UtcNow - meta.LastFullSync.Value).TotalHours > 24;
        }

        public async Task RefreshAllDataAsync()
        {
            Console.WriteLine("Syncing with Lorcast API...");
            var allCards = new List<Card>();
            var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

            // Sets 1 through 11
            for (int i = 1; i <= 11; i++)
            {
                try
                {
                    Console.WriteLine($"Fetching Set {i}...");
                    var json = await _http.GetStringAsync($"https://api.lorcast.com/v0/sets/{i}/cards");

                    // DIRECT DESERIALIZATION TO LIST
                    var setCards = JsonSerializer.Deserialize<List<Card>>(json, options);

                    if (setCards != null)
                    {
                        allCards.AddRange(setCards);
                        Console.WriteLine($"Added {setCards.Count} cards from Set {i}.");

                        // Optional: Download images as we go
                        foreach (var card in setCards)
                        {
                            await EnsureImageAsync(card.Image_Uris?.Digital?.Large, card.Id);
                        }
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Sync Error on Set {i}: {ex.Message}");
                }

                // Keep the API bank happy
                await Task.Delay(100);
            }

            var masterJson = JsonSerializer.Serialize(allCards, new JsonSerializerOptions { WriteIndented = true });
            await File.WriteAllTextAsync(Path.Combine(_env.WebRootPath, "data/lorcastapi.json"), masterJson);

            var meta = new MetaData { LastFullSync = DateTime.UtcNow, TotalCardsStored = allCards.Count, ApiSchemaVersion = 0 };

            await SaveMetaDataAsync(meta);

            Console.WriteLine("Sync Complete!");
        }

        private async Task EnsureImageAsync(string imageUrl, string cardId)
        {
            if (string.IsNullOrEmpty(imageUrl)) return;

            // Use .avif because that's what Lorcast serves by default
            string localFolder = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "images", "cards");
            string localPath = Path.Combine(localFolder, $"{cardId}.avif");

            // Check if we already have it
            if (File.Exists(localPath)) return;

            try
            {
                Directory.CreateDirectory(localFolder);
                var imageBytes = await _http.GetByteArrayAsync(imageUrl);
                await File.WriteAllBytesAsync(localPath, imageBytes);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Image skip for {cardId}: {ex.Message}");
            }
        }

        public async Task<MetaData> GetMetaDataAsync()
        {
            if (!File.Exists(_metaDataPath)) return new MetaData();

            var json = await File.ReadAllTextAsync(_metaDataPath);
            return JsonSerializer.Deserialize<MetaData>(json) ?? new MetaData();
        }

        private async Task SaveMetaDataAsync(MetaData meta)
        {
            var json = JsonSerializer.Serialize(meta, new JsonSerializerOptions { WriteIndented = true });
            await File.WriteAllTextAsync(_metaDataPath, json);
        }

        //for future force reysnc
        public async Task ForceSyncAsync()
        {
            // Fetch the current meta so we can update it
            var meta = await GetMetaDataAsync();
            await RefreshAllDataAsync();
        }
    }
}
