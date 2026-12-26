using Lorcana_001.Models;

namespace Lorcana_001.Services
{
    /// <summary>
    /// One user's owned cards. Get it from <see cref="InventoryProvider"/>, so their
    /// tabs share it and can't overwrite each other's changes.
    /// </summary>
    public class InventoryService
    {
        private readonly string _filePath;

        // Serializes loading and saving
        private readonly SemaphoreSlim _lock = new(1, 1);

        // Replaced, never modified, so it can be read at any time without the lock
        private volatile IReadOnlyDictionary<string, InventoryItem> _items = new Dictionary<string, InventoryItem>();
        private bool _isLoaded;

        public InventoryService(string filePath)
        {
            _filePath = filePath;
        }

        public IReadOnlyDictionary<string, InventoryItem> Items => _items;

        public async Task LoadAsync()
        {
            await _lock.WaitAsync();
            try
            {
                await EnsureLoadedAsync();
            }
            finally
            {
                _lock.Release();
            }
        }

        /// <summary>
        /// Changes the owned counts for a card and saves. Counts never drop below zero.
        /// Pass the card to record its current prices.
        /// </summary>
        public async Task AdjustCountAsync(string cardId, int normalDelta, int foilDelta, Card? cardData = null)
        {
            await _lock.WaitAsync();
            try
            {
                // Never save without what's already on disk
                await EnsureLoadedAsync();

                var items = new Dictionary<string, InventoryItem>(_items);
                var item = items.TryGetValue(cardId, out var existing)
                    ? existing.Copy()
                    : new InventoryItem { CardKey = cardId };

                item.Count = Math.Max(0, item.Count + normalDelta);
                item.FoilCount = Math.Max(0, item.FoilCount + foilDelta);

                if (cardData != null)
                {
                    item.LastKnownPrice = cardData.Prices?.Usd;
                    item.LastKnownFoilPrice = cardData.Prices?.UsdFoil;
                    item.PriceLastUpdated = DateTime.Now;
                }

                items[cardId] = item;
                await JsonStore.WriteAsync(_filePath, items.Values.ToList());

                // Only show the change once it is on disk
                _items = items;
            }
            finally
            {
                _lock.Release();
            }
        }

        public int GetCount(string cardId) => _items.GetValueOrDefault(cardId)?.Count ?? 0;

        public int GetFoilCount(string cardId) => _items.GetValueOrDefault(cardId)?.FoilCount ?? 0;

        public int GetTotalCount(string cardId) => GetCount(cardId) + GetFoilCount(cardId);

        private async Task EnsureLoadedAsync()
        {
            if (_isLoaded) return;

            var list = await JsonStore.ReadAsync<List<InventoryItem>>(_filePath);
            _items = list.ToDictionary(i => i.CardKey);
            _isLoaded = true;
        }
    }
}
