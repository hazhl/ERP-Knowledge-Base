
using System.Text;

namespace ErpKnowledgeBase.Api.Services.Search;

/// <summary>
/// Provides consistent Arabic and English text normalization
/// for search queries and bilingual terminology.
/// Original documentation content is never modified.
/// </summary>
public static class SearchTextNormalizer
{
    /// <summary>
    /// Normalizes search text while preserving meaningful
    /// punctuation, numbers and technical identifiers.
    /// </summary>
    public static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(text.Length);

        var pendingSpace = false;

        foreach (var character in text)
        {
            // Remove Arabic diacritics and tatweel.

            if (IsIgnoredArabicCharacter(character))
            {
                continue;
            }


            // Collapse consecutive whitespace.

            if (char.IsWhiteSpace(character))
            {
                if (builder.Length > 0)
                {
                    pendingSpace = true;
                }

                continue;
            }


            // Insert one space between words.

            if (pendingSpace)
            {
                builder.Append(' ');

                pendingSpace = false;
            }


            // Normalize Arabic Alef variants.

            var normalizedCharacter = character switch
            {
                'أ' => 'ا',
                'إ' => 'ا',
                'آ' => 'ا',
                'ٱ' => 'ا',

                _ => character
            };


            // Normalize English capitalization.

            builder.Append(
                char.ToUpperInvariant(normalizedCharacter));
        }

        return builder.ToString();
    }


    /// <summary>
    /// Identifies Arabic formatting and pronunciation
    /// marks that should not affect search matching.
    /// </summary>
    private static bool IsIgnoredArabicCharacter(char character)
    {
        return
            character == '\u0640' ||

            (character >= '\u064B' &&
             character <= '\u065F') ||

            character == '\u0670';
    }
}
