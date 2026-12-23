using Lorcana_001.Models;
using System.Text.Json;

namespace Lorcana_001.Services
{
    public class InventoryService
    {
        public IReadOnlyDictionary<string, InventoryItem> Items => items;


        private readonly string filePath;
        // Using a Dictionary for O(1) lookup speed
        private Dictionary<string, InventoryItem> items = new();
        // Serializes concurrent SaveAsync calls so overlapping writes can't corrupt the file
        private readonly SemaphoreSlim _saveLock = new(1, 1);

        public InventoryService(IWebHostEnvironment env)
        {
            filePath = Path.Combine(env.WebRootPath, "data/inventory.json");
        }

        public async Task LoadAsync()
        {
            if (File.Exists(filePath))
            {
                var json = await File.ReadAllTextAsync(filePath);
                // Adjusting to handle the List inside your JSON
                var list = JsonSerializer.Deserialize<List<InventoryItem>>(json) ?? new();
                items = list.ToDictionary(i => i.CardKey);
            }
        }

        public async Task SaveAsync()
        {
            await _saveLock.WaitAsync();
            try
            {
                // Convert dictionary back to list for JSON storage
                var json = JsonSerializer.Serialize(items.Values.ToList(), new JsonSerializerOptions { WriteIndented = true });
                await File.WriteAllTextAsync(filePath, json);
            }
            finally
            {
                _saveLock.Release();
            }
        }

        /// <summary>
        /// Changes the owned counts for a card. Counts never drop below zero.
        /// </summary>
        // Updated to accept price data during the "Add" process
        public void AdjustCount(string key, int normalDelta, int foilDelta, Card cardData = null)
        {
            if (!items.TryGetValue(key, out var item))
            {
                item = new InventoryItem { CardKey = key };
                items.Add(key, item);
            }

            item.Count = Math.Max(0, item.Count + normalDelta);
            item.FoilCount = Math.Max(0, item.FoilCount + foilDelta);

            // If we have fresh card data (from the UI/API), sync the price snapshot
            if (cardData != null)
            {
                item.LastKnownPrice = cardData.Prices?.Usd;
                item.LastKnownFoilPrice = cardData.Prices?.UsdFoil;
                item.PriceLastUpdated = DateTime.Now;
            }
        }

        public InventoryItem Get(string key) => items.GetValueOrDefault(key);

        // Helper to get a count for the UI without null checks
        public int GetTotalCount(string key)
        {
            var item = Get(key);
            return (item?.Count ?? 0) + (item?.FoilCount ?? 0);
        }

        public int GetCount(string cardId)
        {
            InventoryItem? item = items.GetValueOrDefault(cardId);
            return item?.Count ?? 0;
        }

        public int GetFoilCount(string cardId)
        {
            InventoryItem? item = items.GetValueOrDefault(cardId);
            return item?.FoilCount ?? 0;
        }

    }
}