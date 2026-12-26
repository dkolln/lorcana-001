using System.Text.Json.Serialization;

namespace Lorcana_001.Models
{
    public static class Roles
    {
        public const string Admin = "Admin";
        public const string Player = "Player";
    }

    // An account to create on first run, listed under SeedUsers in appsettings.json
    public class SeedUser
    {
        public string Username { get; set; } = "";
        public string Role { get; set; } = Roles.Player;
        public string Password { get; set; } = "";
    }

    public class UserAccount
    {
        public string Username { get; set; } = "";
        public string Role { get; set; } = Roles.Player;

        // A salted hash, never the password itself. Blank means the user creates one at next sign in.
        public string Password { get; set; } = "";

        [JsonIgnore]
        public bool NeedsPassword => string.IsNullOrEmpty(Password);
    }
}
