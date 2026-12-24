using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Widgets;
using ProtocolNames = SharpMarker.Interaction.Names.ProtocolNames;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Chrome;

internal sealed partial class ToolbarSurface
{
    internal const string SlotMenuPrefix = "slot:";

    private const int FirstSlot = 1;

    private const float SaveStyleTextWidthPixels = 112;

    private const float SaveStyleIconWidthPixels = 124;

    protected override Outcome SecondaryPress( WidgetBox box )
    {
        if ( App.ChromeShrinksToolbar )
        {
            return Outcome.Consumed;
        }

        if ( box.Widget.Look == WidgetLook.PresetSlot )
        {
            return App.OpenToolbarMenu( SlotMenuPrefix + box.Widget.Label, Shown( box.Bounds ) );
        }

        if ( box.Widget.Id == WidgetIds.SaveStyle )
        {
            return App.OpenToolbarMenu( TokenNames.Presets, Shown( box.Bounds ) );
        }

        if ( box.Widget is Swatch )
        {
            return base.SecondaryPress( box );
        }

        var command = box.Widget switch
        {
            Button button => button.Command,
            Toggle toggle => toggle.Command,
            _ => null
        };
        if ( command == WidgetCommands.ToolbarShapes )
        {
            command = CommandNames.EnterPolygonMode;
        }

        var pane = ChromeMenuNames.Toolbar;
        if ( command is not null && App.Commands.All.Any( item => item.Name == command ) )
        {
            pane = ChromeMenuNames.Item + command;
        }

        return App.OpenChromeMenu( pane, Shown( box.Bounds ) );
    }

    /// <summary>The slots, or one button that says what they are for until the first of them holds a style.</summary>
    private IEnumerable<Widget> PresetButtons( ) => App.PresetSlots.All( slot => slot is null ) ? [SaveStyleButton( )] : SlotButtons( );

    /// <summary>Flat like the buttons beside it, with an icon before its words when the toolbar shows icons.</summary>
    private Button SaveStyleButton( )
    {
        var icons = App.ShownToolbar.UseIcons;

        return new( WidgetIds.SaveStyle, PresetSlotCommands.Save( FirstSlot ) )
        {
            Label = App.UiText.Popup.SaveThisStyle,
            Look = icons ? WidgetLook.IconLabel : WidgetLook.Default,
            IconKey = icons ? ProtocolNames.MenuInsert : null,
            Hint = PresetSlotLabels.Hint( App.Commands, FirstSlot, null, App.UiText )
        };
    }

    private static float SaveStyleWidth( Widget button ) => button.IconKey is null ? SaveStyleTextWidthPixels : SaveStyleIconWidthPixels;

    private static bool IsPresetButton( Widget item ) => item.Look == WidgetLook.PresetSlot || item.Id == WidgetIds.SaveStyle;

    private IEnumerable<Widget> SlotButtons( )
    {
        for ( var index = 0; index < App.PresetSlots.Length; index++ )
        {
            var number = index + 1;
            var slot = App.PresetSlots[index];
            var command = slot is null ? PresetSlotCommands.Save( number ) : PresetSlotCommands.Apply( number );
            var active = PresetSlotSettings.Matches( slot, App.Session.Tools, App.StickyNoteArmed,
                App.Config.Drawing.RecognitionSensitivity, App.Eraser, App.NextNoteColor );

            yield return new Toggle( SlotMenuPrefix + number.ToString( CultureInfo.InvariantCulture ), command, active )
            {
                Label = number.ToString( CultureInfo.InvariantCulture ),
                Look = WidgetLook.PresetSlot,
                IconKey = slot is null ? null : MenuEntries.ToolIcon( slot.Tool ),
                Color = slot?.Style.Stroke,
                Hint = PresetSlotLabels.Hint( App.Commands, number, slot, App.UiText )
            };
        }
    }
}
