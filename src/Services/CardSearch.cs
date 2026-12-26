using Lorcana_001.Models;

namespace Lorcana_001.Services
{
    /// <summary>
    /// What the search boxes match on.
    /// </summary>
    public static class CardSearch
    {
        public static bool Matches(Card card, string term)
        {
            term = term.Trim();
            bool Contains(string? value) => value?.Contains(term, StringComparison.OrdinalIgnoreCase) == true;

            return Contains(card.Name)
                || Contains(card.Version)
                || Contains(card.Set?.Name)
                || Contains(card.Ink)
                || card.Inks?.Any(Contains) == true
                || card.Type?.Any(Contains) == true;
        }
    }
}
