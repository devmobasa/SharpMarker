using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

internal sealed class PickerContext
{
    internal UiText UiText => _owner.UiText;

    private readonly InteractionRuntime _owner;

    internal PickerContext( InteractionRuntime owner ) => _owner = owner;

    internal Size2 Size => _owner.State.Viewport.Size;

    internal float ToolbarScale => _owner.State.Toolbar.Scale;

    internal Rect2? Anchor( Rect2? opener ) => _owner.PickerAnchor( opener );

    internal Rect2? Candidates => _owner.PickerCandidates;

    internal Rect2? EditedLine => _owner.PickerLine;

    internal Rect2 FreeArea => _owner.Widgets.FreeArea;

    internal ColorPalette ChosenPalette => _owner.State.StyleLibrary.Palettes[_owner.State.StyleLibrary.ChosenPalette];

    internal ImmutableArray<Rgba> Palette => ChosenPalette.Colors;

    internal string PaletteLabel( int slot ) => QuickColorLabels.Resolve( ChosenPalette, slot, UiText.Labels.QuickColors ) ?? Palette[slot].ToHex( );

    internal ImmutableArray<Rgba> RecentColors => _owner.State.Session.RecentColors;

    /// <summary>The page's board colour, which Make readable sets ink apart from; none on the live desktop or a picture page.</summary>
    internal Rgba? InkBoard => _owner.InkBoard;

    /// <summary>The board's name when ink of this colour is hard to see on it; null where it reads.</summary>
    internal string? HardToSeeOn( Rgba ink ) => _owner.HardToSeeOn( ink );

    internal Outcome BeginEyedropper( ) => _owner.ToolbarCommands.BeginEyedropper( );

    internal Outcome WriteClipboard( string text ) => _owner.WriteClipboardText( text );

    internal Outcome ReadClipboard( )
    {
        var admission = _owner.State.Operations.Admit( OperationSlot.ColorPaste, UiText.Operations );

        return admission.Accepted ? Outcome.With( new ColorClipboardRead( admission.Id ) ) : Outcome.Consumed;
    }

    internal Outcome Cancel( OperationSlot slot ) => _owner.CancelSlot( slot );

    internal void Close( SurfaceId id ) => _owner.State.Surfaces.Remove( id );

    /// <summary>Ends an operation the picker started without telling the App, as a picker that closed no longer wants its result.</summary>
    internal void Drop( OperationSlot slot ) => _owner.State.Operations.Cancel( slot );

    internal void RememberColor( Rgba color ) => _owner.Publisher.Publish( _owner.State.Session with
    {
        RecentColors =
        [
            .. new[] { color }
                .Concat( _owner.State.Session.RecentColors.Where( item => item != color ) )
                .Take( 9 )
        ]
    } );
}
