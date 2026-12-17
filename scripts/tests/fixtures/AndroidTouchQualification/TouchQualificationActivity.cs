using Android.App;
using Android.Content.PM;
using Android.OS;
using Android.Views;
using ModernFormsNext;
using ModernFormsNext.WindowKit.Backend.Android;
using ModernFormsNext.WindowKit.Backend.Android.Windowing;
using SkiaSharp;
using System.Drawing;

[Activity(Name = "com.modernformsnext.touchqualification.TouchActivity",
    MainLauncher = true, Exported = true, Theme = "@android:style/Theme.Material.Light.NoActionBar",
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize |
        ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public sealed class TouchQualificationActivity : AndroidWindowActivity
{
    private const string LogTag = "MfnPhysicalTouch";
    private static bool initialized;
    private static Panel? viewport;
    private int? fingerDevice;
    private float? lastMoveY;
    private int initialOffset;

    protected override void OnCreate(Bundle? bundle)
    {
        if (!initialized) {
            AndroidWindowKit.Initialize(new AndroidWindowKitOptions(this));
            initialized = true;
        }

        base.OnCreate(bundle);
    }

    protected override void OnStartApplication()
    {
        viewport = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        for (int row = 0; row < 100; row++) {
            viewport.Controls.Add(new Label {
                Text = row == 0 ? "Drag upwards and lift while moving" : $"Touch scroll row {row}",
                Location = new Point(12, row * 50),
                Size = new Size(290, 44),
                BackColor = row % 2 == 0 ? SKColors.Beige : SKColors.White
            });
        }

        var form = new Form();
        form.Controls.Add(viewport);
        ModernFormsNext.Application.Run(form);
    }

    public override bool DispatchTouchEvent(MotionEvent? motion)
    {
        if (viewport is not { } target || motion is null)
            return base.DispatchTouchEvent(motion);

        var scroll = target.VerticalScrollProperties;
        int before = scroll.Value;
        bool singleFinger = motion.PointerCount == 1 && motion.IsFromSource(InputSourceType.Touchscreen) &&
            motion.GetToolType(0) == MotionEventToolType.Finger && motion.Device is { IsVirtual: false };
        var action = motion.ActionMasked;
        if (action == MotionEventActions.Down) {
            fingerDevice = singleFinger ? motion.DeviceId : null;
            lastMoveY = null;
            initialOffset = before;
        }
        else if (!singleFinger || fingerDevice != motion.DeviceId) {
            fingerDevice = null;
        }

        if (fingerDevice is not null && action == MotionEventActions.Move)
            lastMoveY = motion.GetY();

        bool handled = base.DispatchTouchEvent(motion);
        if (fingerDevice is not null && action is MotionEventActions.Up or MotionEventActions.Cancel) {
            // A physical release is only a final-delta witness when its position
            // differs from the last move and the viewport has room in that direction.
            float? terminalPixels = lastMoveY - motion.GetY();
            bool exercised = lastMoveY.HasValue && before != initialOffset && (terminalPixels switch {
                > 1 => before < scroll.Maximum,
                < -1 => before > scroll.Minimum,
                _ => false
            });
            string outcome = action == MotionEventActions.Cancel
                ? (before == scroll.Value ? "passed" : "failed")
                : !exercised ? "not-exercised"
                : Math.Sign(terminalPixels!.Value) == Math.Sign(scroll.Value - before) ? "passed" : "failed";
            Android.Util.Log.Info(LogTag, FormattableString.Invariant(
                $"action={action} device={fingerDevice} terminalPixels={terminalPixels} initial={initialOffset} before={before} after={scroll.Value} exercised={exercised} outcome={outcome}"));
            fingerDevice = null;
            lastMoveY = null;
        }
        return handled;
    }
}
