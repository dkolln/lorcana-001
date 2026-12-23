using System.Text.Json;
using Lorcana_001.Models;

namespace Lorcana_001.Services
{
    public class ManualCardService
    {
        private readonly string _secondaryDataPath;

        public ManualCardService()
        {
            // Set path to wwwroot/data/secondarycards.json
            var dataFolder = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "data");

            // Ensure the directory exists so we don't get IO errors
            if (!Directory.Exists(dataFolder)) Directory.CreateDirectory(dataFolder);

            _secondaryDataPath = Path.Combine(dataFolder, "secondarycards.json");
        }

        public async Task<List<Card>> LoadSecondaryCardsAsync()
        {
            try
            {
                if (!File.Exists(_secondaryDataPath)) return new List<Card>();

                var json = await File.ReadAllTextAsync(_secondaryDataPath);

                // If the file is just empty text, return a new list
                if (string.IsNullOrWhiteSpace(json)) return new List<Card>();

                var result = JsonSerializer.Deserialize<List<Card>>(json, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

                // The "Null Coalescing" operator: If result is null, give me a new List instead.
                return result ?? new List<Card>();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error: {ex.Message}");
                return new List<Card>(); // Always return a list, never a null
            }
        }

        public async Task SaveNewCardAsync(Card newCard)
        {
            // 1. Generate unique file/key info
            string timestamp = DateTime.Now.ToString("yyyyMMddHHmm");
            string cleanName = string.Concat(newCard.Name.Split(Path.GetInvalidFileNameChars())).Replace(" ", "_");
            string fileName = $"{cleanName}_{timestamp}.png";

            // 2. Set the paths
            string customFolderPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "custom-images");
            string fullPath = Path.Combine(customFolderPath, fileName);

            // 3. Ensure the folder exists and copy the master placeholder
            Directory.CreateDirectory(customFolderPath);
            string masterPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "placeholder.png");

            if (File.Exists(masterPath))
            {
                File.Copy(masterPath, fullPath);
            }

            // 4. Update card object before saving to JSON
            newCard.Image_Uris ??= new ImageUris();
            newCard.Image_Uris.Digital ??= new DigitalUris();
            newCard.Image_Uris.Digital.LocalImage = $"/custom-images/{fileName}";

            var currentCards = await LoadSecondaryCardsAsync();

            currentCards.Add(newCard);

            var json = JsonSerializer.Serialize(currentCards, new JsonSerializerOptions
            {
                WriteIndented = true
            });

            await File.WriteAllTextAsync(_secondaryDataPath, json);
        }
    }
}