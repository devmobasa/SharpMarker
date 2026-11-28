using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>The place a paste was asked from belongs to that paste: one that fails leaves nothing for the objects that arrive after it.</summary>
public sealed class PasteAnchorTests
{
    [Fact]
    public void ObjectsArrivingAfterAFailedPasteLandAtTheMiddleOfTheView( )
    {
        var s = Scenario
            .StartCanvas( )
            .Move( 100, 100 )
            .Command( CommandNames.PasteShapes );

        var failed = Assert.Single( s.Effects.OfType<ReadPaste>( ) );
        s.Complete( failed.Operation, OperationCompletion<ShapeClipboardResult>.Failed( "Nothing to paste" ) );

        var shape = new RectangleShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Size = new( 100, 50 ),
            Style = s.Session.Tools.StyleFor( Tool.Rectangle )
        };

        var arrival = s.App.State.Operations.Admit( OperationSlot.ShapeClipboard, UiText.English.Operations );
        s.Complete( arrival.Id, OperationCompletion.Of<ShapeClipboardResult>( new PastedShapes( s.Scene.Id, [shape], [], "objects" ) ) );

        var bounds = s.App.State.Kinds.WorldBounds( Assert.Single( s.Scene.Shapes ), s.App.State.ShapeContext );
        Assert.Equal( new Point2( 400, 300 ), bounds.Center );
    }
}
