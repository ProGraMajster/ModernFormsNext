using System.Globalization;
using System.Text;

namespace ModernFormsNext.Testing;

/// <summary>Creates synthetic catalog strings for opt-in layout tests.</summary>
/// <remarks>Stateless and culture independent. No resources, controls or application settings are modified.</remarks>
public static class PseudoLocalization
{
    /// <summary>Accents literal vowels, expands lines and brackets a localized template.</summary>
    /// <param name="template">A resolved catalog value, before composite formatting or user substitution.</param>
    /// <returns>
    /// The transformed template, or the original for empty text, invalid composite syntax or a dangling mnemonic.
    /// Each line gains one tilde per three literal text elements (rounded up), capped at 64 across
    /// the entry, plus one pair of square brackets around the entry.
    /// </returns>
    /// <remarks>
    /// Preserves .NET composite items and doubled braces, doubled ampersands and the hotkey after
    /// a single ampersand. Control characters, mnemonic markers and format items do not earn padding.
    /// Only standalone ASCII vowels change. Apply explicitly to display strings, excluding paths,
    /// keys, fallback values and user input. Format with the application's usual provider afterwards.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="template"/> is null.</exception>
    /// <example>
    /// <code>
    /// string caption = string.Format(PseudoLocalization.Expand("&amp;Open {0}"), fileName);
    /// </code>
    /// </example>
    public static string Expand(string template)
    {
        ArgumentNullException.ThrowIfNull(template);
        if (template.Length == 0)
            return template;

        // Let the target runtime validate the entire template before changing any literal.
        try
        {
            _ = CompositeFormat.Parse(template);
        }
        catch (FormatException)
        {
            return template;
        }

        var result = new StringBuilder(template.Length).Append('[');
        int remaining = 64;
        int literals = 0;
        bool mnemonic = false;
        for (int i = 0; i < template.Length;)
        {
            char c = template[i];
            if (c is '{' or '}' or '&')
            {
                if (i + 1 < template.Length && template[i + 1] == c)
                {
                    result.Append(c, 2);
                    literals++;
                    i += 2;
                }
                else if (c == '&')
                {
                    result.Append(c);
                    mnemonic = true;
                    i++;
                    continue;
                }
                else
                {
                    // In a validated item the first closing brace ends the specifier.
                    // Any adjacent doubled closing braces belong to the following literal.
                    int end = template.IndexOf('}', i + 1) + 1;
                    result.Append(template, i, end - i);
                    i = end;
                }
            }
            else
            {
                int length = StringInfo.GetNextTextElementLength(template.AsSpan(i));
                // Unicode Prepend characters can share a cluster with following syntax.
                // Always process the syntax even when it is inside that cluster.
                if (length > 1 && template.AsSpan(i, length).IndexOfAny('{', '}', '&') is > 0 and var syntax)
                    length = syntax;
                if (c is '\r' or '\n')
                {
                    if (mnemonic)
                        return template;
                    PadLine();
                }
                else if (!char.IsControl(c))
                {
                    literals++;
                }

                if (length == 1 && !mnemonic)
                    result.Append(Accent(c));
                else
                    result.Append(template, i, length);
                i += length;
            }
            mnemonic = false;
        }

        // A closing marker or padding must never become a new mnemonic.
        if (mnemonic)
            return template;
        PadLine();
        return result.Append(']').ToString();

        void PadLine()
        {
            int count = Math.Min(remaining, (literals + 2) / 3);
            result.Append('~', count);
            remaining -= count;
            literals = 0;
        }
    }

    private static char Accent(char c) => c switch
    {
        'a' => 'á', 'e' => 'ë', 'i' => 'ï', 'o' => 'ö', 'u' => 'ü',
        'A' => 'Á', 'E' => 'Ë', 'I' => 'Ï', 'O' => 'Ö', 'U' => 'Ü',
        _ => c
    };
}
