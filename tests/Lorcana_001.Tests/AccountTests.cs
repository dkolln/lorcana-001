using Lorcana_001.Models;
using Lorcana_001.Services;
using Xunit;

namespace Lorcana_001.Tests
{
    public class AccountTests : IDisposable
    {
        private const string TestPassword = "correct horse battery";

        private readonly TestWebRoot _root = new();
        private readonly UserStore _users;

        public AccountTests() => _users = new UserStore(_root);

        public void Dispose() => _root.Dispose();

        private string UserFile => _root.PrivateFile("user.json");

        [Fact]
        public async Task FirstRunCreatesAnAdminWhoMustChooseAPassword()
        {
            var admin = await _users.EnsureAdminAsync();

            Assert.Equal(Roles.Admin, admin!.Role);
            var (result, _) = await _users.CheckPasswordAsync("admin", "");
            Assert.Equal(PasswordCheck.NeedsPassword, result);
        }

        [Fact]
        public async Task SeedAccountsAreCreatedOnceWithHashedPasswords()
        {
            var seeds = new[]
            {
                new SeedUser { Username = "boss", Password = "seed-secret", Role = Roles.Admin },
                new SeedUser { Username = "player", Password = "pw", Role = Roles.Player },
            };

            Assert.Equal("boss", (await _users.EnsureAdminAsync(seeds))!.Username);
            Assert.DoesNotContain("seed-secret", File.ReadAllText(UserFile));
            Assert.Equal(PasswordCheck.Correct, (await _users.CheckPasswordAsync("player", "pw")).Result);

            await _users.RemoveAsync("player");
            await _users.EnsureAdminAsync(seeds); // a restart must not bring it back
            Assert.Null(await _users.FindAsync("player"));
        }

        [Fact]
        public async Task ChosenPasswordIsStoredAsAHashAndCannotBeReplaced()
        {
            await _users.EnsureAdminAsync();

            Assert.NotNull(await _users.SetFirstPasswordAsync("ADMIN", TestPassword));

            Assert.DoesNotContain(TestPassword, File.ReadAllText(UserFile));
            Assert.Equal(PasswordCheck.Correct, (await _users.CheckPasswordAsync("admin", TestPassword)).Result);
            Assert.Equal(PasswordCheck.Wrong, (await _users.CheckPasswordAsync("admin", "")).Result);
            Assert.Null(await _users.SetFirstPasswordAsync("admin", "someone else's"));
        }

        [Fact]
        public async Task ResetPasswordCanBeChosenAgain()
        {
            await _users.EnsureAdminAsync();
            await _users.SetFirstPasswordAsync("admin", TestPassword);

            await _users.ResetPasswordAsync("admin");

            Assert.Equal(PasswordCheck.NeedsPassword, (await _users.CheckPasswordAsync("admin", TestPassword)).Result);
        }

        [Fact]
        public async Task TheLastAdminCannotBeRemovedOrDemoted()
        {
            await _users.EnsureAdminAsync();

            Assert.NotNull(await _users.RemoveAsync("admin"));
            Assert.NotNull(await _users.SetRoleAsync("admin", Roles.Player));
            Assert.Equal(Roles.Admin, (await _users.FindAsync("admin"))!.Role);
        }

        [Theory]
        [InlineData("../escape")]
        [InlineData("has space")]
        [InlineData("")]
        public async Task UsernamesThatCouldNotBeFileNamesAreRefused(string username)
        {
            Assert.NotNull(await _users.AddAsync(username, Roles.Player));
            Assert.Throws<ArgumentException>(() => new InventoryProvider(_root).For(username));
        }

        [Fact]
        public async Task EachUserHasTheirOwnInventory()
        {
            var inventories = new InventoryProvider(_root);

            await inventories.For("ann").AdjustCountAsync("a", 2, 0);
            await inventories.For("bob").AdjustCountAsync("b", 1, 0);

            Assert.Same(inventories.For("ann"), inventories.For("ANN"));
            Assert.Equal(0, inventories.For("ann").GetCount("b"));
            Assert.Equal(2, inventories.For("ann").GetCount("a"));
        }

        [Fact]
        public async Task TheOldSharedInventoryGoesToTheAdminOnce()
        {
            var shared = _root.DataFile("inventory.json");
            File.WriteAllText(shared, """[{"CardKey":"a","Count":2,"FoilCount":0}]""");
            var inventories = new InventoryProvider(_root);

            inventories.ImportSharedInventory("admin");
            await inventories.For("admin").AdjustCountAsync("a", 1, 0);
            inventories.ImportSharedInventory("admin"); // a restart must not undo the change

            var reloaded = new InventoryProvider(_root).For("admin");
            await reloaded.LoadAsync();
            Assert.Equal(3, reloaded.GetCount("a"));
            Assert.Contains("\"Count\":2", File.ReadAllText(shared)); // original untouched
        }

        [Fact]
        public async Task UsersGetStartingInventoriesWithoutLosingTheirOwn()
        {
            var folder = Path.Combine(_root.ContentRootPath, "starting-data");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "admin.json"), """[{"CardKey":"a","Count":2,"FoilCount":0}]""");
            File.WriteAllText(Path.Combine(folder, "user1.json"), """[{"CardKey":"b","Count":4,"FoilCount":0}]""");
            await new InventoryProvider(_root).For("admin").AdjustCountAsync("c", 1, 0); // already has cards
            var inventories = new InventoryProvider(_root);

            inventories.ImportStartingInventories();

            var admins = inventories.For("admin");
            var players = inventories.For("user1");
            await admins.LoadAsync();
            await players.LoadAsync();
            Assert.Equal(0, admins.GetCount("a"));
            Assert.Equal(1, admins.GetCount("c"));
            Assert.Equal(4, players.GetCount("b"));
        }

        [Fact]
        public async Task TasksCanBeAddedTickedAndRemoved()
        {
            var todos = new TodoService(_root);

            var added = await todos.AddAsync("  Define decks  ");
            Assert.Equal("Define decks", added.Single().Title);

            await todos.SetDoneAsync(added[0].Id, true);
            Assert.True((await new TodoService(_root).GetAllAsync()).Single().Done);

            Assert.Empty(await todos.RemoveAsync(added[0].Id));
        }

        [Theory]
        [InlineData("/inventory", "/inventory")]
        [InlineData("https://example.com", "/")]
        [InlineData("//example.com", "/")]
        [InlineData("/\\example.com", "/")]
        [InlineData(null, "/")]
        public void ReturnAddressStaysOnThisSite(string? url, string expected)
        {
            Assert.Equal(expected, UserSession.LocalUrlOrHome(url));
        }
    }
}
