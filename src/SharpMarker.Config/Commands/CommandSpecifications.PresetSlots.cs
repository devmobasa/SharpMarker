using System.Globalization;

namespace SharpMarker.Config;

public static partial class CommandSpecifications
{
    private static IEnumerable<CommandSpecification> PresetSlotSpecifications( )
    {
        for ( var number = 1; number <= PresetSlotCommands.Count; number++ )
        {
            var digit = number.ToString( CultureInfo.InvariantCulture );
            yield return SlotSpecification( PresetSlotCommands.Apply( number ), "Apply preset " + digit, digit );
            yield return SlotSpecification( PresetSlotCommands.Save( number ), "Save preset " + digit, "Shift+" + digit );
            yield return SlotSpecification( PresetSlotCommands.Clear( number ), "Clear preset " + digit, "Ctrl+" + digit );
        }
    }

    private static CommandSpecification SlotSpecification( string name, string label, string binding ) =>
        new( new( name ), name, label, CommandGroups.Style, "numbered tool slot snapshot", [binding],
            CommandVisibility.Palette | CommandVisibility.Help );
}
