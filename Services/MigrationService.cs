using Lorcana_001.Models;
using Microsoft.AspNetCore.Hosting;
using System.Text.Json;

public class MigrationService
{
    private readonly IWebHostEnvironment _env;

    public MigrationService(IWebHostEnvironment env)
    {
        _env = env;
    }

    private string DataPath => Path.Combine(_env.WebRootPath, "data");
    private string LegacyInventoryPath => Path.Combine(DataPath, "inventory.json.bak");
    private string LegacyApiPath => Path.Combine(DataPath, "lorcanaapi.json.bak");
    private string MergedPath => Path.Combine(DataPath, "migration_merged.json");

    // ------------------------------------------------------------
    // 1. Load legacy inventory + API metadata (fresh every time)
    // ------------------------------------------------------------
    public async Task<(List<LegacyInventoryItem> legacy, List<LegacyApiCard> api)> LoadLegacyAsync()
    {
        if (!File.Exists(LegacyInventoryPath) || !File.Exists(LegacyApiPath))
            return (new List<LegacyInventoryItem>(), new List<LegacyApiCard>());

        var invJson = await File.ReadAllTextAsync(LegacyInventoryPath);
        var apiJson = await File.ReadAllTextAsync(LegacyApiPath);

        var legacyInventory = JsonSerializer.Deserialize<List<LegacyInventoryItem>>(invJson);
        var legacyApi = JsonSerializer.Deserialize<List<LegacyApiCard>>(apiJson);

        return (legacyInventory, legacyApi);
    }

    // ------------------------------------------------------------
    // 2. Load merged ledger (ONLY migrated items)
    // ------------------------------------------------------------
    public async Task<List<LegacyMigrationItem>> LoadMergedAsync()
    {
        if (!File.Exists(MergedPath))
            return new List<LegacyMigrationItem>();

        var json = await File.ReadAllTextAsync(MergedPath);
        return JsonSerializer.Deserialize<List<LegacyMigrationItem>>(json)
               ?? new List<LegacyMigrationItem>();
    }

    // ------------------------------------------------------------
    // 3. Save merged ledger (append-only behavior)
    // ------------------------------------------------------------
    public async Task SaveMergedAsync(List<LegacyMigrationItem> merged)
    {
        var json = JsonSerializer.Serialize(merged, new JsonSerializerOptions
        {
            WriteIndented = true
        });

        await File.WriteAllTextAsync(MergedPath, json);
    }

    // ------------------------------------------------------------
    // 4. Build list of unmigrated items
    // ------------------------------------------------------------
    public List<LegacyMigrationItem> GetUnmigratedItems(
        List<LegacyInventoryItem> legacy,
        List<LegacyApiCard> api,
        List<LegacyMigrationItem> merged)
    {
        var migratedKeys = merged
            .Select(x => x.Inventory.CardKey)
            .ToHashSet();

        return legacy
            .Where(inv => inv.TotalCount > 0) // only cards you actually own
            .Where(inv => !migratedKeys.Contains(inv.CardKey)) // not migrated yet
            .Select(inv =>
            {
                var meta = api.FirstOrDefault(a => a.Unique_ID == inv.CardKey.Replace("_", "-"))
                           ?? new LegacyApiCard { Name = "Unknown Card" };

                return new LegacyMigrationItem
                {
                    Inventory = inv,
                    Metadata = meta,
                    Processed = false
                };
            })
            .ToList();
    }

    // ------------------------------------------------------------
    // 5. Add a migrated item to the ledger
    // ------------------------------------------------------------
    public async Task AddMigratedItemAsync(
    LegacyInventoryItem oldItem,
    LegacyApiCard oldApiCard,
    Card newCard)
    {
        var merged = await LoadMergedAsync();

        merged.Add(new LegacyMigrationItem
        {
            Inventory = oldItem,     // old counts
            Metadata = oldApiCard,   // old metadata
            NewCard = newCard,       // new card metadata
            Processed = true
        });

        await SaveMergedAsync(merged);
    }


}
