using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Boards;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Pickers;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using DomainTokens = global::SharpMarker.Domain;
using ProtocolNames = SharpMarker.Interaction.Names.ProtocolNames;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Commands;

internal sealed partial class ToolbarCommands
{
    private readonly InteractionRuntime _owner;

    internal ToolbarCommands( InteractionRuntime owner ) => _owner = owner;

    private AppState State => _owner.State;

    private InputRouter Router => _owner.Router;

    private CommandCatalog Commands => _owner.Commands;

    /// <summary>Shows a size while a slider moves and saves nothing, as a drag would otherwise write the file at every step.</summary>
    internal void PreviewToolbarSize( float scale )
    {
        State.Toolbar = State.Toolbar with { Scale = ToolbarScaleLimits.Nearest( scale ) };
        _owner.Toolbar.Refresh( );
    }

    internal Outcome KeepToolbarSize( ) => ConfigureToolbar( State.Toolbar );

    /// <summary>
    /// A toolbar not shown at start is hidden at every showing, whatever the last one left, so its key shows it for that showing only.
    /// </summary>
    internal void ApplyShowAtStart( )
    {
        if ( !State.Toolbar.ShowAtStart )
        {
            State.Toolbar = State.Toolbar with { Visible = false };
        }
    }

    /// <summary>Takes a size from the wheel and says it, as nothing else on screen shows the number. At a limit nothing changes.</summary>
    internal Outcome ResizeToolbar( float scale )
    {
        var size = ToolbarScaleLimits.Nearest( scale );
        if ( size == State.Toolbar.Scale )
        {
            return Outcome.Consumed;
        }

        State.Notices.Tell( _owner.UiText.RuntimeNotices.ToolbarSize( SizeSteps.Percent( size ) ) );

        return ConfigureToolbar( State.Toolbar with { Scale = size } );
    }

    internal Outcome ConfigureToolbar( ToolbarConfig config )
    {
        RestoreToolbar( config );

        return Outcome.With( new SaveToolbar( State.Toolbar ) );
    }

    internal void RestoreToolbar( ToolbarConfig config )
    {
        State.Toolbar = config.Normalize( );
        _owner.Toolbar.Refresh( );
    }

    /// <summary>
    /// A cancelled drag puts the toolbar back where the drag took it from. A drag moves only the position, so only the position comes back
    /// from <paramref name="grabbed"/>: a hide or a new size chosen while the grip was held stays.
    /// </summary>
    internal void RestorePosition( ToolbarConfig grabbed )
    {
        State.Toolbar = State.Toolbar with { PositionX = grabbed.PositionX, PositionY = grabbed.PositionY };
        _owner.Toolbar.RetainPosition( );
    }

    internal Outcome MoveToolbar( Vector2 delta, Rect2 bounds )
    {
        var size = State.Viewport.Size;
        State.Toolbar = State.Toolbar with
        {
            PositionX = Math.Clamp( State.Toolbar.PositionX + delta.X / MathF.Max( 1, size.Width - bounds.Width ), 0, 1 ),
            PositionY = Math.Clamp( State.Toolbar.PositionY + delta.Y / MathF.Max( 1, size.Height - bounds.Height ), 0, 1 )
        };

        _owner.Toolbar.RetainPosition( );

        return Outcome.Consumed;
    }

    internal Outcome ActivateToolbar( string command, Rect2? anchor = null, StyleTarget? styleTarget = null )
    {
        if ( string.IsNullOrEmpty( command ) )
        {
            return Outcome.Consumed;
        }

        if ( command.StartsWith( ProtocolNames.PropertyChoice, StringComparison.Ordinal ) )
        {
            var parts = command.Split( ':', 3 );
            var edit = _owner.Styles.BeginStyleEdit( styleTarget );
            edit?.Preview( parts[1], new PropertyValue.Choice( parts[2] ) );

            return edit?.Commit( ) ?? Outcome.Consumed;
        }

        if ( command == LocalNames.ToolbarPin )
        {
            return ConfigureToolbar( State.Toolbar with { Pinned = !State.Toolbar.Pinned } );
        }

        if ( command == ProtocolNames.ToolbarLayout )
        {
            return ConfigureToolbar( State.Toolbar with { Layout = ( ToolbarLayout ) ((( int ) State.Toolbar.Layout + 1) % 3) } );
        }

        if ( command == CommandNames.OpenFontPicker )
        {
            return _owner.Chrome.TogglePanel( TokenNames.Fonts, anchor );
        }

        if ( PickedProperty( command ) is { } property )
        {
            return OpenColorPicker( property, anchor );
        }

        if ( command == ProtocolNames.ToolbarPenFeel )
        {
            return _owner.OpenPenFeel( anchor );
        }

        if ( command == LocalNames.ToolbarStickyNote )
        {
            // The Text tool's checkbox switches between plain text and notes; either way the Text tool stays.
            return _owner.Execute( State.StickyNoteArmed ? CommandNames.EnterTextMode : CommandNames.EnterStickyNoteMode, slow: true );
        }

        if ( command == LocalNames.ToolbarFill )
        {
            return ToggleFill( announce: false );
        }

        if ( command.StartsWith( StyleCommands.NoteColorPrefix, StringComparison.Ordinal ) )
        {
            // Recolours the note being typed instead of finishing it first.
            return _owner.Execute( command, slow: true );
        }

        var before = _owner.Text.FinishText( true, false );
        if ( command == ProtocolNames.ToolbarOverflow )
        {
            return before.Combine( _owner.Chrome.TogglePanel( "menu" ) );
        }

        // A run from the toolbar is the long way, which counts towards a tip for its key.
        return before.Combine( _owner.Execute( command, anchor: new( State.Viewport.Size.Width / 2, State.Viewport.Size.Height / 2 ), slow: true ) );
    }

    internal Outcome PreviewColor( Rgba color )
    {
        var edit = _owner.Styles.BeginStyleEdit( );
        edit?.Preview( WidgetIds.Stroke, new PropertyValue.Color( color ) );

        return edit?.Commit( ) ?? Outcome.Consumed;
    }

    /// <summary>Fills the selection or the next drawing with a colour, as Shift+click on a quick colour does.</summary>
    internal Outcome ApplyFill( Rgba color )
    {
        var edit = _owner.Styles.BeginStyleEdit( );
        edit?.Preview( WidgetIds.Fill, new PropertyValue.Color( color ) );

        return edit?.Commit( ) ?? Outcome.Consumed;
    }

    internal Outcome BeginEyedropper( ) => State.Surfaces.Contains( new( SurfaceNames.Picker ) ) ? StartEyedropper( alone: false ) : Outcome.Consumed;

    /// <summary>
    /// Picks a colour from the screen without the picker, as wayscriber's I does. The next click samples the screen, and the colour
    /// applies as a toolbar swatch's would: to the selection or the next drawing. While typing, I types the letter; the picker's
    /// eyedropper serves the text being typed.
    /// </summary>
    internal Outcome PickScreenColor( )
    {
        if ( _owner.Text.Active is null && State.Selection.IsEmpty && State.Session.Tools.CurrentTool == Tool.Select )
        {
            State.Notices.Tell( _owner.UiText.ToolbarNotices.SelectADrawingFirst );

            return Outcome.Consumed;
        }

        return StartEyedropper( alone: true );
    }

    private Outcome StartEyedropper( bool alone )
    {
        State.Surfaces.Remove( PageTransitionSurface.SurfaceId );
        if ( State.Surfaces.Contains( new( SurfaceNames.Eyedropper ) ) )
        {
            return Outcome.Consumed;
        }

        var admission = State.Operations.Admit( OperationSlot.ColorSample, _owner.UiText.Operations );
        if ( !admission.Accepted )
        {
            return Outcome.Consumed;
        }

        State.Surfaces.Push( new EyedropperSurface( _owner.Operations, admission.Id, alone ) );

        return Outcome.With( new SetCursor( "crosshair" ) );
    }

    /// <summary>The style property a colour button opens the picker on: the outline, the fill, or a note's background.</summary>
    private static string? PickedProperty( string command ) => command switch
    {
        ProtocolNames.ToolbarPicker => TokenNames.Stroke,
        WidgetCommands.ToolbarFillColor => TokenNames.Fill,
        WidgetCommands.ToolbarNoteColor => TokenNames.Background,
        _ => null
    };

    internal Outcome OpenColorPicker( string property = "stroke", Rect2? anchor = null, StyleTarget? styleTarget = null )
    {
        if ( State.Surfaces.Contains( new( SurfaceNames.Picker ) ) )
        {
            return Outcome.Consumed;
        }

        if ( property == TokenNames.Background && _owner.Text.Active is null && State.Selection.IsEmpty )
        {
            State.Surfaces.Push( new ColorPickerSurface( _owner.Picker, NextNoteColorEdit( ), State.NextNoteColor, anchor ) );

            return Outcome.Consumed;
        }

        var edit = _owner.Styles.BeginStyleEdit( styleTarget );
        if ( edit is null )
        {
            return Outcome.Consumed;
        }

        var primary = State.Scene.Shapes.FirstOrDefault( shape => shape.Id == State.Primary );
        var target = edit.Target == StyleTarget.Selection ? primary : _owner.Text.Active?.Snapshot ?? primary;
        var style = target?.Style ?? State.Session.Tools.StyleFor( State.Session.Tools.CurrentTool );
        var color = property switch
        {
            TokenNames.Fill => style.Fill ?? style.Stroke,
            TokenNames.Background => CurrentColor( target, property ) ?? State.NextNoteColor,
            _ => style.Stroke
        };

        var colorEdit = property == TokenNames.Background ? NoteBackgroundEdit( edit ) : ColorEdit.For( edit, property );
        colorEdit = colorEdit with { Caption = PickerCaption( property ) };
        State.Surfaces.Push( new ColorPickerSurface( _owner.Picker, colorEdit, color, anchor ) );

        return Outcome.Consumed;
    }

    /// <summary>
    /// With no note to recolour, the picker chooses the next note's colour. It previews apart from the colour in use, so a revert leaves
    /// nothing behind, and stays runtime-only as a note colour's does.
    /// </summary>
    private ColorEdit NextNoteColorEdit( )
    {
        void Preview( Rgba color ) => State.PreviewNoteColor = color;

        Outcome Keep( )
        {
            State.NextNoteColor = State.PreviewNoteColor ?? State.NextNoteColor;
            State.PreviewNoteColor = null;

            return Outcome.Consumed;
        }

        void Revert( ) => State.PreviewNoteColor = null;

        return new( Preview, Keep, Revert ) { Caption = static text => text.NoteColor };
    }

    /// <summary>
    /// A note recoloured with the picker also colours the next note, as choosing one of the note colours does. A colour no selected note
    /// took, as when the note is locked, is not remembered.
    /// </summary>
    private ColorEdit NoteBackgroundEdit( StyleEditSession edit )
    {
        Rgba? accepted = null;

        void Preview( Rgba color ) => accepted = edit.Preview( TokenNames.Background, new PropertyValue.Color( color ) ) ? color : null;

        Outcome Commit( )
        {
            if ( accepted is { } color )
            {
                State.NextNoteColor = color;
            }

            return edit.Commit( );
        }

        return new( Preview, Commit, edit.Cancel );
    }

    /// <summary>
    /// Opens the picker on one swatch of the chosen palette, under the swatch. The swatch follows the picker live; Done keeps the
    /// colour and saves the style library, and Revert or Escape puts the old colour back. On one of the eight keyed slots, Default loads
    /// the colour Wayscriber ships for it, which Done then keeps like any other.
    /// </summary>
    internal Outcome RecolorSwatch( int index, Rect2 anchor )
    {
        var chosen = State.StyleLibrary.ChosenPalette;
        if ( State.Surfaces.Contains( new( SurfaceNames.Picker ) ) || index < 0 || index >= State.StyleLibrary.Palettes[chosen].Colors.Length )
        {
            return Outcome.Consumed;
        }

        var before = State.StyleLibrary.Palettes;
        var old = before[chosen]
            .Colors[index];

        void Set( Rgba color ) => State.StyleLibrary.Recolor( chosen, index, color );

        Outcome Keep( )
        {
            var color = State
                .StyleLibrary.Palettes[chosen]
                .Colors[index];

            if ( color == old )
            {
                return Outcome.Consumed;
            }

            if ( !_owner.StyleLibraryAvailable )
            {
                State.Notices.Tell( _owner.UiText.ToolbarNotices.StyleLibraryPersistenceIsNotAvailableYet );

                return Outcome.Consumed;
            }

            State.Notices.Tell( _owner.UiText.ToolbarNotices.SwatchIsNow( (index + 1), color.ToHex( ) ) );

            return Outcome.With( State.StyleLibrary.Save( ) );
        }

        var key = index < QuickColorKeys.Commands.Length ? Commands.ShownKeys( Commands.Get( QuickColorKeys.Commands[index] ).Id ) : "";
        var edit = new ColorEdit( Set, Keep, ( ) => State.StyleLibrary.Restore( before ) )
        {
            Default = QuickColorSlots.ShippedColor( index ),
            Caption = text => text.QuickColor( index + 1, key )
        };
        State.Surfaces.Push( new ColorPickerSurface( _owner.Picker, edit, old, anchor ) );

        return Outcome.Consumed;
    }

    private Rgba? CurrentColor( Shape? shape, string property ) => shape is null
        ? null
        : (State
            .Kinds.For( shape )
            .Properties( shape )
            .Fields.FirstOrDefault( field => field.Id.Value == property )
            ?.Value as PropertyValue.Color)?.Value;
}

public sealed record SaveToolbar( ToolbarConfig Config ) : Effect;

file static class LocalNames
{
    internal const string ToolbarFill = "toolbar.fill";

    internal const string ToolbarPin = "toolbar.pin";

    internal const string ToolbarStickyNote = "toolbar.sticky-note";
}
