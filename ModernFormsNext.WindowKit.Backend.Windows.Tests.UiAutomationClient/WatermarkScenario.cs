using System.Runtime.InteropServices;
using System.Windows.Automation;

internal static class WatermarkScenario
{
    internal static int Run(string handle)
    {
        var hwnd = new nint(long.Parse(handle));
        var root = AutomationElement.FromHandle(hwnd);
        AutomationElement Find(string id) => root.FindFirst(TreeScope.Descendants,
            new PropertyCondition(AutomationElement.AutomationIdProperty, id)) ?? throw new InvalidOperationException(id);
        var button = Find("action");
        var identity = button.GetRuntimeId();
        var bounds = button.Current.BoundingRectangle;
        var point = new System.Drawing.Point((int)(bounds.Left + bounds.Width / 2), (int)(bounds.Top + bounds.Height / 2));
        if (bounds.IsEmpty || !ScreenToClient(hwnd, ref point)) return 2;
        nint packed = (point.Y << 16) | (point.X & 0xffff);
        int count = 0;
        foreach (bool attached in new[] { false, true }) {
            if (attached) {
                ((InvokePattern)Find("attach").GetCurrentPattern(InvokePattern.Pattern)).Invoke();
                WaitFor("Attached");
            }
            var children = Find("preview").FindAll(TreeScope.Descendants, Condition.TrueCondition);
            if (children.Count != 1 || !children[0].GetRuntimeId().SequenceEqual(identity) ||
                Find("action").Current.BoundingRectangle != bounds) return 3;
            SendMessage(hwnd, 0x0200, 0, packed);
            SendMessage(hwnd, 0x0201, 1, packed);
            SendMessage(hwnd, 0x0202, 0, packed);
            WaitFor($"Count {++count}");
            if (!button.Current.HasKeyboardFocus) return 4;
            SendMessage(hwnd, 0x0100, 0x20, 1);
            SendMessage(hwnd, 0x0101, 0x20, unchecked((nint)0xC0000001));
            WaitFor($"Count {++count}");
        }
        Console.WriteLine("Same UIA button and bounds, four native activations");
        return 0;

        void WaitFor(string name)
        {
            if (!SpinWait.SpinUntil(() => root.Current.Name == name, TimeSpan.FromSeconds(5)))
                throw new InvalidOperationException($"Expected {name}, observed {root.Current.Name}");
        }
    }

    [DllImport("user32.dll")] private static extern bool ScreenToClient(nint hwnd, ref System.Drawing.Point point);
    [DllImport("user32.dll")] private static extern nint SendMessage(nint hwnd, uint message, nint wParam, nint lParam);
}
