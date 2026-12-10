using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Menus;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Commands;

internal sealed partial class ToolbarCommands
{
    internal Outcome OpenToolbarMenu( string pane, Rect2 anchor, bool standalone = false )
    {
        var result = _owner.Text.FinishText( true, false );

        return result.Combine( _owner.Chrome.OpenContextSurface( new ToolbarPopupSurface( _owner.Widgets, pane, anchor, standalone ) ) );
    }

    internal Outcome OpenCanvasMenuPane( string pane ) =>
        _owner.Chrome.OpenContextSurface( new ContextMenuSurface( _owner.Panels, _owner.Held.Pointer, pane ) );

    internal Outcome ToolbarPreference( string command )
    {
        if ( ScreenQuestion.RefuseCommand( _owner ) is { } refusal )
        {
            return refusal;
        }

        if ( command.StartsWith( OverlayRowNames.PlacePrefix, StringComparison.Ordinal ) )
        {
            return Enum.TryParse<InputHudPosition>( command[OverlayRowNames.PlacePrefix.Length..], out var place ) && Enum.IsDefined( place )
                ? _owner.Chrome.PlaceInputHud( place, false )
                : Outcome.Ignored;
        }

        if ( command == PresetNoticeNames.Command )
        {
            State.StyleLibrary.PresetToasts = !State.StyleLibrary.PresetToasts;

            return _owner.RememberOverlay( OverlayPreference.ToolbarPresetToasts, State.StyleLibrary.PresetToasts );
        }

        if ( command == StatusBarNames.InteractiveCommand || command.StartsWith( StatusBarNames.ItemPrefix, StringComparison.Ordinal ) ||
             command.StartsWith( StatusBarNames.PositionPrefix, StringComparison.Ordinal ) )
        {
            return StatusBarPreference( command );
        }

        if ( command is StepSectionNames.Buttons or StepSectionNames.Delay or StepSectionNames.UndoLess or StepSectionNames.UndoMore or
             StepSectionNames.RedoLess or StepSectionNames.RedoMore )
        {
            return StepPreference( command );
        }

        var parts = command.Split( ':', 2 );
        var toolbar = State.Toolbar;
        if ( parts[0] == LocalNames.Pref )
        {
            return ConfigureToolbar( parts[1] switch
            {
                TokenNames.Pin => toolbar with { Pinned = !toolbar.Pinned },
                TokenNames.ShowAtStart => toolbar with { ShowAtStart = !toolbar.ShowAtStart },
                TokenNames.Fade => toolbar with { IdleFade = !toolbar.IdleFade },
                TokenNames.Remember => toolbar with { RememberState = !toolbar.RememberState },
                _ => toolbar
            } );
        }

        if ( parts[0] == LocalNames.Preset && Guid.TryParse( parts[1], out var preset ) )
        {
            return _owner.Execute( CommandNames.ChooseStylePreset, preset );
        }

        if ( parts[0] == TokenNames.Palette && int.TryParse( parts[1], out var palette ) && palette >= 0 && palette < State.StyleLibrary.Palettes.Length )
        {
            State.StyleLibrary.ChoosePalette( palette );
            State.Notices.Tell( _owner.UiText.ToolbarNotices.Palette( State.StyleLibrary.Palettes[palette].Name ) );

            return Outcome.Consumed;
        }

        if ( parts[0] == TokenNames.Session )
        {
            var session = State.Config.Session;
            State.Config = State.Config with
            {
                Session = parts[1] == LocalNames.Save ? session with { Save = !session.Save } : session with { RestoreOnStart = !session.RestoreOnStart }
            };

            return Outcome.With( new SaveConfiguration( State.Config ) { FailureButton = SettingsButton.Session } );
        }

        if ( ToolbarGridNames.IsGridAction( parts[0] ) )
        {
            return EditGrid( parts[0], parts[1] );
        }

        return CustomizeItem( parts[0], parts[1] );
    }

    /// <summary>
    /// Moves one toolbar item one place within its group or to a place a drag chose ("move" with "id@index"), or restores every item in
    /// every layout and the built-in order. The group is the union of the layouts' items, so an item the current layout lacks can be
    /// ordered too. A move saves the group's whole order, so the toolbar and the Customize list agree whatever the saved order held before.
    /// </summary>
    internal Outcome CustomizeItem( string action, string id )
    {
        var toolbar = State.Toolbar;
        if ( action == LocalNames.Restore )
        {
            return ConfigureToolbar( toolbar.WithAllItemsShown( ) with { ItemOrder = [] } );
        }

        var place = -1;
        if ( action == TokenNames.Move && id.LastIndexOf( '@' ) is var at and > 0 && int.TryParse( id.AsSpan( at + 1 ), out place ) )
        {
            id = id[..at];
        }

        var group = ToolbarCatalog
            .EveryLayoutGroups( toolbar )
            .Select( group => group
                .Names.Select( name => Commands.Get( name )
                    .Id.Value )
                .ToList( ) )
            .FirstOrDefault( ids => ids.Contains( id ) );

        var index = group?.IndexOf( id ) ?? -1;
        var target = action switch
        {
            TokenNames.Earlier => index - 1,
            LocalNames.Later => index + 1,
            TokenNames.Move => place,
            _ => -1
        };

        if ( target == index )
        {
            return Outcome.Consumed;
        }

        if ( group is null || target < 0 || target >= group.Count )
        {
            return Outcome.Consumed;
        }

        group.RemoveAt( index );
        group.Insert( target, id );

        return ConfigureToolbar( toolbar with { ItemOrder = [.. group, .. toolbar.ItemOrder.Where( item => !group.Contains( item ) )] } );
    }
}

/// <summary>Writes the authored configuration; a failed write offers <see cref="FailureButton" />, which opens Settings where it was changed.</summary>
/// <summary>A language chosen in the overlay, for the application to apply with the catalogues it owns.</summary>
public sealed record ChangeInterfaceLanguage( AppConfig Config ) : Effect;

public sealed record SaveConfiguration( AppConfig Config ) : Effect
{
    public SettingsButton FailureButton { get; init; } = SettingsButton.Settings;
}

file static class LocalNames
{
    internal const string Later = "later";

    internal const string Pref = "pref";

    internal const string Preset = "preset";

    internal const string Restore = "restore";

    internal const string Save = "save";
}
