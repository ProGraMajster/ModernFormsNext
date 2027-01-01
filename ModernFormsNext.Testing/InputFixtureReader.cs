using System.Drawing;
using System.Security.Cryptography;
using System.Text.Json;

namespace ModernFormsNext.Testing;

// The parser has no access to controls, dispatchers or the test clock. Validate a private
// snapshot of exactly the bytes approved by the fixture, including the last transition.
internal sealed class InputFixtureReader
{
    internal const int MaxEvents = 1024;
    private const int MaxBytes = 65536;
    private readonly List<InputStep> steps = [];
    private bool pressed;
    private int? contact;
    private bool composing;
    private bool editor;

    internal TestViewport Viewport { get; private set; }
    internal long Duration { get; private set; }
    internal IReadOnlyList<InputStep> Steps => steps;
    internal bool IsEditor => editor;

    internal InputReplayResult Read(ReadOnlySpan<byte> json, ReadOnlySpan<byte> pin,
        ReadOnlySpan<InputFixture> allowed)
    {
        if (json.Length is 0 or > MaxBytes || pin.Length != SHA256.HashSizeInBytes || allowed.Length > 2)
            return InputReplayResult.InvalidRecording;
        byte[] bytes = json.ToArray();
        if (!CryptographicOperations.FixedTimeEquals(SHA256.HashData(bytes), pin))
            return InputReplayResult.InvalidRecording;

        try
        {
            var reader = new Utf8JsonReader(bytes, new JsonReaderOptions { MaxDepth = 3 });
            Next(ref reader, JsonTokenType.StartObject);
            Require(Field(ref reader, "version"u8) == 1);
            int kind = Field(ref reader, "target"u8);
            Require(kind is 1 or 2);
            editor = kind == 2;
            int width = Field(ref reader, "width"u8);
            int height = Field(ref reader, "height"u8);
            Require(width is > 0 and <= 65535 && height is > 0 and <= 65535);
            Viewport = new TestViewport(width, height);
            Next(ref reader, JsonTokenType.PropertyName);
            Require(reader.ValueTextEquals("events"u8));
            Next(ref reader, JsonTokenType.StartArray);
            while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
            {
                Require(reader.TokenType == JsonTokenType.StartArray && steps.Count < MaxEvents);
                var row = new InputStep((InputKind)Number(ref reader),
                    new Point(Number(ref reader), Number(ref reader)), Number(ref reader), Number(ref reader), Ticks(ref reader));
                Next(ref reader, JsonTokenType.EndArray);
                Validate(row);
                steps.Add(row);
            }
            Require(reader.TokenType == JsonTokenType.EndArray && steps.Count > 0 && !pressed && contact is null && !composing);
            Next(ref reader, JsonTokenType.EndObject);
            Require(!reader.Read() && bytes.AsSpan().SequenceEqual(InputRecording.Encode(editor, Viewport, steps)));
            foreach (var symbol in allowed) Require(Enum.IsDefined(symbol));
            foreach (var row in steps)
                if (row.Kind is InputKind.Compose or InputKind.Commit && !allowed.Contains((InputFixture)row.A))
                    return InputReplayResult.FixturesRequired;
            return InputReplayResult.Completed;
        }
        catch (Exception error) when (error is JsonException or FormatException or InvalidOperationException)
        {
            return InputReplayResult.InvalidRecording;
        }
    }

    private static void Require(bool valid)
    {
        if (!valid) throw new FormatException();
    }

    private static void Next(ref Utf8JsonReader reader, JsonTokenType type)
        => Require(reader.Read() && reader.TokenType == type);

    private static int Field(ref Utf8JsonReader reader, ReadOnlySpan<byte> name)
    {
        Next(ref reader, JsonTokenType.PropertyName);
        Require(reader.ValueTextEquals(name));
        return Number(ref reader);
    }

    private static int Number(ref Utf8JsonReader reader)
    {
        Next(ref reader, JsonTokenType.Number);
        return reader.GetInt32();
    }

    private static long Ticks(ref Utf8JsonReader reader)
    {
        Next(ref reader, JsonTokenType.Number);
        return reader.GetInt64();
    }

    internal static bool IsPointer(InputKind kind) =>
        kind is InputKind.Move or InputKind.Down or InputKind.Up or InputKind.Wheel or InputKind.Touch;

    internal static bool SafeKey(Keys key, bool editor)
    {
        var code = key & Keys.KeyCode;
        if ((key & ~(Keys.KeyCode | Keys.Shift | Keys.Control)) != 0) return false;
        if (code is (>= Keys.F1 and <= Keys.F12) or Keys.Left or Keys.Right or Keys.Up or Keys.Down) return true;
        return !editor && key is Keys.Enter or Keys.Space or Keys.Escape or Keys.Home or Keys.End or Keys.PageUp or Keys.PageDown;
    }

    private void Validate(InputStep step)
    {
        if (IsPointer(step.Kind))
            Require(!editor && step.Point.X >= 0 && step.Point.X < Viewport.Width &&
                step.Point.Y >= 0 && step.Point.Y < Viewport.Height);
        else Require(step.Point == Point.Empty);

        if (step.Kind != InputKind.Advance) Require(step.Ticks == 0);
        if (step.Kind is not (InputKind.Wheel or InputKind.Touch))
        {
            Require(step.B == 0);
            if (step.Kind is not (InputKind.Key or InputKind.Compose or InputKind.Commit)) Require(step.A == 0);
        }

        bool idle = !pressed && contact is null && !composing;
        switch (step.Kind)
        {
            case InputKind.Move:
                Require(contact is null);
                break;
            case InputKind.Down:
                Require(idle);
                pressed = true;
                break;
            case InputKind.Up:
            case InputKind.LoseCapture:
                Require(pressed);
                pressed = false;
                break;
            case InputKind.Wheel:
                Require(idle && step.A is >= short.MinValue and <= short.MaxValue && step.B is >= short.MinValue and <= short.MaxValue);
                break;
            case InputKind.Touch:
                var action = (ControlSurfacePointerAction)step.B;
                Require(step.A is >= 0 and < 16 && Enum.IsDefined(action) &&
                    (action == ControlSurfacePointerAction.Down ? idle : contact == step.A));
                contact = action is ControlSurfacePointerAction.Up or ControlSurfacePointerAction.Cancel ? null : step.A;
                break;
            case InputKind.Key:
                Require(idle && SafeKey((Keys)step.A, editor));
                break;
            case InputKind.Advance:
                Require(step.Ticks >= 0 && step.Ticks <= TimeSpan.TicksPerDay - Duration);
                Duration += step.Ticks;
                break;
            case InputKind.Compose:
            case InputKind.Commit:
                Require(editor && Enum.IsDefined((InputFixture)step.A));
                composing = step.Kind == InputKind.Compose;
                break;
            case InputKind.Finish:
            case InputKind.Cancel:
                Require(composing);
                composing = false;
                break;
            default:
                throw new FormatException();
        }
    }
}
