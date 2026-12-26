using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Lorcana_001.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace Lorcana_001.Services
{
    /// <summary>
    /// The sign-in cookie.
    /// </summary>
    public static class UserSession
    {
        private const string StampClaim = "stamp";

        public static Task SignInUserAsync(this HttpContext context, UserAccount user)
        {
            var identity = new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.Name, user.Username),
                new Claim(ClaimTypes.Role, user.Role),
                new Claim(StampClaim, Stamp(user)),
            }, CookieAuthenticationDefaults.AuthenticationScheme);

            return context.SignInAsync(new ClaimsPrincipal(identity));
        }

        // Signs a user out once their account is removed, or their role or password changes
        public static async Task ValidateAsync(CookieValidatePrincipalContext context)
        {
            var name = context.Principal?.Identity?.Name;
            var users = context.HttpContext.RequestServices.GetRequiredService<UserStore>();
            var user = name == null ? null : await users.FindAsync(name);

            if (user == null || context.Principal!.FindFirstValue(StampClaim) != Stamp(user))
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync();
            }
        }

        // Only follow return addresses that stay on this site
        public static string LocalUrlOrHome(string? url) =>
            url is ['/', ..] && url is not ['/', '/' or '\\', ..] ? url : "/";

        private static string Stamp(UserAccount user) =>
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{user.Role}|{user.Password}")));
    }
}
