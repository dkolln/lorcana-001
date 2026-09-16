using Microsoft.AspNetCore.Hosting;
using Lorcana_001.Models;
using System.Text.Json;

namespace Lorcana_001.Services
{
    using Microsoft.AspNetCore.Hosting;

    public class LorcastImageService
    {
        private readonly HttpClient _http;
        private readonly string _localFolder;

        public LorcastImageService(HttpClient http, IWebHostEnvironment env)
        {
            _http = http;
            // Points directly to your new folder
            _localFolder = Path.Combine(env.WebRootPath, "lorcast-images");

            if (!Directory.Exists(_localFolder))
                Directory.CreateDirectory(_localFolder);
        }

        public async Task<string> GetSmartImagePath(string cardId, string remoteUrl)
        {
            var fileName = $"{cardId}.avif";
            var localPath = Path.Combine(_localFolder, fileName);
            var webPath = $"lorcast-images/{fileName}";

            // 1. Return local if we already have it
            if (File.Exists(localPath)) return webPath;

            // 2. Otherwise, download it once
            try
            {
                var imageBytes = await _http.GetByteArrayAsync(remoteUrl);
                await File.WriteAllBytesAsync(localPath, imageBytes);
                return webPath;
            }
            catch
            {
                return remoteUrl; // Fallback to live URL if download fails
            }
        }
    }
}
