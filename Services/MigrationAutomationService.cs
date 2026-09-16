using Lorcana_001.Models;

namespace Lorcana_001.Services
{
    public class MigrationAutomationService
    {
        private readonly MigrationService _migrator;
        private readonly CardManagerService _cardService;
        private readonly InventoryService _liveInventory;

        public MigrationAutomationService(
            MigrationService migrator,
            CardManagerService cardService,
            InventoryService liveInventory)
        {
            _migrator = migrator;
            _cardService = cardService;
            _liveInventory = liveInventory;
        }

        public async Task<List<LegacyMigrationItem>> AutoMatchAsync(
            List<LegacyMigrationItem> legacyItems)
        {
            var autoMatched = new List<LegacyMigrationItem>();

            foreach (var item in legacyItems.ToList()) // iterate over a copy
            {
                // Extract name + version
                var full = item.Metadata?.Name ?? "";
                var parts = full.Split(" - ", 2, StringSplitOptions.TrimEntries);

                var oldName = parts.Length > 0 ? parts[0] : "";
                var oldVersion = parts.Length > 1 ? parts[1] : "";

                // Run your existing matching logic
                var matches = _cardService.AllCards
                    .Where(c =>
                        c.Name?.Contains(oldName, StringComparison.OrdinalIgnoreCase) == true &&
                        (
                            (oldVersion != "" && c.Version != null &&
                             c.Version.Contains(oldVersion, StringComparison.OrdinalIgnoreCase))
                            ||
                            c.Version == null
                        )
                    )
                    .ToList();

                if (matches.Count == 1)
                {
                    var newCard = matches[0];

                    // Transfer to live inventory
                    _liveInventory.AdjustCount(
                        newCard.Id,
                        item.Inventory.Count,
                        item.Inventory.FoilCount,
                        newCard
                    );

                    await _liveInventory.SaveAsync();

                    // Append to merged ledger
                    await _migrator.AddMigratedItemAsync(
                        item.Inventory,
                        item.Metadata,
                        newCard
                    );

                    autoMatched.Add(item);
                    legacyItems.Remove(item);

                    Console.WriteLine($"Auto-match: {item.Metadata.Name} → {newCard.Name}");
                }
                else
                {
                    // No match or multiple matches → skip
                    legacyItems.Remove(item);

                    Console.WriteLine(
                        matches.Count == 0
                            ? $"Auto-match: {item.Metadata.Name} → no matches"
                            : $"Auto-match: {item.Metadata.Name} → {matches.Count} matches"
                    );
                }
            }

            return autoMatched;
        }
    }
}
