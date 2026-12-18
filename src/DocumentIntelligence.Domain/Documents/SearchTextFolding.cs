using System.Globalization;
using System.Text;

namespace DocumentIntelligence.Domain.Documents;

/// <summary>
/// Folds text for diacritic-insensitive search (SRCH-3): removes combining accents
/// (ą→a, ż→z, ó→o) and maps letters that have no Unicode decomposition, such as ł→l,
/// which SQL Server full-text accent insensitivity does not fold (ADR 0003).
/// The same folding is applied to stored page text and to search terms.
/// </summary>
public static class SearchTextFolding
{
    public static string Fold(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var decomposed = text.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            builder.Append(character switch
            {
                'ł' => 'l',
                'Ł' => 'L',
                'đ' => 'd',
                'Đ' => 'D',
                'ø' => 'o',
                'Ø' => 'O',
                _ => character,
            });
        }

        return builder.ToString().Normalize(NormalizationForm.FormC);
    }
}
