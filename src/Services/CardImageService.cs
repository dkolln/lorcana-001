using Lorcana_001.Models;

namespace Lorcana_001.Services
{
    /// <summary>
    /// Picks the image to show for a card.
    /// </summary>
    public class CardImageService
    {
        private const string PlaceholderUrl = "/placeholder.png";

        private readonly string _imageFolder;

        public CardImageService(IWebHostEnvironment env)
        {
            _imageFolder = env.CardImageFolder();
        }

        public string GetSource(Card card)
        {
            // A downloaded copy first, then a custom image, then Lorcast
            var fileName = $"{card.Id}.avif";
            if (File.Exists(Path.Combine(_imageFolder, fileName))) return $"/images/cards/{fileName}";

            var digital = card.ImageUris?.Digital;
            return digital?.LocalImage
                ?? digital?.Large
                ?? digital?.Normal
                ?? digital?.Small
                ?? PlaceholderUrl;
        }
    }
}
