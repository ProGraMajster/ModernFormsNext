    using SkiaSharp;
using System.Collections.Concurrent;

namespace ModernFormsNext
{
    /// <summary>
    /// Provides a repository of color resources.
    /// </summary>
    public static class Theme
    {
        private static int suspend_count;
        private static bool suspended_raise_waiting;

        private static readonly object _lock = new();
        private static readonly ConcurrentDictionary<string, object> values = new();
        private static readonly SKTypeface frameworkDefaultTypeface = SKTypeface.CreateDefault();
        private static readonly SKTypeface frameworkDefaultBoldTypeface =
            SKTypeface.FromFamilyName(null, SKFontStyleWeight.Bold, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright)
                ?? frameworkDefaultTypeface;

        static Theme ()
        {
            SetBuiltInThemeCore(BuiltInTheme.Default);

            values[nameof (UIFont)] = CreateTypefaceOrDefault("Segoe UI Emoji", SKFontStyleWeight.Normal, SKFontStyleSlant.Upright);
            values[nameof (UIFontBold)] = CreateTypefaceOrDefault("Segoe UI Emoji", SKFontStyleWeight.Bold, SKFontStyleSlant.Upright);
            values[nameof (FontSize)] = 14;
            values[nameof (ItemFontSize)] = 12;
            values[nameof(LineHeight)] = 1d;
            values[nameof(LetterSpacing)] = 0d;
        }

        /// <summary>
        /// The primary color uses for accents.
        /// </summary>
        public static SKColor AccentColor {
            get => GetValue<SKColor> (nameof (AccentColor));
            set => SetValue (nameof (AccentColor), value);
        }

        /// <summary>
        /// The secondary color uses for accents.
        /// </summary>
        public static SKColor AccentColor2 {
            get => GetValue<SKColor> (nameof (AccentColor2));
            set => SetValue (nameof (AccentColor2), value);
        }

        /// <summary>
        /// The default background color of a Form and Control.
        /// </summary>
        public static SKColor BackgroundColor {
            get => GetValue<SKColor> (nameof (BackgroundColor));
            set => SetValue (nameof (BackgroundColor), value);
        }

        /// <summary>
        /// Pause raising ThemeChanged for better performance if changing many Theme elements.
        /// Resume with EndUpdate ().
        /// </summary>
        public static void BeginUpdate ()
        {
            lock (_lock)
            {
                suspend_count++;
            }
        }

        /// <summary>
        /// The low color used for Control borders.
        /// </summary>
        public static SKColor BorderLowColor {
            get => GetValue<SKColor> (nameof (BorderLowColor));
            set => SetValue (nameof (BorderLowColor), value);
        }

        /// <summary>
        /// The mid color used for Control borders.
        /// </summary>
        public static SKColor BorderMidColor {
            get => GetValue<SKColor> (nameof (BorderMidColor));
            set => SetValue (nameof (BorderMidColor), value);
        }

        /// <summary>
        /// The high color used for Control borders.
        /// </summary>
        public static SKColor BorderHighColor {
            get => GetValue<SKColor> (nameof (BorderHighColor));
            set => SetValue (nameof (BorderHighColor), value);
        }

        /// <summary>
        /// The low color used for Controls.
        /// </summary>
        public static SKColor ControlLowColor {
            get => GetValue<SKColor> (nameof (ControlLowColor));
            set => SetValue (nameof (ControlLowColor), value);
        }

        /// <summary>
        /// The mid color used for Controls.
        /// </summary>
        public static SKColor ControlMidColor {
            get => GetValue<SKColor> (nameof (ControlMidColor));
            set => SetValue (nameof (ControlMidColor), value);
        }

        /// <summary>
        /// The mid-high color used for Controls.
        /// </summary>
        public static SKColor ControlMidHighColor {
            get => GetValue<SKColor> (nameof (ControlMidHighColor));
            set => SetValue (nameof (ControlMidHighColor), value);
        }

        /// <summary>
        /// The high color used for Controls.
        /// </summary>
        public static SKColor ControlHighColor {
            get => GetValue<SKColor> (nameof (ControlHighColor));
            set => SetValue (nameof (ControlHighColor), value);
        }

        /// <summary>
        /// The very high color used for Controls.
        /// </summary>
        public static SKColor ControlVeryHighColor {
            get => GetValue<SKColor> (nameof (ControlVeryHighColor));
            set => SetValue (nameof (ControlVeryHighColor), value);
        }

        /// <summary>
        /// The low color used for highlighted elements, like hovered tabs or buttons.
        /// </summary>
        public static SKColor ControlHighlightLowColor {
            get => GetValue<SKColor> (nameof (ControlHighlightLowColor));
            set => SetValue (nameof (ControlHighlightLowColor), value);
        }

        /// <summary>
        /// The mid color used for highlighted elements, like hovered tabs or buttons.
        /// </summary>
        public static SKColor ControlHighlightMidColor {
            get => GetValue<SKColor> (nameof (ControlHighlightMidColor));
            set => SetValue (nameof (ControlHighlightMidColor), value);
        }

        /// <summary>
        /// The high color used for highlighted elements, like hovered tabs or buttons.
        /// </summary>
        public static SKColor ControlHighlightHighColor {
            get => GetValue<SKColor> (nameof (ControlHighlightHighColor));
            set => SetValue (nameof (ControlHighlightHighColor), value);
        }

        /// <summary>
        /// Resume raising the ThemeChanged event after pausing with BeginUpdate ().
        /// </summary>
        public static void EndUpdate ()
        {
            bool should_raise;

            lock (_lock)
            {
                if (suspend_count == 0)
                    throw new InvalidOperationException("EndUpdate called without matching BeginUpdate");

                suspend_count--;
                should_raise = suspend_count == 0 && suspended_raise_waiting;

                if (should_raise)
                    suspended_raise_waiting = false;
            }

            if (should_raise)
                InvokeThemeChanged();
        }

        /// <summary>
        /// The default font size used by control.
        /// </summary>
        public static int FontSize {
            get => GetValue<int> (nameof (FontSize));
            set => SetValue (nameof (FontSize), value);
        }

        /// <summary>Gets or sets the default positive finite line-height multiplier, at most 16.</summary>
        /// <remarks>
        /// One preserves the font's natural line height. ThemeManager applies the Body typography
        /// token here atomically. Changing this UI-thread setting publishes the existing theme
        /// notification and invalidates shared text layouts; it does not change the font size.
        /// </remarks>
        public static double LineHeight
        {
            get => GetValue<double>(nameof(LineHeight));
            set
            {
                if (!double.IsFinite(value) || (float)value <= 0 || value > ThemeTypography.MaximumLineHeight)
                    throw new ArgumentOutOfRangeException(nameof(value));
                SetValue(nameof(LineHeight), value);
            }
        }

        /// <summary>Gets or sets default additional character spacing in logical pixels.</summary>
        /// <remarks>Must be finite and between -1024 and 1024. Zero preserves natural advances; negative spacing is supported.</remarks>
        public static double LetterSpacing
        {
            get => GetValue<double>(nameof(LetterSpacing));
            set
            {
                if (!double.IsFinite(value) || Math.Abs(value) > ThemeTypography.MaximumLetterSpacing) throw new ArgumentOutOfRangeException(nameof(value));
                SetValue(nameof(LetterSpacing), value);
            }
        }

        /// <summary>
        /// The foreground color used for text.
        /// </summary>
        public static SKColor ForegroundColor {
            get => GetValue<SKColor> (nameof (ForegroundColor));
            set => SetValue (nameof (ForegroundColor), value);
        }

        /// <summary>
        /// A text color that is visible on an AccentColor background.
        /// </summary>
        public static SKColor ForegroundColorOnAccent {
            get => GetValue<SKColor> (nameof (ForegroundColorOnAccent));
            set => SetValue (nameof (ForegroundColorOnAccent), value);
        }

        /// <summary>
        /// The color used for disabled text.
        /// </summary>
        public static SKColor ForegroundDisabledColor {
            get => GetValue<SKColor> (nameof (ForegroundDisabledColor));
            set => SetValue (nameof (ForegroundDisabledColor), value);
        }

        private static T GetValue<T> (string name)
        {
            lock (_lock)
                return (T)values[name];
        }

        private static T GetValueOrDefault<T> (string name, T fallback)
        {
            lock (_lock)
                return values.TryGetValue(name, out var value) && value is T typedValue ? typedValue : fallback;
        }

        /// <summary>
        /// A smaller font size generally used for lists of items.
        /// </summary>
        public static int ItemFontSize {
            get => GetValue<int> (nameof (ItemFontSize));
            set => SetValue (nameof (ItemFontSize), value);
        }

        /// <summary>
        /// The color used as the background for selected text.
        /// </summary>
        public static SKColor TextSelectionBackgroundColor
        {
            get => GetValue<SKColor>(nameof(TextSelectionBackgroundColor));
            set => SetValue(nameof(TextSelectionBackgroundColor), value);
        }

        /// <summary>
        /// The color used to highlight a potentially destructive action.
        /// </summary>
        public static SKColor WarningHighlightColor {
            get => GetValue<SKColor> (nameof (WarningHighlightColor));
            set => SetValue (nameof (WarningHighlightColor), value);
        }

        /// <summary>
        /// Changes or resets the application theme to a set of built-in defaults.
        /// </summary>
        /// <param name="theme">The legacy built-in theme selection.</param>
        /// <remarks>
        /// The change is applied immediately through <see cref="ThemeManager"/>. The
        /// <see cref="BuiltInTheme.Default"/> value resolves the current platform preference and
        /// falls back to Light when the platform does not provide one.
        /// </remarks>
        public static void SetBuiltInTheme (BuiltInTheme theme)
        {
            ThemeVariant variant = theme switch
            {
                BuiltInTheme.Dark => ThemeVariant.Dark,
                BuiltInTheme.Light => ThemeVariant.Light,
                BuiltInTheme.Default => ThemeManager.Current.ResolveSystemVariant(ThemeVariant.Light),
                _ => throw new ArgumentOutOfRangeException(nameof(theme), theme, "The built-in theme is not defined.")
            };
            ThemeApplyResult result = ThemeManager.Current.Apply(
                BuiltInThemes.Get(variant),
                new ThemeApplyOptions
                {
                    Transition = new ThemeTransitionOptions { Enabled = false }
                });
            if (!result.Success)
                throw new InvalidOperationException("The built-in theme could not be applied.", result.Exception);
        }

        private static void SetBuiltInThemeCore(BuiltInTheme theme)
        {
            // We always reset the colors, even if we were already using the current theme.
            // This resets any modification the user made, which feels like the expected behavior.

            BeginUpdate ();

            // Static initialization runs before a platform provider necessarily exists, so the
            // internal bootstrap uses the stable light baseline. Public SetBuiltInTheme(Default)
            // resolves the current platform preference through ThemeManager.
            switch (theme) {
                case BuiltInTheme.Dark:
                    values[nameof (BackgroundColor)] = SKColor.Parse ("#FF282828");
                    values[nameof (BorderLowColor)] = SKColor.Parse ("#FF505050");
                    values[nameof (BorderMidColor)] = SKColor.Parse ("#FF808080");
                    values[nameof (BorderHighColor)] = SKColor.Parse ("#FFA0A0A0");
                    values[nameof (ControlLowColor)] = SKColor.Parse ("#FF282828");
                    values[nameof (ControlMidColor)] = SKColor.Parse ("#FF505050");
                    values[nameof (ControlMidHighColor)] = SKColor.Parse ("#FF686868");
                    values[nameof (ControlHighColor)] = SKColor.Parse ("#FF808080");
                    values[nameof (ControlVeryHighColor)] = SKColor.Parse ("#FFEFEBEF");
                    values[nameof (ControlHighlightLowColor)] = SKColor.Parse ("#FFA8A8A8");
                    values[nameof (ControlHighlightMidColor)] = SKColor.Parse ("#FF828282");
                    values[nameof (ControlHighlightHighColor)] = SKColor.Parse ("#FF505050");
                    values[nameof (ForegroundColor)] = SKColor.Parse ("#FFDEDEDE");
                    values[nameof (ForegroundDisabledColor)] = new SKColor (150, 150, 150);
                    values[nameof (ForegroundColorOnAccent)] = SKColors.White;
                    values[nameof (AccentColor)] = SKColor.Parse ("#FF096085");
                    values[nameof (AccentColor2)] = new SKColor (0, 120, 212);
                    values[nameof(TextSelectionBackgroundColor)] = new SKColor(153, 201, 239);
                    values[nameof (WarningHighlightColor)] = new SKColor (232, 17, 35);
                    break;
                default:
                    values[nameof (BackgroundColor)] = new SKColor (240, 240, 240);
                    values[nameof (BorderLowColor)] = SKColor.Parse ("#FFABABAB");
                    values[nameof (BorderMidColor)] = SKColor.Parse ("#FF808080");
                    values[nameof (BorderHighColor)] = SKColor.Parse ("#FF333333");
                    values[nameof (ControlLowColor)] = SKColor.Parse ("#FFFBFBFB");
                    values[nameof (ControlMidColor)] = SKColor.Parse ("#FFF3F3F3");
                    values[nameof (ControlMidHighColor)] = SKColor.Parse ("#FFE1E1E1");
                    values[nameof (ControlHighColor)] = SKColor.Parse ("#FFC2C3C9");
                    values[nameof (ControlVeryHighColor)] = SKColor.Parse ("#FF686868");
                    values[nameof (ControlHighlightLowColor)] = SKColor.Parse ("#FFC6C6C6");
                    values[nameof (ControlHighlightMidColor)] = SKColor.Parse ("#FFB0B0B0");
                    values[nameof (ControlHighlightHighColor)] = SKColor.Parse ("#FF808080");
                    values[nameof (ForegroundColor)] = SKColor.Parse ("#FF000000");
                    values[nameof (ForegroundDisabledColor)] = new SKColor (170, 170, 170);
                    values[nameof (ForegroundColorOnAccent)] = SKColors.White;
                    values[nameof (AccentColor)] = new SKColor (42, 138, 208);
                    values[nameof (AccentColor2)] = new SKColor (0, 120, 212);
                    values[nameof(TextSelectionBackgroundColor)] = new SKColor(153, 201, 239);
                    values[nameof (WarningHighlightColor)] = new SKColor (232, 17, 35);
                    break;
            }

            RaiseThemeChanged ();
            EndUpdate ();
        }

        private static void InvokeThemeChanged()
        {
            ThemeChanged?.Invoke(null, EventArgs.Empty);
            Application.DoThemeChanged();
        }

        private static void RaiseThemeChanged ()
        {
            bool should_raise;

            lock (_lock)
            {
                if (suspend_count > 0)
                {
                    suspended_raise_waiting = true;
                    should_raise = false;
                }
                else
                {
                    suspended_raise_waiting = false;
                    should_raise = true;
                }
            }

            if (should_raise)
                InvokeThemeChanged();
        }

        private static void SetValue (string key, object value)
        {
            lock (_lock)
                values[key] = value;

            RaiseThemeChanged ();
        }

        internal static Dictionary<string, object> GetValueSnapshot()
        {
            lock (_lock)
                return new Dictionary<string, object>(values, StringComparer.Ordinal);
        }

        internal static void ReplaceValuesWithoutNotification(IReadOnlyDictionary<string, object> replacement)
        {
            lock (_lock)
            {
                values.Clear();
                foreach ((string key, object value) in replacement)
                    values[key] = value;
            }
        }

        internal static void NotifyChanged() => InvokeThemeChanged();

        /// <summary>
        /// Raised synchronously when theme values change, before the application notifies controls.
        /// </summary>
        /// <remarks>
        /// Change the theme on the UI thread. Static property writes between <see cref="BeginUpdate"/>
        /// and the outermost <see cref="EndUpdate"/> produce a single notification. The sender is
        /// <see langword="null"/> and the argument is <see cref="EventArgs.Empty"/>.
        /// Handlers and live <see cref="ControlStyle"/> defaults run in subscription order.
        /// Changes to subscriptions during dispatch affect subsequent notifications. Exceptions
        /// interrupt dispatch. Direct event subscriptions are strong and must be removed by
        /// their owners. Style defaults are subscribed automatically for the style's lifetime.
        /// </remarks>
        public static event EventHandler? ThemeChanged;

        /// <summary>
        /// The default font used by controls.
        /// </summary>
        /// <remarks>
        /// This property always returns a typeface. Before theme font initialization, or when a
        /// configured family is unavailable on the current platform, it returns the framework's
        /// process-lifetime default SkiaSharp typeface.
        /// </remarks>
        public static SKTypeface UIFont {
            get => GetValueOrDefault(nameof(UIFont), frameworkDefaultTypeface);
            set => SetValue(nameof(UIFont), value ?? frameworkDefaultTypeface);
        }

        /// <summary>
        /// The default bold font used by controls.
        /// </summary>
        /// <remarks>
        /// This property always returns a typeface and uses a platform-default bold face when the
        /// preferred framework family is unavailable.
        /// </remarks>
        public static SKTypeface UIFontBold {
            get => GetValueOrDefault(nameof(UIFontBold), frameworkDefaultBoldTypeface);
            set => SetValue(nameof(UIFontBold), value ?? frameworkDefaultBoldTypeface);
        }

        // Font family availability differs by platform. The requested framework family is tried
        // first, then the platform's default family with the requested weight/slant, and finally
        // the process-lifetime default typeface guaranteed by SkiaSharp to be non-null.
        internal static SKTypeface CreateTypefaceOrDefault(
            string? familyName,
            SKFontStyleWeight weight,
            SKFontStyleSlant slant)
            => TypefaceCache.GetOrCreate(
                familyName,
                weight,
                slant,
                frameworkDefaultTypeface,
                frameworkDefaultBoldTypeface);
    }
}
