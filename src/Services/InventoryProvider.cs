using System.Collections.Concurrent;

namespace Lorcana_001.Services
{
    /// <summary>
    /// Hands out each user's inventory. All of a user's tabs share one instance.
    /// </summary>
    public class InventoryProvider
    {
        private readonly string _folder;
        private readonly string _sharedInventoryPath;
        private readonly ConcurrentDictionary<string, InventoryService> _inventories = new();

        public InventoryProvider(IWebHostEnvironment env)
        {
            _folder = env.PrivateFile("inventory");
            _sharedInventoryPath = env.DataFile("inventory.json");
        }

        public InventoryService For(string username)
        {
            if (!UserStore.IsValidUsername(username))
                throw new ArgumentException("Not a valid username.", nameof(username));

            return _inventories.GetOrAdd(username.ToLowerInvariant(), name => new InventoryService(PathFor(name)));
        }

        /// <summary>
        /// Gives the inventory from before there were users to one of them. Only happens
        /// while no user has an inventory, and the original file is left where it is.
        /// </summary>
        public void ImportSharedInventory(string username)
        {
            if (Directory.Exists(_folder) || !File.Exists(_sharedInventoryPath)) return;

            Directory.CreateDirectory(_folder);
            File.Copy(_sharedInventoryPath, PathFor(username.ToLowerInvariant()));
        }

        private string PathFor(string name) => Path.Combine(_folder, $"{name}.json");
    }
}
