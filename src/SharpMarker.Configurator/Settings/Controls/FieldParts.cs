using System.Text.Json.Nodes;
using Avalonia.Controls;

namespace SharpMarker.Configurator;

/// <summary>What a control factory is asked to build: one setting, as the document holds it now.</summary>
/// <param name="Section">The setting's section.</param>
/// <param name="Key">The setting's key in the section.</param>
/// <param name="Label">The row's label, which names the controls for assistive technology.</param>
/// <param name="Value">The value the document holds.</param>
/// <param name="Type">The CLR type of the setting.</param>
/// <param name="Unit">The unit shown beside a number.</param>
/// <param name="Default">The setting's default value, as JSON.</param>
/// <param name="Change">Writes an edited value into the draft.</param>
internal sealed record FieldContext(
    string Section,
    string Key,
    string Label,
    JsonNode? Value,
    Type Type,
    string? Unit,
    JsonNode? Default,
    Action<JsonNode?> Change )
{
    /// <summary>The name of the setting's main control: the section and the key.</summary>
    internal string Name => FieldNames.Of( Section, Key );
}

/// <summary>
/// A setting's control as the page keeps it: the control the row shows, the element inside it that takes the focus and the search
/// highlight, how it takes a value the document now holds, and how it describes the default for the reset tooltip.
/// </summary>
/// <param name="View">The control the row shows, at the end of the row.</param>
/// <param name="Primary">The focusable element; it gets the setting's name unless it already has one.</param>
/// <param name="Show">Takes the value the document holds, after a reset or a reload; none when the built-in controls handle it.</param>
/// <param name="Describe">The default as the control shows it; none for the built-in description.</param>
/// <param name="Below">A full-width control under the row, in the same card.</param>
internal sealed record FieldParts(
    Control View,
    Control Primary,
    Action<JsonNode?>? Show = null,
    Func<JsonNode?, string>? Describe = null,
    Control? Below = null,
    string? Description = null );
