using ModernFormsNext.WindowKit;
using ModernFormsNext.WindowKit.Platform;

namespace ModernFormsNext;

public partial class StatusBar
{
    private IPlatformAccessibilitySettings? preferences;
    internal PlatformColorValues? Contrast { get; private set; }
    private double? detectedScale;
    internal int ItemFontSize {
        get {
            // The legacy style has an explicit 13px font. Scale that default once, leaving
            // an explicitly assigned control font under application control.
            int size = CurrentStyle.GetFontSize();
            double applied = ThemeManager.Current.ActiveSnapshot?.TextScale ?? 1;
            double scale = applied != 1 ? applied : detectedScale ?? 1;
            return Style.FontSize.HasValue || size != 13 ? LogicalToDeviceUnits(size)
                : Math.Max(1, (int)Math.Round(size * Scaling * Math.Clamp(scale, 0.25, 8)));
        }
    }

    private void ObservePreferences()
    {
        var next = HasItems && !Retired && FindWindow() != null
            ? AvaloniaGlobals.GetService<IPlatformSettings>() as IPlatformAccessibilitySettings : null;
        if (next == preferences) return;
        var previous = preferences;
        preferences = next;
        detectedScale = null;
        Contrast = null;
        StatusBarFailures failures = default;
        if (previous != null) failures.Run(() => previous.AccessibilityPreferencesChanged -= PreferencesChanged);
        if (next != null && preferences == next && !Retired) {
            failures.Run(() => next.AccessibilityPreferencesChanged += PreferencesChanged);
            if (preferences == next && !Retired)
                failures.Run(() => PreferencesChanged(next, next.GetAccessibilityPreferences()));
        }
        failures.ThrowIfAny();
    }

    private void PreferencesChanged(object? sender, PlatformAccessibilityPreferences value)
    {
        if (sender != preferences || Retired) return;
        detectedScale = value.TextScale;
        Contrast = value.ColorValues is { ContrastPreference: ColorContrastPreference.High } colors ? colors : null;
        Invalidate();
    }

    /// <inheritdoc/>
    protected override void OnDpiChanged(EventArgs e)
    {
        CancelPress();
        CloseOverflow();
        ClearHover();
        base.OnDpiChanged(e);
    }

    /// <inheritdoc/>
    protected override void OnRightToLeftChanged(EventArgs e)
    {
        CancelPress();
        CloseOverflow();
        ClearHover();
        base.OnRightToLeftChanged(e);
    }
}
