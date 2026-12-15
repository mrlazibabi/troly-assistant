using System;
using System.Globalization;
using System.Text;

namespace TroLy.Core.Text;

public static class VietnameseText
{
    public static string RemoveDiacritics(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return input;

        var normalizedString = input.Normalize(NormalizationForm.FormD);
        var stringBuilder = new StringBuilder();

        foreach (var c in normalizedString)
        {
            var unicodeCategory = CharUnicodeInfo.GetUnicodeCategory(c);
            if (unicodeCategory != UnicodeCategory.NonSpacingMark)
            {
                stringBuilder.Append(c);
            }
        }

        return stringBuilder.ToString().Normalize(NormalizationForm.FormC)
                                       .Replace("đ", "d")
                                       .Replace("Đ", "D");
    }
}
