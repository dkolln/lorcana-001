using Lorcana_001.Models;

namespace Lorcana_001.Services
{
    /// <summary>
    /// Picks the image to show for a card, and downloads it the first time it is needed.
    /// The browser only ever asks this app for images.
    /// </summary>
    public class CardImageService
    {
        private const string PlaceholderUrl = "/placeholder.png";

        private readonly IHttpClientFactory _httpFactory;
        private readonly ILogger<CardImageService> _logger;
        private readonly string _imageFolder;

        public CardImageService(IWebHostEnvironment env, IHttpClientFactory httpFactory, ILogger<CardImageService> logger)
        {
            _imageFolder = env.CardImageFolder();
            _httpFactory = httpFactory;
            _logger = logger;
        }

        public string GetSource(Card card)
        {
            // A downloaded copy first, then a custom image, then one the app can download
            var url = $"/images/cards/{card.Id}.avif";
            if (File.Exists(PathFor(card))) return url;

            return card.ImageUris?.Digital?.LocalImage
                ?? (RemoteUrl(card) != null ? url : PlaceholderUrl);
        }

        /// <summary>
        /// Returns the downloaded image's path, or null if there isn't one to be had.
        /// </summary>
        public async Task<string?> EnsureDownloadedAsync(Card card)
        {
            var path = PathFor(card);
            if (File.Exists(path)) return path;

            var remote = RemoteUrl(card);
            if (remote == null) return null;

            try
            {
                var bytes = await _httpFactory.CreateClient(DataManagementService.LorcastClientName).GetByteArrayAsync(remote);

                // Swap the finished file in, so a half-downloaded image is never kept
                Directory.CreateDirectory(_imageFolder);
                var tempPath = $"{path}.{Guid.NewGuid():N}.tmp";
                await File.WriteAllBytesAsync(tempPath, bytes);
                File.Move(tempPath, path, overwrite: true);
                return path;
            }
            catch (Exception ex)
            {
                _logger.LogWarning("Could not download the image for {CardId}: {Error}", card.Id, ex.Message);
                return File.Exists(path) ? path : null; // another request may have got there first
            }
        }

        private string PathFor(Card card) => Path.Combine(_imageFolder, $"{card.Id}.avif");

        private static string? RemoteUrl(Card card)
        {
            var digital = card.ImageUris?.Digital;
            return digital?.Large ?? digital?.Normal ?? digital?.Small;
        }
    }
}
