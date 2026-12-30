using SkiaSharp;

namespace ModernFormsNext;

/// <summary>Defines a fixed, immutable dot grid for one grapheme.</summary>
public sealed record DotMatrixResolution
{
    /// <summary>Creates a grid with five columns and seven rows by default.</summary>
    /// <param name="columns">Horizontal dot count, 1 through 16.</param>
    /// <param name="rows">Vertical dot count, 1 through 16.</param>
    /// <exception cref="ArgumentOutOfRangeException">Either dimension is outside 1 through 16.</exception>
    public DotMatrixResolution(int columns = 5, int rows = 7)
    {
        if (columns is < 1 or > 16) throw new ArgumentOutOfRangeException(nameof(columns));
        if (rows is < 1 or > 16) throw new ArgumentOutOfRangeException(nameof(rows));
        Columns = columns;
        Rows = rows;
    }

    /// <summary>Gets the horizontal dot count.</summary>
    public int Columns { get; }
    /// <summary>Gets the vertical dot count.</summary>
    public int Rows { get; }
}

/// <summary>Provides immutable colors for a readout.</summary>
/// <param name="On">Active dot color.</param>
/// <param name="Off">Inactive dot color.</param>
public sealed record DotMatrixPalette(SKColor On, SKColor Off);

/// <summary>Supplies a bitmap for one complete text element on the UI thread.</summary>
public interface IDotMatrixGlyphProvider
{
    /// <summary>Looks up one grapheme, without normalization or bidi reordering.</summary>
    /// <param name="element">One valid grapheme of at most 64 UTF-16 units.</param>
    /// <param name="resolution">Requested grid dimensions.</param>
    /// <returns>One row-major string of ASCII zeroes and ones, or null to delegate to the built-in font.</returns>
    /// <remarks>Return deterministic results. Invalid output and ordinary exceptions use the built-in
    /// fallback. The display borrows the provider and never disposes it. Avoid reentrant changes.
    /// Replacing the provider, changing display settings, text or parent, or disposing the display
    /// during lookup discards the in-flight result. A surviving display requests a fresh frame.</remarks>
    string? GetGlyph(string element, DotMatrixResolution resolution);
}

/// <summary>Supplies the display's compact five by seven font, sampled to the requested grid.</summary>
public sealed class DotMatrixFont : IDotMatrixGlyphProvider
{
    /// <summary>Creates the built-in numeric and Latin font.</summary>
    public DotMatrixFont() { }

    /// <inheritdoc/>
    public string GetGlyph(string element, DotMatrixResolution resolution)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(resolution);
        // Each character encodes one row as five bits, with the high bit at the left.
        string rows = (element.Length == 1 ? char.ToUpperInvariant(element[0]) : '?') switch {
            ' ' => "0000000", '0' => "EHJLPHE", '1' => "4C4444E",
            '2' => "EH1248V", '3' => "U11E11U", '4' => "26AIV22",
            '5' => "VGGU11U", '6' => "68GUHHE", '7' => "V122488",
            '8' => "EHHEHHE", '9' => "EHHF12C",
            '+' => "004V400", '-' or '−' => "000V000", '=' => "00V0V00",
            '.' => "0000066", ',' or '،' or '٫' => "0000664", ':' => "0660660",
            '/' => "112448G", '%' => "OP248J3", '°' => "4A40000",
            '!' => "4444404", '_' => "000000V", '#' => "AAVAVAA",
            'A' => "EHHVHHH", 'B' => "UHHUHHU", 'C' => "FGGGGGF",
            'D' => "UHHHHHU", 'E' => "VGGUGGV", 'F' => "VGGUGGG",
            'G' => "FGGNHHF", 'H' => "HHHVHHH", 'I' => "E44444E",
            'J' => "71111HE", 'K' => "HIKOKIH", 'L' => "GGGGGGV",
            'M' => "HRLLHHH", 'N' => "HPJLJHH", 'O' => "EHHHHHE",
            'P' => "UHHUGGG", 'Q' => "EHHHLIE", 'R' => "UHHUKIH",
            'S' => "FGGE11U", 'T' => "V444444", 'U' => "HHHHHHE",
            'V' => "HHHHHA4", 'W' => "HHHLLLA", 'X' => "HHA4AHH",
            'Y' => "HHA4444", 'Z' => "V1248GV",
            _ => "EH12404"
        };
        return string.Create(resolution.Columns * resolution.Rows, (rows, resolution), static (bits, state) => {
            var (rows, grid) = state;
            for (int i = 0; i < bits.Length; i++) {
                int y = (2 * (i / grid.Columns) + 1) * 7 / (2 * grid.Rows);
                int x = (2 * (i % grid.Columns) + 1) * 5 / (2 * grid.Columns);
                char row = rows[y];
                int mask = row <= '9' ? row - '0' : row - 'A' + 10;
                bits[i] = (mask & (16 >> x)) != 0 ? '1' : '0';
            }
        });
    }
}
