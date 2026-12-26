using Lorcana_001.Models;

namespace Lorcana_001.Services
{
    /// <summary>
    /// Cards added by hand, for ones Lorcast doesn't have.
    /// </summary>
    public class ManualCardService
    {
        private readonly IWebHostEnvironment _env;
        private readonly ILogger<ManualCardService> _logger;
        private readonly string _cardDataPath;

        public ManualCardService(IWebHostEnvironment env, ILogger<ManualCardService> logger)
        {
            _env = env;
            _logger = logger;
            _cardDataPath = env.DataFile("secondarycards.json");
        }

        // A damaged file must not stop the official cards from showing
        public async Task<List<Card>> LoadSecondaryCardsAsync()
        {
            try
            {
                return await JsonStore.ReadAsync<List<Card>>(_cardDataPath);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Could not load manual cards from {Path}", _cardDataPath);
                return new List<Card>();
            }
        }

        public async Task SaveNewCardAsync(Card newCard)
        {
            // Read first and let errors through, so a damaged file is never overwritten
            var cards = await JsonStore.ReadAsync<List<Card>>(_cardDataPath);

            // Generate a unique file name and give the card a copy of the placeholder image
            string timestamp = DateTime.Now.ToString("yyyyMMddHHmm");
            string cleanName = string.Concat(newCard.Name.Split(Path.GetInvalidFileNameChars())).Replace(" ", "_");
            string fileName = $"{cleanName}_{timestamp}.png";

            Directory.CreateDirectory(_env.CustomImageFolder());
            if (File.Exists(_env.PlaceholderImage()))
            {
                File.Copy(_env.PlaceholderImage(), Path.Combine(_env.CustomImageFolder(), fileName));
            }

            newCard.ImageUris ??= new ImageUris();
            newCard.ImageUris.Digital ??= new DigitalUris();
            newCard.ImageUris.Digital.LocalImage = $"/custom-images/{fileName}";

            cards.Add(newCard);
            await JsonStore.WriteAsync(_cardDataPath, cards);
        }
    }
}
