# Text input and composition

ModernFormsNext separates physical keys from text. `KeyDown`/`KeyUp` describe key
transitions and command gestures; raw committed text retains the existing `KeyPress`
route. Native composition uses `WindowKit.Input.ITextInputClient` over the editor's
existing document. No hidden native text control or additional focus manager is used.

## Keyboard focus ownership and transitions

Each window adapter and each `SkiaControlSurface` has zero or one keyboard focus
owner. `Selected` and `Focused` describe this same logical selection; native window
activation and Android screen-reader accessibility focus are separate concepts.
The two root types use one internal `ControlFocusScope`, rather than inferring an
owner from focus events or scanning the tree. There is no process-wide focus owner.

`Control.Select()`, Tab traversal, pointer selection and semantic/automation focus
actions all use the same UI-thread transaction. Direct selection ignores `TabStop`;
Tab traversal retains its existing ordering and filtering. A destination must be
selectable, effectively visible/enabled, live, outside a retiring subtree and part
of the target root. Selecting the current owner is a no-op.

An ordinary A-to-B transition has this order:

1. Resolve the destination and run the internal preflight. When B has
   `CausesValidation == true`, A runs `Validating`, then pending `OnValidation`
   binding writes, then `Validated`. Cancellation/failure keeps A and its text
   session. Recheck lifetime, ancestry and request identity before committing.
2. Commit the owner to B, clear A's `Selected`/`Focused`, and set B's flags without
   invoking observers between those writes.
3. Refresh the existing text-input host: revoke A's borrowed session, finish its
   composition and acquire B's session when text input is active and B is editable.
4. Complete A's interaction cleanup and publish `A.LostFocus`.
5. Publish `B.GotFocus` only if B and this request are still current.

Both focus observers therefore see a coherent committed owner. This fixes the old
window behavior that published B's `GotFocus` while A was still selected and still
owned the adapter. Reentrant focus observers run synchronously: the latest valid request
wins. During departure validation, requests needing validation are instead coalesced
into one latest destination until the public cancellation decision and binding phase
finish. Cancel rejects that entire departure, including the pending redirect.
For example, `A.LostFocus` selecting C leaves C selected and suppresses the
obsolete `B.GotFocus`. Per-request and per-control versions prevent older callbacks
from restoring owners or publishing obsolete notifications. Pathological callback
cycles throw after 32 nested voluntary transitions; mandatory retirement still runs.

Hiding, disabling, detaching or disposing an owner **or its ancestor clears focus**.
These operations bypass preflight and do not automatically select a successor.
Moving between roots also clears selection; explicitly request focus after attaching
the control to its destination. Even detach/reattach within the same root requires
a new request. The retiring subtree cannot select itself from a teardown callback.

Window `Hide`, close/disposal, and surface disposal also clear ownership. `Show`
does not restore it automatically. Selecting an editor during initial window setup
is supported, but does not lend a native text session before activation. Native
deactivation, modal text handoff and `SetTextInputActive(false)` retire the text
session while preserving logical selection, so normal reactivation can reacquire it.

```csharp
source.Controls.Remove(editor); // Retires the old root's focus and text session.
destination.Controls.Add(editor);
editor.Select();                // Explicit request in the new, available root.
```

Exceptions do not roll back a committed owner or a newer reentrant request. Mandatory
retirement, interaction/router cleanup and applicable focus notifications are attempted
before rethrowing the original exception, or an aggregate when multiple operations
fail. A text-method failure revokes its old session; reacquisition continues through
the existing text-host recovery contract, never by retaining an obsolete client.
Overrides of focus notification methods should call their base implementations.

`GetContainerControl()` can discover existing `IContainerControl` implementations;
native ownership and recovery do not depend on that compatibility interface. This
validation API uses that existing private preflight and adds no public `ContainerControl`,
`Enter`/`Leave`, `Focus()` alias, or native-view hosting. Forced retirement cannot be
vetoed. See [native validation](validation.md) for explicit validation, binding failure
and callback semantics. A canceled pointer departure does not finish composition or
start a click/capture gesture on the rejected destination.

## Keyboard hints

```csharp
using ModernFormsNext;
using ModernFormsNext.WindowKit.Input;

var address = new TextBox
{
    TextInputOptions = new TextInputOptions
    {
        Scope = TextInputScope.Email,
        AutoCorrect = false,
        Capitalization = TextInputCapitalization.None,
        Action = TextInputAction.Next
    }
};

address.TextCompositionChanged += (_, e) =>
    status.Text = $"{e.Stage}: [{e.Start}, {e.End}), revision {e.Revision}";
```

Scopes are Text, Numeric, Email, Url, Phone and Password. They request native keyboard
behavior; they do not validate or sanitize the document. Existing `ReadOnly`,
`MultiLine` and `PasswordCharacter` determine effective capabilities. Password input
disables correction/capitalization hints and requests native privacy behavior.
Return actions include Default, Done, Go, Search, Send, Next and Previous. Next and
Previous use normal framework focus traversal; custom clients may handle actions.
Native OS/IME policy can ignore hints. An unsupported action returns false.

All mutable text-service operations and state queries require the owning UI thread.
Geometry and hint changes raise `StateChanged` as well as text/selection changes;
the document's `Revision` is specifically a text/range observation token.

## Composition is an editor operation

| Operation | Effect |
|---|---|
| `SetComposingText(text, cursor)` | Starts or replaces provisional text in the real document. The first update captures the replaced fragment. |
| `SetComposingRegion(start, end)` | Marks existing text without changing text or selection. Uses clipped absolute UTF-16 edges. |
| `CommitText(text, cursor)` | Replaces composition or selection, applies the requested caret and accepts the result. Empty text can delete a selection. |
| `FinishComposition()` | Accepts the current visible provisional text and drops composition markers. |
| `CancelComposition()` | Restores the original replaced fragment and oriented selection if the checkpoint still belongs to this edit. |
| `SetSelection(start, end)` | Changes oriented absolute UTF-16 selection without deriving text from keys. |
| `DeleteSurroundingText(before, after, inCodePoints)` | Deletes around the selection through the existing Unicode-safe editor operations. |

The cursor parameter follows native input-connection semantics: positive values are
relative to insertion end minus one; zero and negative values are relative to insertion
start. The editor clips the resulting caret. UTF-16 offsets preserve .NET/WinForms-like
indexing; semantic edits avoid splitting surrogate pairs. Full semantic input strings
must contain complete Unicode scalars. The existing raw UTF-16 character transport
continues to support platforms that deliver surrogate pairs in two character events.
MaxLength still counts UTF-16 units, but truncation cannot retain only half a pair.
Native newline payloads preserve the full LF/CRLF text through the existing virtual edit
path, including text following a leading newline. A standalone CR retains the existing
multiline Enter convention of one LF. Single-line filtering and Markdown's `AcceptsReturn`
policy still apply; newline-only input does not delete a single-line selection.
Deletion keeps complete text elements, which can remove more units than requested when
a request intersects a combined glyph or emoji sequence.

TextBox, multiline TextBox, RichTextBox and MarkdownEditor share the same client and
document editing path. Ordinary virtual edits and legacy KeyPress/TextChanged callbacks
remain observable. Those legacy callbacks can see the intermediate selection used for
replacement; coherent text-service StateChanged and composition notifications follow
the final state. Nested semantic edits are rejected. Application callbacks that change
text, focus or ownership invalidate the pending edit, so obsolete completion cannot
overwrite another control or a later application assignment.

RichTextBox cancellation restores the affected typed formatting runs instead of
round-tripping the whole document through RTF. This does not add a general RichTextBox
undo system. Markdown uses its existing edit transaction and delta history: one
composition becomes one history edit with final selection; cancellation restores the
checkpoint without adding a transient undo entry. Unrelated programmatic edits/commands
finish or invalidate an existing checkpoint before proceeding.

The provisional range is underlined using the existing shaped text block, including
styled runs, wrapping, bidirectional ordering, zoom and the normal text viewport clip.
No second layout pass or document is created for this adornment. Finish/cancel and
composition-region changes invalidate rendering through the normal editor path.

### Pointer capture during composition completion

On the owning UI thread, a Down inside the focused editor finishes composition
before caret placement. The visible text stays in the document. The surface can
raise `Invalidated` synchronously while finishing, before registering the pointer.
If a callback leaves a newer Down active for the same ID, that press keeps its
capture and tap origin. The older call returns without delivering another
`MouseDown`. A different ID can remain active independently.

This managed example deliberately reenters the surface. Unsubscribe first because
the nested call can also invalidate the surface. Positions are logical pixels.

```csharp
using System;
using ModernFormsNext;
using static ModernFormsNext.ControlSurfacePointerAction;

using var editor = new TextBox();
using var surface = new SkiaControlSurface(editor);
surface.Resize(200, 40);
editor.Select();
surface.SetComposingText("zaż");
editor.MouseDown += (_, e) => Console.WriteLine($"Down at {e.X}");
editor.Click += (_, _) => Console.WriteLine("Click");
editor.MouseUp += (_, _) => Console.WriteLine("Up");
surface.Invalidated += ReplacePress;

surface.ProcessPointer(7, Down, 10, 10);
surface.ProcessPointer(7, Up, 100, 10);
Console.WriteLine(surface.ActivePointerCount);

void ReplacePress(object? sender, EventArgs args)
{
    surface.Invalidated -= ReplacePress;
    surface.ProcessPointer(7, Down, 100, 10);
}
```

The output is `Down at 100`, `Click`, `Up`, then `0`. The surface borrows the
editor, so dispose the surface first. This example needs no native IME or window.

## Ownership, popup and lifecycle behavior

`WindowBase.TextInputClient` and `SkiaControlSurface.TextInputClient` lend a **session**
for the current canonical focused control. Keep the captured instance for native callbacks.
A retired instance returns null state and false for edits; it never resolves a newer
focus target. Focus transfer, hiding/disabling/removing an ancestor, modal ownership,
host pause, native handoff and disposal retire the old session. Returning to the same
editor creates a fresh session.

Ordinary focus/host retirement preserves the currently visible provisional text through
FinishComposition. Explicit native cancellation or CancelComposition rolls back its still
current checkpoint. Removing or disposing a client cancels ownership of its native session;
it does not silently erase already visible Android text. Revocation precedes callbacks and
native cancellation, including reentrant teardown.

An editable Windows popup borrows the owner's native keyboard/IME transport because
normal framework popups do not activate their own HWND. The backend maps its caret into
owner coordinates and conditionally releases only its own lease. Raw key/text events use
the popup's existing adapter and command resolver while it has a live text client.
Noneditable menu/ComboBox routing retains its existing behavior. Hiding a popup or closing
a modal dialog permits the owner to acquire a fresh session; late popup callbacks cannot
clear a newer owner/other-popup lease.

For a custom embedded native host:

```csharp
surface.AttachTextInputMethod(nativeTextMethod); // optional ITextInputMethod
surface.SetTextInputActive(false);                // pause or lend focus to a native editor
surface.SetTextInputActive(true);                 // reacquire current framework selection
bool accepted = surface.RequestSoftwareKeyboard(true);
```

Native methods and control trees are borrowed. Detach/disposal clears native connections,
but the surface does not dispose its caller-owned root or native view. The Android sample
ties this handoff to its existing Activity/Skia host lifecycle. These seams prepare future
native hosted editors; they do not implement WebView, Media or a native control hierarchy.

## Bounded surrounding text and caret geometry

`GetState(maximumTextLength, textStart)` returns an immutable `TextInputState`. Its default
window is near the caret; an explicit absolute origin requests another document portion.
The hard maximum is 65,536 UTF-16 units, and a zero-length request returns metadata/geometry
without text. Actual `TextStart` can move to preserve scalar boundaries. `DocumentLength`,
selection and composition use **absolute** offsets, including ranges outside the returned
slice. Never mistake `Text.Length` for the whole document length.

CaretRectangle and optional CaretBaseline come from the same shaped plain/styled block
used by rendering. A control client reports local logical pixels. The host session applies
existing ancestor/presentation/scroll transforms and reports logical host-client pixels;
the native adapter applies actual DPI/density and screen origin. Baseline comes from the
shaped line rather than the caret rectangle's lower edge. Arbitrarily transformed editors
are represented by a bounding caret rectangle; this is not a complete character-layout API.

Custom document/code controls override protected `Control.GetTextInputClient()` and return
a stable adapter over their own existing editor. They need not inherit TextBox or expose
their complete document. Implement the bounded query, semantic operations, capability and
geometry notifications; keep platform types out of the adapter. The host remains responsible
for focus/session identity and coordinate conversion.

The old `ControlSurfaceTextInputState` and Android event/provider APIs remain available for
existing integrations. The old surface snapshot is a full TextBox snapshot; new native hosts
should attach ITextInputMethod and use bounded queries. Once the Android host is configured
with a shared client, configured-null means no editor; it never falls back to legacy events
and accidentally targets another control.

## Platform boundaries

Windows uses the existing IMM32 message path and a borrowed HWND input context. Handled
result flags are removed before default processing so a result is inserted exactly once.
Preedit, result, empty result and cancellation are distinct; candidate/composition position
updates use host caret geometry. IMM32 input-context access is balanced across failures.
This is IMM32-compatible text service support, **not a TSF text store**. Full TSF document
locking, reconversion, handwriting, dictation and touch-keyboard integration are not supplied.
`RequestSoftwareKeyboard` returns false on this Windows adapter. Password/read-only/nontext
clients disassociate the native IME context; ordinary password WM_CHAR entry remains available.
Consequently Windows IME composition in password fields is intentionally unavailable.
See Microsoft's [IMM32 composition contract](https://learn.microsoft.com/en-us/windows/win32/intl/wm-ime-composition),
[TSF overview](https://learn.microsoft.com/en-us/windows/win32/tsf/text-services-framework)
and [input-scope password limits](https://learn.microsoft.com/en-us/windows/win32/api/inputscope/ne-inputscope-inputscope).

Android uses a captured InputConnection session with bounded before/after/selected/extracted
queries, selection notifications, EditorInfo hints/actions, batch coalescing and connection
retirement. API-specific calls are guarded. Surrounding/extracted results preserve their
document origin. Oversized selected ranges return unavailable. A password connection keeps
native editing and selection available, but withholds text from before/after/selected/surrounding
and extracted-text queries. Password metadata and keyboard options are still sent to Android. CursorAnchorInfo reports the
insertion marker/selection; unsupported character/editor/line-bound filters return false.
IME-synthetic editing keys retain selection modifiers such as Shift while remaining excluded
from command bindings. The native SelectAll context action selects the captured client's full
document using metadata only; other InputConnection context-menu actions are not supplied.
See Android's [InputConnection](https://developer.android.com/reference/android/view/inputmethod/InputConnection)
and [CursorAnchorInfo](https://developer.android.com/reference/android/view/inputmethod/CursorAnchorInfo.Builder).

Native keyboard visibility remains OS policy.
During a synchronous Next/Previous focus transfer, Android defers the old client's dismissal
until the next UI turn and cancels it when a new client takes over. The callback also checks
native focus and attachment so it cannot hide another native view's keyboard.
Framework `WindowInsets.Ime` is informational; general automatic keyboard avoidance is not
added. An application can combine the existing
inset, current caret and its normal scrolling policy, as the cross-platform sample does.
The Android sample explicitly requests `AdjustResize`: Android sees one Skia view and cannot
infer the scroll controls within it. After native viewport resizing the page scrolls the
current caret; remaining edge-to-edge overlap is handled without subtracting keyboard height
twice. A focus-only Next/Previous transition schedules scrolling after the canonical client
has changed. Root-window insets are intersected with the actual surface bounds before conversion.
API 23–29 still lacks the typed IME inset used by the newer adapter.

## Diagnostics and verification

TextInputDiagnostics is detached metadata: generation, ownership/capability flags, revision,
ranges, scope and at most 64 event kinds. It contains no control references, control names,
surrounding/selected/composing text or password values. TextInputState intentionally carries
text for native editing and must not be logged as diagnostics. Native sensitive tracing, if
explicitly enabled, is a separate opt-in facility.

ControlGallery's **Text input and IME** page offers real editors, hints, a metadata display,
explicit preview/finish/cancel operations and popup/modal fields. Preview buttons exercise
shared operations; their success is not evidence of an installed native CJK IME. The Android
cross-platform sample provides real shared editor consumers and the native input adapter.

TestHost's `Input.SetComposingText`, `CommitComposition`, `FinishComposition` and
`CancelComposition` call the production session/editor. `Input.TextInputClient` can be retained
to test rejected late callbacks. `Input.TextInput` remains the ordinary raw-text test helper.
These tests do not emulate OS IME candidate selection, physical keyboards or vendor behavior.

The Android [IME compatibility scenario](android-release-validation.md#repeatable-commands)
uses calls on the native InputConnection for Japanese, Chinese and Korean fixture text. It verifies
the shared editors, surrounding text and selection, password redaction, stale-session rejection
and Activity recreation. These scripted calls do not choose a candidate in a provider's UI.
The Windows IMM32 tests verify the device-pixel caret and candidate exclusion rectangle at
96, 120, 144, 168 and 216 DPI. The real candidate window remains a separate observation.

The evolving [issue run report](development/codex-autonomous-issue-run.md) records exact
validated source, builds, tests and native observations. Until those observations are recorded,
this guide is an implementation contract, not a passing native-language/device compatibility
matrix. Physical-device, vendor IME, language/layout and manual candidate-window acceptance
remain separate from deterministic protocol tests and native injected-message tests.

## 1.12.0 qualification

Windows targeted checks cover the IMM32 candidate coordinate contract during DPI
changes and the actual HWND Unicode path, including keyboard-owner and popup
handoff. The tested desktop had Polish (Programmers) configured. The IMM32
candidate tests use a simulated native transport.

On a physical NX769J running Android API 36, the native InputConnection runner
passed 82 assertions for TextBox, multiline TextBox, RichTextBox and the
MarkdownEditor source. In a separate run, taps on real Gboard keys entered
Latin text in the single-line editor. Next moved focus to the multiline editor
and the first editor kept the entered word. See the
[#131 qualification results](https://github.com/ProGraMajster/ModernFormsNext/issues/131#issuecomment-7066655444).

Live candidate placement on Windows with a CJK IME, vendor CJK composition on
Android and more keyboard layouts are tracked in
[#537](https://github.com/ProGraMajster/ModernFormsNext/issues/537).
Android physical hardware keyboard coverage is tracked in
[#109](https://github.com/ProGraMajster/ModernFormsNext/issues/109).
