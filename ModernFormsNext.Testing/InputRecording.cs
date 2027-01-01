using System.Buffers;
using System.Drawing;
using System.Text.Json;
using ModernFormsNext.WindowKit.Input;

namespace ModernFormsNext.Testing;

/// <summary>Names built-in, non-secret test data. Only the numeric symbol enters a recording.</summary>
public enum InputFixture
{
    /// <summary>A short Latin word with a diacritic.</summary>
    Latin = 1,
    /// <summary>A Japanese greeting.</summary>
    Japanese = 2
}

/// <summary>Describes the outcome without exposing event indices, target names, or callback exceptions.</summary>
public enum InputReplayResult
{
    /// <summary>Every action completed on the original route.</summary>
    Completed,
    /// <summary>The operation was cancelled at an action boundary.</summary>
    Cancelled,
    /// <summary>The recording was redacted or a target, route, lifetime or callback check failed.</summary>
    Unavailable,
    /// <summary>Replay requires explicit permission to resolve built-in text symbols.</summary>
    FixturesRequired,
    /// <summary>The supplied versioned bytes do not match the owned recording.</summary>
    InvalidRecording
}

internal enum InputKind
{
    Move = 1, Down = 2, Up = 3, Wheel = 4, Touch = 5, Key = 6, Advance = 7,
    Compose = 8, Commit = 9, Finish = 10, Cancel = 11, LoseCapture = 12
}

internal readonly record struct InputStep(InputKind Kind, Point Point = default, int A = 0, int B = 0, long Ticks = 0);

/// <summary>A bounded, immutable record of explicitly issued TestHost actions on one focused control.</summary>
/// <remarks>
/// The live window and target are weakly bound and never serialized. Version 1 accepts only the
/// canonical UTF-8 representation of a locally owned recording. Files cannot grant permission to
/// execute input. A failed recording collapses to one constant marker, including all earlier actions.
/// </remarks>
public sealed class InputRecording
{
    private readonly WeakReference<TestInput>? owner;
    private readonly WeakReference<Control>? target;
    private readonly long focusVersion;
    private readonly WeakReference<ITextInputClient>? editor;
    private readonly InputStep[] steps;
    private readonly byte[] json;

    internal static readonly InputRecording Redacted = new();

    private InputRecording()
    {
        steps = [];
        json = "{\"version\":1,\"redacted\":true}"u8.ToArray();
    }

    internal InputRecording(TestInput input, Control control, TestViewport viewport, List<InputStep> events,
        ITextInputClient? client, long durationTicks)
    {
        owner = new(input);
        target = new(control);
        focusVersion = control.GetFocusScope().Version;
        if (client is not null) editor = new(client);
        DurationTicks = durationTicks;
        Viewport = viewport;
        steps = events.ToArray();
        json = Encode(control is TextBox, viewport, steps);
    }

    internal static byte[] Encode(bool editor, TestViewport viewport, IReadOnlyList<InputStep> steps)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using var writer = new Utf8JsonWriter(buffer);
        writer.WriteStartObject();
        writer.WriteNumber("version", 1);
        writer.WriteNumber("target", editor ? 2 : 1);
        writer.WriteNumber("width", viewport.Width);
        writer.WriteNumber("height", viewport.Height);
        writer.WriteStartArray("events");
        foreach (var step in steps)
        {
            writer.WriteStartArray();
            writer.WriteNumberValue((int)step.Kind);
            writer.WriteNumberValue(step.Point.X);
            writer.WriteNumberValue(step.Point.Y);
            writer.WriteNumberValue(step.A);
            writer.WriteNumberValue(step.B);
            writer.WriteNumberValue(step.Ticks);
            writer.WriteEndArray();
        }
        writer.WriteEndArray();
        writer.WriteEndObject();
        writer.Flush();
        return buffer.WrittenSpan.ToArray();
    }

    /// <summary>Gets whether recording failed closed and no actions or target references remain.</summary>
    public bool IsRedacted => owner is null;

    /// <summary>Returns a fresh, compact version 1 UTF-8 JSON document without a BOM or trailing newline.</summary>
    /// <returns>Detached bytes suitable for comparison with an owned recording.</returns>
    public byte[] ToJson() => (byte[])json.Clone();

    internal long DurationTicks { get; }
    internal bool MatchesEditor(ITextInputClient? client)
        => editor is null ? client is null : editor.TryGetTarget(out var saved) && ReferenceEquals(saved, client);
    internal TestViewport Viewport { get; }
    internal IReadOnlyList<InputStep> Steps => steps;
    internal bool NeedsFixtures => steps.Any(s => s.Kind is InputKind.Compose or InputKind.Commit);
    internal Control? Resolve(TestInput input)
        => owner is not null && owner.TryGetTarget(out var source) && ReferenceEquals(source, input)
            && target!.TryGetTarget(out var control) && !control.IsDisposed &&
            control.FindExistingFocusScope()?.Version == focusVersion ? control : null;

    // Equality to the complete canonical language for this capability rejects even a syntactically
    // valid edit before parsing, allocating or acting on any untrusted field.
    internal bool Matches(ReadOnlySpan<byte> bytes) => bytes.SequenceEqual(json);
}

/// <summary>Issues and records synthetic actions synchronously during <see cref="TestInput.Record"/>.</summary>
/// <remarks>Use on the owner thread within the supplied callback only. Finish all gestures before returning.
/// Invalid arguments, nested actions or an unsafe route invalidate the whole recording.</remarks>
public sealed class InputRecorder
{
    private Action<InputStep>? send;
    internal InputRecorder(Action<InputStep> send) => this.send = send;
    internal void Retire() => send = null;
    private void Send(InputStep step)
        => (send ?? throw new InvalidOperationException("The recording scope ended."))(step);

    /// <summary>Moves the mouse through normal hit testing.</summary>
    /// <param name="point">Logical client point over the focused target.</param>
    public void Move(Point point) => Send(new(InputKind.Move, point));

    /// <summary>Presses the primary mouse button.</summary>
    /// <param name="point">Logical client point over the focused target.</param>
    public void PointerDown(Point point) => Send(new(InputKind.Down, point));

    /// <summary>Releases the owned primary mouse press.</summary>
    /// <param name="point">Logical client point over the focused target.</param>
    public void PointerUp(Point point) => Send(new(InputKind.Up, point));

    /// <summary>Moves, presses and releases without advancing the clock.</summary>
    /// <param name="point">Logical client point over the focused target.</param>
    public void Click(Point point)
    {
        Move(point);
        PointerDown(point);
        PointerUp(point);
    }

    /// <summary>Cancels the owned mouse press without clicking.</summary>
    public void LoseCapture() => Send(new(InputKind.LoseCapture));

    /// <summary>Routes signed wheel deltas without scaling their magnitude.</summary>
    /// <param name="point">Logical client point over the focused target.</param>
    /// <param name="delta">Horizontal and vertical framework wheel units, each in the signed 16-bit range.</param>
    public void Wheel(Point point, Point delta) => Send(new(InputKind.Wheel, point, delta.X, delta.Y));

    /// <summary>Delivers a transition for one active touch contact through the shared surface.</summary>
    /// <param name="contact">Synthetic contact slot from 0 through 15, stable until up or cancel.</param>
    /// <param name="action">Down, move, up or cancel.</param>
    /// <param name="point">Logical client point over the focused target.</param>
    public void Touch(int contact, ControlSurfacePointerAction action, Point point)
        => Send(new(InputKind.Touch, point, contact, (int)action));

    /// <summary>Delivers a checked key-down and key-up pair without generating characters.</summary>
    /// <param name="key">F1 through F12 or arrows with optional Shift or Control. Buttons also
    /// accept unmodified Enter, Space, Escape, Home, End, PageUp and PageDown.</param>
    public void PressKey(Keys key) => Send(new(InputKind.Key, A: (int)key));

    /// <summary>Advances the existing test clock by an exact delta, including explicit zero frames.</summary>
    /// <param name="elapsed">Nonnegative duration. Total recorded time cannot exceed one day.</param>
    public void Advance(TimeSpan elapsed) => Send(new(InputKind.Advance, Ticks: elapsed.Ticks));

    /// <summary>Starts or updates provisional text in the bound editor.</summary>
    /// <param name="fixture">Explicit built-in test data symbol.</param>
    public void Compose(InputFixture fixture) => Send(new(InputKind.Compose, A: (int)fixture));

    /// <summary>Commits text over the selection or current composition using the bound editor client.</summary>
    /// <param name="fixture">Explicit built-in test data symbol.</param>
    public void Commit(InputFixture fixture) => Send(new(InputKind.Commit, A: (int)fixture));

    /// <summary>Accepts the owned provisional text.</summary>
    public void FinishComposition() => Send(new(InputKind.Finish));

    /// <summary>Restores the owned composition checkpoint.</summary>
    public void CancelComposition() => Send(new(InputKind.Cancel));
}
