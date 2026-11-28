using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;

namespace SharpMarker.Interaction.Pickers;

internal sealed partial class ShortcutCaptureSurface
{
    /// <summary>
    /// Scroll the keys around the chosen chip and keep Add at the right. Every displayed chip has its original index, so a click still
    /// replaces that key after scrolling. A single long chip is bounded by the row; the common pill painter ellipsizes its label.
    /// </summary>
    private ImmutableArray<(int Index, Rect2 Bounds, string Label)> Chips( Rect2 card )
    {
        var row = Row( card, 1 );
        var addWidth = MathF.Min( ChipWidth( app.UiText.Shortcuts.AddHint ), row.Width / 2 );
        var add = new Rect2( row.Right - addWidth, row.Top + 1, row.Right, row.Bottom - 1 );
        var available = MathF.Max( 0, add.Left - ChipGap - row.Left );
        var chords = Chords;
        var chips = ImmutableArray.CreateBuilder<(int, Rect2, string)>( );
        var first = FirstVisibleChip( chords, available );
        var left = row.Left;
        for ( var index = first; index < chords.Length; index++ )
        {
            var label = ChipLabel( chords[index] );
            var width = MathF.Min( ChipWidth( label ), available );
            if ( left + width > add.Left - ChipGap )
            {
                break;
            }

            chips.Add( (index, new( left, row.Top + 1, left + width, row.Bottom - 1 ), label) );
            left += width + ChipGap;
        }

        chips.Add( (chords.Length, add, app.UiText.Shortcuts.AddHint) );

        return chips.ToImmutable( );
    }

    private int FirstVisibleChip( ImmutableArray<ParsedChord> chords, float available )
    {
        if ( chords.IsEmpty )
        {
            return 0;
        }

        var first = Math.Min( Choice, chords.Length - 1 );
        var used = MathF.Min( ChipWidth( ChipLabel( chords[first] ) ), available );
        while ( first > 0 )
        {
            var previous = MathF.Min( ChipWidth( ChipLabel( chords[first - 1] ) ), available ) + ChipGap;
            if ( used + previous > available )
            {
                break;
            }

            used += previous;
            first--;
        }

        return first;
    }

    private string ChipLabel( ParsedChord chord )
    {
        var defaults = command.Specification.DefaultBindings;
        var isDefault = defaults.Any( text => KeyChordParser.TryParse( text, out var parsed, out _ ) && parsed.Chord == chord.Chord );

        return app.UiText.CommandPanel.ShortcutChip( chord.Display, !isDefault );
    }

    private float ChipWidth( string label )
    {
        var layout = app.TextLayout.Layout( label, ChipFont, null, app.UiText.Language );

        return MathF.Ceiling( layout.Size.Width ) + ChipPadding;
    }
}
