using Lorcana_001.Models;
using System.Text.Json;

namespace Lorcana_001.Services
{
    public class CardManagerService
    {
        private readonly DataManagementService _official;
        private readonly ManualCardService _manual;

        public List<Card> AllCards { get; private set; } = new();
        public List<Card> FilteredCards { get; private set; } = new();

        // This stays so the Search method can see it later
        private Dictionary<string, InventoryItem> _inventoryMap = new();

        public CardManagerService(DataManagementService official, ManualCardService manual)
        {
            _official = official;
            _manual = manual;
        }

        public async Task<List<Card>> LoadLocalAsync()
        {
            // 1. Load cards from both sources
            var officialCards = await _official.LoadCardsAsync();
            var manualCards = await _manual.LoadSecondaryCardsAsync();

            // 2. Load inventory and map it by CardKey
            if (File.Exists("inventory.json"))
            {
                var inventoryJson = await File.ReadAllTextAsync("inventory.json");
                var inventoryList = JsonSerializer.Deserialize<List<InventoryItem>>(inventoryJson) ?? new();

                // Map the JSON "CardKey" to the dictionary key
                _inventoryMap = inventoryList
                    .Where(i => !string.IsNullOrEmpty(i.CardKey))
                    .ToDictionary(i => i.CardKey, i => i);
            }

            // 3. Merge lists (keeping official cards as priority)
            var officialNames = new HashSet<string>(officialCards.Select(c => c.Name.ToLower()));
            var filteredManual = manualCards.Where(c => !officialNames.Contains(c.Name.ToLower())).ToList();

            AllCards = officialCards.Concat(filteredManual).ToList();

            // 4. Initial view
            FilteredCards = SearchAndSortCards(string.Empty);

            return AllCards;
        }

        public List<Card> SearchAndSortCards(string searchTerm)
        {
            // Guard: Return empty if no search term provided
            if (string.IsNullOrWhiteSpace(searchTerm))
            {
                return new List<Card>();
            }

            return AllCards
                .Where(c =>
                    (c.Name?.Contains(searchTerm, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (c.Version?.Contains(searchTerm, StringComparison.OrdinalIgnoreCase) ?? false))
                // SORT 1: Check the dictionary for ownership
                .OrderByDescending(c =>
                {
                    // Match Card.Id against inventory.json CardKey
                    if (_inventoryMap.TryGetValue(c.Id, out var inv))
                    {
                        return inv.Count > 0 || inv.FoilCount > 0;
                    }
                    return false;
                })
                // SORT 2: Alphabetical Name
                .ThenBy(c => c.Name)
                // SORT 3: Alphabetical Version
                .ThenBy(c => c.Version)
                .ToList();
        }
    }
}