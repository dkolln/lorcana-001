namespace Lorcana_001.Services
{
    /// <summary>
    /// Where the app keeps its files. Card data lives under the web root. Anything about
    /// users lives in App_Data, which the web server never serves.
    /// </summary>
    public static class DataPaths
    {
        public static string PrivateFile(this IWebHostEnvironment env, string fileName) =>
            Path.Combine(env.ContentRootPath, "App_Data", fileName);

        public static string DataFile(this IWebHostEnvironment env, string fileName) =>
            Path.Combine(env.WebRootPath, "data", fileName);

        public static string CardImageFolder(this IWebHostEnvironment env) =>
            Path.Combine(env.WebRootPath, "images", "cards");

        public static string CustomImageFolder(this IWebHostEnvironment env) =>
            Path.Combine(env.WebRootPath, "custom-images");

        public static string PlaceholderImage(this IWebHostEnvironment env) =>
            Path.Combine(env.WebRootPath, "placeholder.png");
    }
}
