using System.Runtime.InteropServices;
using ModernFormsNext.WindowKit.Input;
using ModernFormsNext.WindowKit.Input.Platform;
using Xunit;

namespace ModernFormsNext.WindowKit.Backend.Windows.Tests;

[Collection(WindowsUiCollection.Name)]
public sealed class WindowsTextInputIntegrationTests
{
    [Fact]
    public void NonactivatingEditablePopupReceivesTheOwnerHwndUnicodeInput()
    {
        using var form = new Form();
        var ownerEditor = form.Controls.Add(new TextBox());
        form.Show();
        using var popup = new PopupWindow(form) { Size = new System.Drawing.Size(240, 100) };
        var popupEditor = popup.Controls.Add(new TextBox());
        try
        {
            ownerEditor.Select();
            var oldOwner = form.TextInputClient!;
            popup.Show(form.PointToScreen(new System.Drawing.Point(20, 40)));
            popupEditor.Select();
            Assert.NotNull(popup.TextInputClient);
            Assert.Null(oldOwner.GetState());
            nint ownerHwnd = form.PlatformHandle.Handle;
            SendMessage(ownerHwnd, 0x0100, (nint)0xE7, 1);
            SendMessage(ownerHwnd, 0x0102, (nint)'ą', 1);
            Assert.Equal("ą", popupEditor.Text);
            Assert.Empty(ownerEditor.Text);
            var oldPopup = popup.TextInputClient!;
            popup.Hide();
            Assert.Null(oldPopup.GetState());
            SendMessage(ownerHwnd, 0x0100, (nint)0xE7, 1);
            SendMessage(ownerHwnd, 0x0102, (nint)'b', 1);
            Assert.Equal("b", ownerEditor.Text);
            Assert.Equal("ą", popupEditor.Text);
            var restoredOwner = form.TextInputClient!;
            popup.Show(form.PointToScreen(new System.Drawing.Point(30, 50)));
            // Hide retires canonical selection. Reusing the same ShowNoActivate HWND
            // requires a new explicit request, with no fabricated native Activated event.
            Assert.False(popupEditor.Selected);
            Assert.Null(popup.TextInputClient);
            popupEditor.Select();
            Assert.NotNull(popup.TextInputClient);
            Assert.NotSame(oldPopup, popup.TextInputClient);
            Assert.Null(restoredOwner.GetState());
            Assert.False(popup.TextInputClient!.GetState()!.HasComposition);
            SendMessage(ownerHwnd, 0x0100, (nint)0xE7, 1);
            SendMessage(ownerHwnd, 0x0102, (nint)'ć', 1);
            Assert.Equal("ąć", popupEditor.Text);
            Assert.Equal("b", ownerEditor.Text);
            SendMessage(ownerHwnd, 0x0100, (nint)0x08, 1);
            SendMessage(ownerHwnd, 0x0102, (nint)'\b', 1);
            SendMessage(ownerHwnd, 0x0101, (nint)0x08, 1);
            Assert.Equal("ą", popupEditor.Text);
            Assert.Equal("b", ownerEditor.Text);
        }
        finally { popup.Close(); form.Close(); }
    }

    [Fact]
    public void RealOwnedWindowRestoresItsImeContextAndPreservesPasswordCharacterInput()
    {
        using var form = new Form();
        var editor = form.Controls.Add(new TextBox());
        form.Show();
        try
        {
            editor.Select();
            var hwnd = form.PlatformHandle.Handle;
            Assert.NotNull(form.TextInputClient);
            nint originalContext = ReadContext(hwnd);
            editor.ReadOnly = true;
            Assert.Equal(0, ReadContext(hwnd));
            SendMessage(hwnd, 0x0100, (nint)0xE7, 1);
            SendMessage(hwnd, 0x0102, (nint)'x', 1);
            Assert.Empty(editor.Text);
            editor.ReadOnly = false;
            editor.PasswordCharacter = '*';
            Assert.Equal(0, ReadContext(hwnd));
            // No language/profile or foreground change: exercise the real HWND's existing
            // Unicode path while IME is disabled for this password client.
            SendMessage(hwnd, 0x0100, (nint)0xE7, 1);
            SendMessage(hwnd, 0x0102, (nint)'ą', 1);
            Assert.Equal("ą", editor.Text);
            editor.PasswordCharacter = null;
            Assert.Equal(originalContext, ReadContext(hwnd));
            Assert.False(form.RequestSoftwareKeyboard(true));
            var old = form.TextInputClient!;
            form.Close();
            Assert.Null(old.GetState());
            Assert.False(old.CommitText("late"));
        }
        finally { form.Close(); }
    }

    [Fact]
    public void UnicodeWindowInputPreservesLogicalOrderWhenCopiedFromReadOnlyTextBox()
    {
        using var form = new Form();
        var editor = form.Controls.Add(new TextBox { MultiLine = true, Dock = DockStyle.Fill });
        form.Show();
        try
        {
            editor.Select();
            const string text = "MTD 12 | שלום 34 | OK (1)";
            var hwnd = form.PlatformHandle.Handle;
            foreach (char character in text)
            {
                SendMessage(hwnd, 0x0100, (nint)0xE7, 1); // WM_KEYDOWN, VK_PACKET
                SendMessage(hwnd, 0x0102, (nint)character, 1); // WM_CHAR
            }
            Assert.Equal(text, editor.Text);
            editor.ReadOnly = true;

            // Only the window is native. Keep both copy operations off the OS clipboard.
            var clipboard = new TextClipboard();
            using var scope = AvaloniaGlobals.PushServiceForTesting<IClipboard>(clipboard);
            foreach (var (start, end) in new[] { (9, 16), (16, 9) })
            {
                editor.SelectionStart = start;
                editor.SelectionEnd = end;
                clipboard.Text = null;
                editor.Copy();
                Assert.Equal("שלום 34", clipboard.Text);
                Assert.Equal(text, editor.Text);
            }
        }
        finally { form.Close(); }
    }

    private sealed class TextClipboard : IClipboard
    {
        public string? Text { get; set; }

        public Task SetTextAsync(string? value)
        {
            Text = value;
            return Task.CompletedTask;
        }

        public Task<string?> GetTextAsync() => Task.FromResult(Text);
        public Task ClearAsync() => SetTextAsync(null);
        public Task<object?> GetDataAsync(string format) => throw new NotSupportedException();
        public Task<string[]> GetFormatsAsync() => throw new NotSupportedException();
        public Task SetDataObjectAsync(IDataObject data) => throw new NotSupportedException();
    }

    private static nint ReadContext(nint hwnd)
    {
        nint context = ImmGetContext(hwnd);
        if (context != 0) Assert.True(ImmReleaseContext(hwnd, context));
        return context;
    }

    [DllImport("imm32.dll", ExactSpelling = true)]
    private static extern nint ImmGetContext(nint hwnd);
    [DllImport("imm32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ImmReleaseContext(nint hwnd, nint context);
    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern nint SendMessage(nint hwnd, uint message, nint wParam, nint lParam);
}
