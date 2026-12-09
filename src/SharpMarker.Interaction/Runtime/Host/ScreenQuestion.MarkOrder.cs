using System.Collections.Immutable;
using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Menus;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

public sealed partial class ScreenQuestion
{
    private const float BadgeMenuWidth = 246;

    private bool CanNumberSelection => CanTargetMark && _owner.State.Primary is not null;

    internal Outcome SetMarkNumber( object? value )
    {
        if ( !CanNumberSelection || _owner.State.Primary is not { } id || MarkNumbers( ) is not { } marks )
        {
            return Outcome.Consumed;
        }

        var current = NumberOf( marks.Marks, id );
        if ( current == 0 )
        {
            return Outcome.Consumed;
        }

        if ( value is null )
        {
            var anchor = MarkEditorAnchor( id );
            var rows = NumberRows( marks.Marks.Count, current );
            var menu = new ContextMenuSurface( _owner.Panels, new( anchor.Left, anchor.Bottom ), title: _owner.UiText.Capture.MarkNumber,
                custom: new( rows, [], BadgeMenuWidth ) );

            return _owner.Chrome.OpenContextSurface( menu );
        }

        if ( value is int number && number >= 1 && number <= marks.Marks.Count && number != current )
        {
            var scene = _owner.State.Scene;
            var order = MoveMark( marks, id, number );

            return _owner.Publisher.CommitScene( scene with { QuestionMarkOrder = order }, _owner.UiText.Capture.MarkNumber );
        }

        return Outcome.Consumed;
    }

    private static int NumberOf( List<VisibleCaptureMark> marks, ShapeId id )
    {
        foreach ( var mark in marks )
        {
            if ( mark.Shape.Id == id )
            {
                return mark.Number;
            }
        }

        return 0;
    }

    private static ImmutableArray<ShapeId> MoveMark( QuestionMarksVisual marks, ShapeId id, int number )
    {
        var numbered = marks.Marks.Select( static mark => mark.Shape.Id ).ToList( );
        var slots = numbered.ToHashSet( );
        numbered.Remove( id );
        numbered.Insert( number - 1, id );

        // Keep slots for erased or clipped marks. Returning them to the crop keeps the user's earlier ordering.
        var order = marks.DrawingOrder.ToBuilder( );
        var next = 0;
        for ( var index = 0; index < order.Count; index++ )
        {
            if ( slots.Contains( order[index] ) )
            {
                order[index] = numbered[next++];
            }
        }

        return order.ToImmutable( );
    }

    private Outcome OpenBadgeMenu( ShapeId id, Point2 at )
    {
        var marks = MarkNumbers( );
        if ( marks is null )
        {
            return Outcome.Consumed;
        }

        _owner.Publisher.Select( [id], id );
        var text = _owner.UiText.Capture;
        var current = NumberOf( marks.Marks, id );
        MenuEntry[] rows =
        [
            new( text.AddMarkNote, CommandNames.QuestionMarkNote ),
            new( text.MakeMarkFirst, CommandNames.QuestionMakeMarkFirst, Value: 1 ),
            new( text.MarkNumber, Pane: QuestionNames.NumberMenu ),
        ];
        var menu = new ContextMenuSurface( _owner.Panels, at, title: text.QuestionCaption,
            custom: new( rows, NumberRows( marks.Marks.Count, current ), BadgeMenuWidth ) );

        return _owner.Chrome.OpenContextSurface( menu );
    }

    private static MenuEntry[] NumberRows( int count, int current )
    {
        var rows = new MenuEntry[count];
        for ( var index = 0; index < rows.Length; index++ )
        {
            var number = index + 1;
            rows[index] = new( number.ToString( CultureInfo.InvariantCulture ), CommandNames.QuestionSetMarkNumber, Value: number )
            {
                Selected = number == current
            };
        }

        return rows;
    }
}
