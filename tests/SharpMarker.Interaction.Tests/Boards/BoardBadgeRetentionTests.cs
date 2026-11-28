using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class BoardBadgeRetentionTests
{
    [Theory]
    [InlineData( "status" )]
    [InlineData( "toggle" )]
    [InlineData( "space" )]
    public void AnOmittedBadgeDoesNotKeepTheReplacedDocumentOrItsGeometryAlive( string omission )
    {
        var (scenario, document, geometry) = ReplaceSessionWhileOmitted( omission );
        GC.Collect( );
        GC.WaitForPendingFinalizers( );
        GC.Collect( );
        Assert.False( document.IsAlive );
        Assert.False( geometry.IsAlive );
        GC.KeepAlive( scenario );
    }

    [MethodImpl( MethodImplOptions.NoInlining )]
    private static (Scenario Scenario, WeakReference Document, WeakReference Geometry) ReplaceSessionWhileOmitted( string omission )
    {
        var session = Session.Create( );
        var stroke = new StrokeShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 0, 0 ), 0 ),
            Style = session.Tools.StyleFor( Tool.Pen ),
            Points =
            [
                .. Enumerable
                    .Range( 0, 20_000 )
                    .Select( i => new Point2( i % 1000, 100 + i % 100 ) )
            ]
        };

        session = session with { Document = session.Document with { Scenes = [session.Document.Active with { Shapes = [stroke] }] } };
        var config = new AppConfig { Overlay = new( ) { ShowStatusBar = false }, Session = new( ) { Save = false } };
        var s = Scenario.Start( config, session );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "board-badge" );
        var document = new WeakReference( s.Session.Document );
        var geometry = new WeakReference( ImmutableCollectionsMarshal.AsArray( stroke.Points )! );
        if ( omission == "space" )
        {
            s.App.ResizeViewport( new( 40, 40 ) );
        }
        else
        {
            s.Command( omission == "status" ? "toggle_status_bar" : "toggle_floating_badge" );
        }

        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "board-badge" );
        var operation = s.App.State.Operations.Admit( OperationSlot.SessionFile, UiText.English.Operations );
        Assert.True( operation.Accepted );
        s.Complete( operation.Id, OperationCompletion.Of( new SessionFileResolved( Session.Create( "Replacement" ), true, true, "Opened" ) ) );
        s.App.Build( );
        s.Effects.Clear( );

        return (s, document, geometry);
    }
}
