using System.Text.RegularExpressions;
using Lorcana_001.Models;
using Microsoft.AspNetCore.Identity;

namespace Lorcana_001.Services
{
    public enum PasswordCheck
    {
        Correct,
        Wrong,
        NeedsPassword,
    }

    /// <summary>
    /// The accounts in App_Data/user.json. The file is read every time, so edits made
    /// by hand apply without a restart.
    /// </summary>
    public class UserStore
    {
        public const string DefaultAdminName = "admin";
        public const int MinimumPasswordLength = 8;

        // Usernames are used in file names, so keep them simple
        private static readonly Regex ValidUsername = new("^[A-Za-z0-9_-]{1,32}$");

        private readonly string _filePath;
        private readonly SemaphoreSlim _lock = new(1, 1);
        private readonly PasswordHasher<UserAccount> _hasher = new();

        public UserStore(IWebHostEnvironment env)
        {
            _filePath = env.PrivateFile("user.json");
        }

        public static bool IsValidUsername(string? username) =>
            username != null && ValidUsername.IsMatch(username);

        public Task<List<UserAccount>> GetAllAsync() => LockedAsync(ReadAsync);

        public async Task<UserAccount?> FindAsync(string username) => Find(await GetAllAsync(), username);

        /// <summary>
        /// If there are no accounts at all, creates the seed accounts, making sure one of
        /// them is an admin. Returns the first admin.
        /// </summary>
        public Task<UserAccount?> EnsureAdminAsync(IEnumerable<SeedUser>? seeds = null) => LockedAsync(async () =>
        {
            var users = await ReadAsync();
            if (users.Count == 0)
            {
                foreach (var seed in seeds ?? Enumerable.Empty<SeedUser>())
                {
                    if (!IsValidUsername(seed.Username) || Find(users, seed.Username) != null) continue;

                    var user = new UserAccount { Username = seed.Username, Role = Normalize(seed.Role) };
                    // Seed passwords may be shorter than ones chosen in the app
                    if (seed.Password.Length > 0) user.Password = _hasher.HashPassword(user, seed.Password);
                    users.Add(user);
                }

                if (users.All(u => u.Role != Roles.Admin))
                {
                    users.Add(new UserAccount { Username = DefaultAdminName, Role = Roles.Admin });
                }
                await WriteAsync(users);
            }

            return users.FirstOrDefault(u => u.Role == Roles.Admin);
        });

        public async Task<(PasswordCheck Result, UserAccount? User)> CheckPasswordAsync(string username, string password)
        {
            var user = await FindAsync(username);
            if (user == null) return (PasswordCheck.Wrong, null);
            if (user.NeedsPassword) return (PasswordCheck.NeedsPassword, user);

            try
            {
                return _hasher.VerifyHashedPassword(user, user.Password, password) == PasswordVerificationResult.Failed
                    ? (PasswordCheck.Wrong, null)
                    : (PasswordCheck.Correct, user);
            }
            catch (FormatException)
            {
                // Something other than a hash was typed into the file
                return (PasswordCheck.Wrong, null);
            }
        }

        /// <summary>
        /// Sets the password of an account that doesn't have one. Returns null otherwise.
        /// </summary>
        public Task<UserAccount?> SetFirstPasswordAsync(string username, string password) => LockedAsync(async () =>
        {
            if (password.Length < MinimumPasswordLength) return null;

            var users = await ReadAsync();
            var user = Find(users, username);
            if (user == null || !user.NeedsPassword) return null;

            user.Password = _hasher.HashPassword(user, password);
            await WriteAsync(users);
            return user;
        });

        // The changes below return an error message, or null when they worked

        public Task<string?> AddAsync(string username, string role) => ChangeAsync(users =>
        {
            if (!IsValidUsername(username)) return "Use 1 to 32 letters, numbers, hyphens or underscores.";
            if (Find(users, username) != null) return "That username is taken.";

            users.Add(new UserAccount { Username = username, Role = Normalize(role) });
            return null;
        });

        public Task<string?> SetRoleAsync(string username, string role) => ChangeAsync(users =>
        {
            var user = Find(users, username);
            if (user == null) return "No such user.";
            if (Normalize(role) != Roles.Admin && IsLastAdmin(users, user)) return "There must be at least one admin.";

            user.Role = Normalize(role);
            return null;
        });

        public Task<string?> ResetPasswordAsync(string username) => ChangeAsync(users =>
        {
            var user = Find(users, username);
            if (user == null) return "No such user.";

            user.Password = "";
            return null;
        });

        public Task<string?> RemoveAsync(string username) => ChangeAsync(users =>
        {
            var user = Find(users, username);
            if (user == null) return "No such user.";
            if (IsLastAdmin(users, user)) return "There must be at least one admin.";

            users.Remove(user);
            return null;
        });

        private Task<string?> ChangeAsync(Func<List<UserAccount>, string?> change) => LockedAsync(async () =>
        {
            var users = await ReadAsync();
            var error = change(users);
            if (error == null) await WriteAsync(users);
            return error;
        });

        private async Task<T> LockedAsync<T>(Func<Task<T>> action)
        {
            await _lock.WaitAsync();
            try
            {
                return await action();
            }
            finally
            {
                _lock.Release();
            }
        }

        private async Task<List<UserAccount>> ReadAsync()
        {
            var users = await JsonStore.ReadAsync<List<UserAccount>>(_filePath);
            foreach (var user in users) user.Role = Normalize(user.Role);
            return users;
        }

        private Task WriteAsync(List<UserAccount> users) => JsonStore.WriteAsync(_filePath, users);

        private static UserAccount? Find(List<UserAccount> users, string username) =>
            users.FirstOrDefault(u => IsValidUsername(u.Username)
                && u.Username.Equals(username, StringComparison.OrdinalIgnoreCase));

        // Anything that isn't Admin is a Player
        private static string Normalize(string? role) =>
            Roles.Admin.Equals(role, StringComparison.OrdinalIgnoreCase) ? Roles.Admin : Roles.Player;

        private static bool IsLastAdmin(List<UserAccount> users, UserAccount user) =>
            user.Role == Roles.Admin && users.Count(u => u.Role == Roles.Admin) == 1;
    }
}
