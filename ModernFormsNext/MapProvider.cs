using SkiaSharp;

namespace ModernFormsNext;

/// <summary>Immutable geographic degrees in latitude, longitude order. Diagnostic text omits both.</summary>
public readonly record struct MapPoint
{
    /// <summary>Largest absolute latitude in the square Web Mercator world.</summary>
    public const double LatitudeLimit = 85.0511287798066;

    /// <summary>Creates a position, normalizing the date line to -180°.</summary>
    /// <param name="latitude">North-positive degrees within ±85.0511287798066.</param>
    /// <param name="longitude">East-positive degrees within ±180.</param>
    /// <exception cref="ArgumentOutOfRangeException">Either value is nonfinite or outside its range.</exception>
    public MapPoint(double latitude, double longitude)
    {
        if (!double.IsFinite(latitude) || Math.Abs(latitude) > LatitudeLimit)
            throw new ArgumentOutOfRangeException(nameof(latitude));
        if (!double.IsFinite(longitude) || Math.Abs(longitude) > 180)
            throw new ArgumentOutOfRangeException(nameof(longitude));
        Latitude = latitude;
        Longitude = longitude == 180 ? -180 : longitude;
    }

    /// <summary>Gets north-positive degrees.</summary>
    public double Latitude { get; }
    /// <summary>Gets east-positive degrees in [-180,180).</summary>
    public double Longitude { get; }
    /// <inheritdoc/>
    public override string ToString() => nameof(MapPoint);

    internal double X => Longitude / 360 + .5;
    internal double Y => Math.Clamp(.5 - Math.Asinh(Math.Tan(Latitude * Math.PI / 180)) / (2 * Math.PI), 0, 1);

    internal static MapPoint FromWorld(double x, double y) => new(
        Math.Atan(Math.Sinh(Math.PI * (1 - 2 * Math.Clamp(y, 0, 1)))) * 180 / Math.PI,
        (x - Math.Floor(x)) * 360 - 180);
}

/// <summary>One immutable pin. Install a replacement to change its metadata.</summary>
public sealed class MapMarker
{
    /// <summary>Creates an application-owned pin.</summary>
    /// <param name="id">Nonblank, ordinal, unique public automation ID.</param>
    /// <param name="position">Pin center.</param>
    /// <param name="label">Nonblank visual and accessible name.</param>
    /// <param name="description">Optional accessible detail.</param>
    /// <param name="callout">Optional selected text, falling back to the label.</param>
    /// <param name="icon">Optional borrowed bitmap. Keep alive while installed.</param>
    /// <exception cref="ArgumentException">ID or label is missing.</exception>
    public MapMarker(string id, MapPoint position, string label, string? description = null,
        string? callout = null, SKBitmap? icon = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        Id = id;
        Position = position;
        Label = label;
        Description = description;
        Callout = callout;
        Icon = icon;
    }

    /// <summary>Gets the stable application key.</summary>
    public string Id { get; }
    /// <summary>Gets the geographic position.</summary>
    public MapPoint Position { get; }
    /// <summary>Gets the accessible name.</summary>
    public string Label { get; }
    /// <summary>Gets optional accessible detail.</summary>
    public string? Description { get; }
    /// <summary>Gets optional selected text.</summary>
    public string? Callout { get; }
    /// <summary>Gets the borrowed icon or null for a themed dot.</summary>
    public SKBitmap? Icon { get; }
}

/// <summary>Palette requested from a tile source.</summary>
public enum MapStyle
{
    /// <summary>Standard palette.</summary>
    Light,
    /// <summary>Low luminance palette.</summary>
    Dark
}

/// <summary>Provider features. The managed camera always remains north-up with one raster layer.</summary>
[Flags]
public enum MapCapabilities
{
    /// <summary>No optional features.</summary>
    None = 0,
    /// <summary>Can supply tiles without connectivity.</summary>
    Offline = 1,
    /// <summary>Source supports rotation in compatible viewers.</summary>
    Rotation = 2,
    /// <summary>Source supports multiple layers in compatible viewers.</summary>
    Layers = 4
}

/// <summary>Slippy map address. Diagnostic text omits tile indices.</summary>
/// <param name="Zoom">Integer level from 0 through 22.</param>
/// <param name="X">Column from the west, starting at zero.</param>
/// <param name="Y">Row from the north, starting at zero.</param>
/// <param name="Style">Requested palette.</param>
public readonly record struct MapTile(int Zoom, int X, int Y, MapStyle Style)
{
    /// <inheritdoc/>
    public override string ToString() => nameof(MapTile);
}

/// <summary>Application-owned source of Web Mercator raster tiles. The view never disposes this service.</summary>
/// <remarks>Keep metadata stable. The application controls network, credentials, storage and attribution rights.
/// Workers can overlap even after cancellation. Never log sensitive request data.</remarks>
public interface IMapProvider
{
    /// <summary>Gets the nonblank credit displayed over the map. Keep concise.</summary>
    string Attribution { get; }
    /// <summary>Gets source features.</summary>
    MapCapabilities Capabilities { get; }
    /// <summary>Gets whether previously displayed tiles may be retained across camera changes.</summary>
    bool AllowMemoryCache { get; }
    /// <summary>Loads one tile on a worker thread.</summary>
    /// <param name="tile">Normalized address within the level.</param>
    /// <param name="cancellationToken">Signals retirement. Honor promptly.</param>
    /// <returns>Null for unavailable data or a fresh, exclusively transferred 256×256 BGRA8888 premultiplied
    /// bitmap with 1024-byte rows. The view disposes every returned bitmap, including invalid and late results.
    /// The provider owns allocations until successful return, including when throwing or cancelling.</returns>
    ValueTask<SKBitmap?> LoadTileAsync(MapTile tile, CancellationToken cancellationToken);
}

/// <summary>Deterministic schematic terrain for offline demonstrations. Contains no geographic data.</summary>
public sealed class SchematicMapProvider : IMapProvider
{
    /// <summary>Creates a stateless, keyless source.</summary>
    public SchematicMapProvider() { }
    /// <inheritdoc/>
    public string Attribution => "Synthetic map";
    /// <inheritdoc/>
    public MapCapabilities Capabilities => MapCapabilities.Offline;
    /// <inheritdoc/>
    public bool AllowMemoryCache => true;

    /// <inheritdoc/>
    public ValueTask<SKBitmap?> LoadTileAsync(MapTile tile, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var image = new SKBitmap(256, 256, SKColorType.Bgra8888, SKAlphaType.Premul);
        try
        {
            using var canvas = new SKCanvas(image);
            using var paint = new SKPaint { IsAntialias = true };
            bool dark = tile.Style == MapStyle.Dark;
            canvas.Clear(dark ? new SKColor(34, 52, 63) : new SKColor(183, 220, 235));
            paint.Color = dark ? new SKColor(53, 85, 75) : new SKColor(195, 222, 177);
            int shift = (tile.X * 13 + tile.Y * 29 + tile.Zoom * 7) % 64;
            canvas.DrawRoundRect(12, 8 + shift, 232, 172, 54, 54, paint);
            paint.Color = dark ? new SKColor(125, 137, 140) : SKColors.White;
            paint.StrokeWidth = 5;
            canvas.DrawLine(0, 128, 256, 128, paint);
            canvas.DrawLine(128, 0, 128, 256, paint);
            return ValueTask.FromResult<SKBitmap?>(image);
        }
        catch
        {
            image.Dispose();
            throw;
        }
    }
}
