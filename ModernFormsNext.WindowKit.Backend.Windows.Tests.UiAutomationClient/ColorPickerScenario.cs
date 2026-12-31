using System.Runtime.InteropServices;
using System.Windows.Automation;

internal static class ColorPickerScenario
{
    internal static int Run(string handle)
    {
        var owner = new nint(long.Parse(handle));
        var root = AutomationElement.FromHandle(owner);
        static AutomationElement Find(AutomationElement parent, AutomationProperty property, string name) =>
            parent.FindFirst(TreeScope.Descendants, new PropertyCondition(property, name))
                ?? throw new InvalidOperationException("Missing " + name);
        static void Invoke(AutomationElement button) =>
            ((InvokePattern)button.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        static void Wait(Func<bool> condition, string message)
        {
            if (!SpinWait.SpinUntil(condition, TimeSpan.FromSeconds(5))) throw new InvalidOperationException(message);
        }
        static void Press(nint window, int key)
        {
            // Target only the owned test HWND, independent of desktop foreground focus.
            if (!PostMessage(window, 0x100, key, 1) || !PostMessage(window, 0x101, key, unchecked((int)0xC0000001)))
                throw new InvalidOperationException("Could not send key.");
        }
        static void Edit(AutomationElement parent, nint window, string text)
        {
            var red = Find(parent, AutomationElement.AutomationIdProperty, "ColorRed");
            if (red.Current.Name != "Red" || red.Current.BoundingRectangle.IsEmpty)
                throw new InvalidOperationException("Missing red channel geometry or accessible name.");
            red.SetFocus();
            ((ValuePattern)red.GetCurrentPattern(ValuePattern.Pattern)).SetValue(text);
            Press(window, 13);
        }
        var status = Find(root, AutomationElement.AutomationIdProperty, "result");
        Edit(root, owner, "37");
        Wait(() => status.Current.Name == "Red 37", "Enter did not commit the inline channel.");
        foreach (string action in new[] { "Cancel", "OK" })
        {
            Invoke(Find(root, AutomationElement.AutomationIdProperty, "open"));
            nint dialog = 0;
            Wait(() =>
            {
                dialog = GetWindow(owner, 6); // GW_ENABLEDPOPUP
                return dialog != 0 && dialog != owner && GetWindow(dialog, 4) == owner && !IsWindowEnabled(owner);
            }, "Missing owned modal window.");
            var child = AutomationElement.FromHandle(dialog);
            Edit(child, dialog, "81");
            var button = Find(child, AutomationElement.NameProperty, action);
            Invoke(button);
            string expected = action == "OK" ? "OK 81" : "Cancel 37";
            Wait(() => IsWindowEnabled(owner) && !IsWindowVisible(dialog) && status.Current.Name == expected,
                "Modal result or owner restoration failed.");
        }
        var trigger = Find(root, AutomationElement.NameProperty, "Choose color");
        trigger.SetFocus();
        foreach (int key in new[] { 27, 13 })
        {
            Press(owner, 13);
            Wait(() => status.Current.Name == "Compact ready", "Keyboard did not focus the popup editor.");
            // Start each text sequence with VK_PACKET so a handled Enter cannot
            // suppress the next character on the non-activating popup's owner.
            foreach (char c in "#80234567")
            {
                if (!PostMessage(owner, 0x100, 0xE7, 1) || !PostMessage(owner, 0x102, c, 1) ||
                    !PostMessage(owner, 0x101, 0xE7, unchecked((int)0xC0000001)))
                    throw new InvalidOperationException("Could not send hex character.");
            }
            Wait(() => status.Current.Name == "Typing #80234567", "Hex input did not reach the owned popup.");
            Press(owner, key);
            string expected = key == 27 ? "Closed #00071729 0" : "Closed #80234567 1";
            Wait(() => status.Current.Name == expected, "Popup focus, exact value or event count failed.");
        }
        Console.WriteLine("""{"Keyboard":true,"OwnedModal":true,"CompactKeyboard":true}""");
        return 0;
    }

    [DllImport("user32.dll")] private static extern bool PostMessage(nint hwnd, uint message, nint key, nint data);
    [DllImport("user32.dll")] private static extern nint GetWindow(nint hwnd, uint command);
    [DllImport("user32.dll")] private static extern bool IsWindowEnabled(nint hwnd);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint hwnd);
}
