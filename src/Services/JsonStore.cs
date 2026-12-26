using System.Text.Json;

namespace Lorcana_001.Services
{
    /// <summary>
    /// The one way the app reads and writes JSON.
    /// </summary>
    internal static class JsonStore
    {
        public static readonly JsonSerializerOptions Options = new()
        {
            PropertyNameCaseInsensitive = true,
            WriteIndented = true,
        };

        /// <summary>
        /// Returns an empty value if the file is missing or blank. A damaged file throws,
        /// so callers never mistake it for empty and overwrite it.
        /// </summary>
        public static async Task<T> ReadAsync<T>(string path) where T : class, new()
        {
            if (!File.Exists(path)) return new T();

            var json = await File.ReadAllTextAsync(path);
            if (string.IsNullOrWhiteSpace(json)) return new T();

            return JsonSerializer.Deserialize<T>(json, Options) ?? new T();
        }

        /// <summary>
        /// Writes to a temp file and swaps it in, so a half-written file never replaces a good one.
        /// </summary>
        public static async Task WriteAsync<T>(string path, T value)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);

            var tempPath = path + ".tmp";
            await File.WriteAllTextAsync(tempPath, JsonSerializer.Serialize(value, Options));
            File.Move(tempPath, path, overwrite: true);
        }
    }
}
