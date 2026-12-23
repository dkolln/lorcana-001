using Lorcana_001.Models;

namespace Lorcana_001.Services
{
    public class CardManagerService
    {
        private readonly DataManagementService _official;
        private readonly ManualCardService _manual;

        public List<Card> AllCards { get; private set; } = new();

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

            // 2. Merge lists (keeping official cards as priority)
            var officialNames = new HashSet<string>(officialCards.Select(c => c.Name.ToLower()));
            var filteredManual = manualCards.Where(c => !officialNames.Contains(c.Name.ToLower())).ToList();

            AllCards = officialCards.Concat(filteredManual).ToList();

            return AllCards;
        }
    }
}