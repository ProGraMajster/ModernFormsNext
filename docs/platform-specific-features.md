# Platform-Specific Features

ModernFormsNext keeps shared controls and rendering platform-neutral. Features that require
operating system integration are exposed through framework APIs and implemented by platform
backends.

Windows is currently the primary and best-supported runtime target. When a backend does not
provide a platform feature, the public framework API should fail clearly instead of pretending
that the feature worked.

## App-private directories

Use `AppPrivateDirectories.Resolve` once per application session after backend startup.
Keep the immutable result with that session. Pickers still handle user-selected documents.
Lookup runs synchronously on the calling thread, has no UI or layout effects and needs
no window. Run file I/O away from the UI thread. The native providers require no UI thread.

Choose a unique, stable ID such as `example-reader`. Use 1–64 lowercase ASCII letters or
digits with optional internal hyphens. Uppercase, Unicode, whitespace, dots, separators,
drive and stream syntax and device names (including CON, PRN, AUX, NUL, COM0–9 and LPT0–9)
are rejected with `ArgumentException`. Null throws `ArgumentNullException`. The resolver
never folds case, trims, hashes or derives an ID from a display name. Changing it selects
different paths without migrating anything.

| Backend | Data | Cache |
| --- | --- | --- |
| Windows | Current user's LocalApplicationData / ModernFormsNext / Data / ID | Current user's LocalApplicationData / ModernFormsNext / Cache / ID |
| Android (experimental) | Application FilesDir / ID | Application CacheDir / ID |
| Explicit provider | Data parent / ID | Cache parent / ID |

The resolver does not create app directories, probe write access, copy, migrate, delete or
back up files. Android may provision the package parents when queried. No Activity, SAF
grant or broad storage permission is needed. Resolve again after process restart because
package locations can change. Android may include files in backup or device transfer
according to manifest rules and OS policy. Cache is excluded from Android Auto Backup.
Uninstall can remove both. On Windows the per-user local convention provides no backup
guarantee or protection against other programs running as that user. Apps using the same
ID and parents intentionally share paths. Treat cache as disposable at every read and
keep the only copy of valuable data elsewhere.

This example explicitly creates a durable directory on a write. A missing or read-only
location may resolve successfully. Catch actual I/O errors where the operation takes place.
Report only a safe status to diagnostics.

```csharp
using System;
using System.IO;
using ModernFormsNext.WindowKit.Platform.Services;
using ModernFormsNext.WindowKit.Platform.Storage;

static class Preferences
{
    public static bool Save(string text, IAppPrivateStorageProvider? provider = null)
    {
        try
        {
            var roots = AppPrivateDirectories.Resolve("example-reader", provider);
            Directory.CreateDirectory(roots.Data);
            File.WriteAllText(System.IO.Path.Combine(roots.Data, "settings.txt"), text);
            return true;
        }
        catch (PlatformServiceException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
        catch (IOException) { return false; }
    }
}

sealed class Portable(string baseDirectory) : IAppPrivateStorageProvider
{
    public (string? Data, string? Cache) GetParents() =>
        (System.IO.Path.Combine(baseDirectory, "settings"),
         System.IO.Path.Combine(baseDirectory, "thumbnails"));
}
```

Pass `new Portable(absoluteDirectory)` as the second argument to `Preferences.Save` to
bypass platform selection for that call. An explicit provider remains caller-owned.
For a headless session set `host.Services.PrivateStorage.Provider` before use. Its default
is unavailable and host disposal revokes the override.

Use fully qualified local parents with native separators. One trailing
separator is optional. Repeated separators, control characters, colons outside the drive
prefix, dot segments, trailing dots or spaces, device names, volume roots and UNC/device
prefixes are rejected. The resolver preserves the original Unicode spelling of each
directory name, including decomposed accents in a profile. It rejects equal or nested
parents using ordinal case-insensitive comparisons of both the original paths and NFC
copies, even on case-sensitive hosts. Only the original spelling is used for returned paths.
These comparisons inspect path text only. Providers must avoid filesystem aliases including short names, junctions,
symbolic links and Unicode aliases, and supply trusted locations. A later filesystem
change can invalidate isolation. Never infer that recursive deletion or untrusted child
paths are safe.

Inspect `PlatformServiceException.Status` for `NotSupported` (no provider or an explicit
unsupported result), `PermissionDenied` (explicit denial or `UnauthorizedAccessException`)
or `Unavailable` (missing or invalid parent value, unrelated service status or another
operational provider error). Provider cancellation throws a fresh
`OperationCanceledException` with the original token. The resolver discards provider
messages, exception data and inner exceptions. File operations by the app can include
paths in errors.

### Qualifying Windows profile isolation

Use only an existing isolated Windows test machine with two independently authorized
test sessions. Never create accounts, change profiles or inspect another user's files.
If the fixture is unavailable, record the two-profile check as outstanding.

1. In each session run `TwoFreshProcessesMatchCurrentUsersNativeLocalAppData` from
   the Windows backend tests. The parent asks the shell for the current user's LocalAppData.
   Two fresh child processes compare both purposes for one- and 64-character identities.
   A fresh random ID also checks that missing directories stay absent.
2. In each test session's initialized host, resolve `AppPrivateDirectories.Resolve("r")`.
   Use the fixture's private in-memory comparison channel to compare both absolute paths
   against both paths from the other session using `StringComparison.OrdinalIgnoreCase`.
   Require four distinct paths. Each process must resolve only its own session.
3. Record only the test revision, two native test outcomes and the distinctness result.
   Discard comparison inputs. Keep paths, account names and profile identifiers out of
   command lines, logs, screenshots and reports. A synthetic profile run alone cannot
   establish this result.

## Accessibility

The [canonical AccessibleObject model](accessibility/semantic-model.md) describes control
identity, names, state, actions, ranges and logical children. Windows and Android adapt that
same model. Phase 4's current implementation adds the following capabilities. Current native
validation is recorded in the [release matrix](android-release-validation.md) and
[#72 Form-host review](development/issue-72-final-review.md), separately from historical Phase 2/3 evidence.

| Capability | Windows | Android |
| --- | --- | --- |
| Current link/numeric/scrollbar composites | Hyperlink/Spinner/RangeValue and real logical parts | Native labelled nodes, range metadata and actions over the same controls |
| Viewports | Scroll/ScrollItem, native percentages and amounts | Directional/forward/backward actions, offsets and ShowOnScreen; granular amounts are API-gated |
| Managed grids | Grid/GridItem/Table/TableItem, headers, selection and normal value editing | Collection/item metadata, headings, selection, SetText and reveal |
| Date/calendar | Existing native popup root with date/month/year peers and grid semantics | Value, checkbox, stepping and calendar popup through the bounded Form host; standalone windowless surfaces still require a usable Form popup host |
| Existing text editors | Text/TextRange, supported attributes, selection, shaped range geometry and scroll | Native selection and movement granularity over the same provider; no character-location extra-data claim |
| Preference detection | High-contrast system colors and owned UISettings text-scale observation | Current Activity font scale and API 34+ contrast; unavailable fields remain unknown |

The [current-control](accessibility/current-controls.md),
[viewport](accessibility/scroll-viewports.md),
[grid/calendar](accessibility/grids-and-calendars.md), and [text](accessibility-text.md)
guides specify precision, privacy, thread affinity and retained-object rules. Optional native
preference detection does not automatically replace an app's theme. The
[opt-in preference consumer](accessibility/preferences.md) selects an authored ThemeDefinition
and applies its typography multiplier once through the existing ThemeManager.

Read-only [diagnostics and Designer metadata](accessibility/diagnostics-and-designer.md) consume
the shared model. [Recycled containers](virtualization.md) now project logical items through the
same semantics. The full inspector/picker remains #61 and broader physical Android coverage remains #69. The bounded Android Form/window host
is implemented by [#72](android-windowing.md); independent desktop windows remain unsupported.
The [Phase 4 Android runner](accessibility/android-phase4-validation.md) is explicitly enabled.
It passed bounded native checks on the API 34 emulator and API 36 physical device in Debug and
Release. Those results do not substitute for human TalkBack assessment or broader vendor/device
coverage. Issue #59 remains open while those coverage and validation boundaries remain.

## Input, lifecycle and test infrastructure

[Shared IME clients](text-input.md), [commands](commands.md),
[Android hardware-key routing](android-hardware-input.md), and
[application lifecycle/state handoff](application-lifecycle.md) are already implemented
through the normal control and backend paths. Their native/vendor/device limits remain in
their respective matrices. The [headless TestHost](testing/testhost.md) supplies deterministic
input, focus, layout, scoped services and detached control/raster snapshots;
[AutomationSession](automation.md) provides bounded semantic snapshots and actions, with a
separately enabled [Windows live bridge](automation-live-bridge.md). These are available
foundations, not prerequisites still missing from the accessibility model.

## NotifyIcon

`NotifyIcon` represents an icon in the operating system notification area. The first
implementation is provided by the Windows backend.

Use `NotifyIcon` when an application should remain available from the Windows notification
area while no normal form is visible, or when it needs to show small status notifications.

```csharp
using ModernFormsNext;
using SkiaSharp;

using var trayIcon = new NotifyIcon
{
    Icon = SKBitmap.Decode("app-icon.png"),
    Text = "ModernFormsNext app",
    Visible = true
};

trayIcon.Click += (_, _) => mainForm.Show();
trayIcon.ShowBalloonTip(
    3000,
    "ModernFormsNext",
    "The application is still running.",
    NotifyIconBalloonIcon.Info);
```

### Activation Window

Assign `ActivationWindow` when a tray icon should restore or toggle a normal application
window after the user left-clicks the icon. `ActivationBehavior` controls what happens
after the `Click` event has been raised.

```csharp
using var trayIcon = new NotifyIcon
{
    Icon = SKBitmap.Decode("app-icon.png"),
    ActivationWindow = mainForm,
    ActivationBehavior = NotifyIconActivationBehavior.ToggleWindow,
    Text = "ModernFormsNext app",
    Visible = true
};
```

`NotifyIconActivationBehavior.ShowWindow` shows the assigned form when it is hidden,
restores it when it is minimized, and activates it. `ToggleWindow` hides the form when
it is visible and not minimized; otherwise it uses the same show, restore, and activate
behavior.

### Tray Context Menu

Use `NotifyIconContextMenu` for tray icons. Do not use the regular `ContextMenu` type here:
regular context menus are controls hosted in ModernFormsNext popup windows, while tray icons
are non-visual operating system objects.

```csharp
var menu = new NotifyIconContextMenu();

menu.Items.Add("Open", (_, _) => mainForm.Show());

var pauseItem = menu.Items.Add("Pause notifications");
pauseItem.Checked = true;
pauseItem.Click += (_, _) =>
{
    pauseItem.Checked = !pauseItem.Checked;
};

menu.Items.AddSeparator();
menu.Items.Add("Exit", (_, _) => Application.Exit());

trayIcon.ContextMenu = menu;
```

Important behavior:

- Target `net10.0-windows` and include the Windows backend when using this component.
- Creating `NotifyIcon` on a platform whose backend does not provide tray icon support throws
  `PlatformNotSupportedException`.
- Set `Icon` before setting `Visible` to `true`; otherwise `Visible` throws
  `InvalidOperationException`.
- The backend copies the supplied `SKBitmap` into a native icon handle. The caller still owns
  the original bitmap and should dispose it according to application lifetime rules.
- Dispose the `NotifyIcon` when it is no longer needed so the native tray icon and hidden
  message window are removed.
- `ShowBalloonTip` requires the icon to be visible. Modern Windows versions may ignore the
  requested timeout and apply system notification timing.
- `ActivationBehavior` runs only for left-click activation and only when
  `ActivationWindow` is assigned. The `Click` event is raised before the automatic window
  activation behavior runs.
- `NotifyIcon.ContextMenu` is shown by the backend as a native tray menu on right-click.
- `NotifyIconMenuItem.Checked` only controls the check mark shown by the platform menu. It
  does not toggle automatically when the user selects the item.
- `NotifyIconMenuItem.Items` creates a native submenu. Disabled items and separators are
  handled by the platform menu.
