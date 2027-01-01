using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ModernFormsNext;

public partial class StatusBar
{
    /// <summary>Gets or replaces the declarative sections as a Designer-editable JSON array.</summary>
    /// <value>Empty string for no entries. Each object needs a unique Id. Other fields use item defaults.</value>
    /// <remarks>
    /// Set on the UI thread. This replaces the entire collection after validation, detaching previous
    /// entries. Runtime commands, images and events are omitted. Reattach them in code after initialization.
    /// </remarks>
    /// <exception cref="JsonException">Invalid JSON, unknown fields, duplicate keys or inconsistent bounds.</exception>
    /// <exception cref="ArgumentException">An ID, alignment, percentage or width is invalid.</exception>
    /// <example><code>bar.ItemDefinitions = """[{"Id":"state","Text":"Ready"}]""";</code></example>
    [DefaultValue("")]
    public string ItemDefinitions
    {
        get => HasItems ? JsonSerializer.Serialize(Items.Select(i => new StatusDefinition {
            Id = i.Id, Text = i.Text, ToolTipText = i.ToolTipText, Alignment = i.Alignment,
            Enabled = i.Enabled, Visible = i.Visible, Priority = i.Priority, Separator = i.Separator,
            Width = i.Width, MinimumWidth = i.MinimumWidth, MaximumWidth = i.MaximumWidth,
            Stretch = i.Stretch, Progress = i.Progress
        }).ToArray(), StatusJson.Default.StatusDefinitionArray) : "";
        set {
            ObjectDisposedException.ThrowIf(Retired, this);
            var definitions = string.IsNullOrWhiteSpace(value) ? [] :
                JsonSerializer.Deserialize(value, StatusJson.Default.StatusDefinitionArray) ?? throw new JsonException();
            var keys = new HashSet<string>(StringComparer.Ordinal);
            var entries = new List<StatusBarItem>();
            try {
                foreach (var d in definitions) {
                    if (d == null || !keys.Add(d.Id) || d.MinimumWidth > d.MaximumWidth)
                        throw new JsonException("Expected unique IDs and ordered width limits.");
                    entries.Add(new StatusBarItem(d.Id) {
                        Text = d.Text, ToolTipText = d.ToolTipText, Alignment = d.Alignment,
                        Enabled = d.Enabled, Visible = d.Visible, Priority = d.Priority, Separator = d.Separator,
                        MinimumWidth = d.MinimumWidth, MaximumWidth = d.MaximumWidth, Width = d.Width,
                        Stretch = d.Stretch, Progress = d.Progress
                    });
                }
            } catch {
                foreach (var item in entries) item.Dispose();
                throw;
            }
            Items.ReplaceAll(entries.ToArray());
        }
    }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
internal sealed class StatusDefinition
{
    public string Id { get; set; } = "";
    public string Text { get; set; } = "";
    public string ToolTipText { get; set; } = "";
    public StatusBarAlignment Alignment { get; set; }
    public bool Enabled { get; set; } = true;
    public bool Visible { get; set; } = true;
    public int Priority { get; set; }
    public bool Separator { get; set; }
    public int Width { get; set; } = 80;
    public int MinimumWidth { get; set; } = 32;
    public int MaximumWidth { get; set; } = 4096;
    public bool Stretch { get; set; }
    public int? Progress { get; set; }
}

[JsonSourceGenerationOptions(UseStringEnumConverter = true, AllowDuplicateProperties = false)]
[JsonSerializable(typeof(StatusDefinition[]))]
internal partial class StatusJson : JsonSerializerContext;
