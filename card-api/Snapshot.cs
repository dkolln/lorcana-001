using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace CardApi
{
    /// <summary>
    /// A downloaded copy of the card API:
    /// sets.json, sets/{set id}.json, images/{card id}.avif and complete.txt.
    /// </summary>
    public class Snapshot
    {
        // Ids come from the API and are used in file names
        private static readonly Regex SafeId = new("^[A-Za-z0-9_-]+$");

        private readonly string _folder;

        public Snapshot(string folder) => _folder = folder;

        public string SetListPath => Path.Combine(_folder, "sets.json");

        // Written last, so it only exists once everything else does
        public string CompleteMarkerPath => Path.Combine(_folder, "complete.txt");

        public bool IsComplete => File.Exists(CompleteMarkerPath) && File.Exists(SetListPath);

        public string SetPath(string setId) => Path.Combine(_folder, "sets", $"{Checked(setId)}.json");

        public string ImagePath(string cardId) => Path.Combine(_folder, "images", $"{Checked(cardId)}.avif");

        public static bool IsSafeId(string? id) => id != null && SafeId.IsMatch(id);

        /// <summary>
        /// The cards of a set, found by set id or code, with image addresses that point at
        /// <paramref name="baseUrl"/>. Returns null if the set isn't in the snapshot.
        /// </summary>
        public async Task<string?> ReadSetAsync(string idOrCode, string baseUrl)
        {
            if (!File.Exists(SetListPath)) return null;

            var sets = JsonNode.Parse(await File.ReadAllTextAsync(SetListPath))?["results"]?.AsArray();
            var set = sets?.FirstOrDefault(s => (string?)s?["id"] == idOrCode || (string?)s?["code"] == idOrCode);
            var setId = (string?)set?["id"];
            if (!IsSafeId(setId) || !File.Exists(SetPath(setId!))) return null;

            var cards = JsonNode.Parse(await File.ReadAllTextAsync(SetPath(setId!)))!.AsArray();
            foreach (var card in cards)
            {
                if (card?["image_uris"]?["digital"] is not JsonObject digital) continue;

                var cardId = (string?)card["id"];
                if (!IsSafeId(cardId) || !File.Exists(ImagePath(cardId!)))
                {
                    card["image_uris"] = null;
                    continue;
                }

                // Only the large image is kept, so every size points at it
                foreach (var size in digital.Select(p => p.Key).ToList())
                {
                    digital[size] = $"{baseUrl}/images/{cardId}.avif";
                }
            }

            return cards.ToJsonString();
        }

        private static string Checked(string id) =>
            IsSafeId(id) ? id : throw new InvalidDataException($"'{id}' is not a usable id.");
    }
}
