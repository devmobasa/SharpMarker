using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Operations;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ResultValidityBudgetTests
{
    [Theory]
    [InlineData( "clear" )]
    [InlineData( "chrome" )]
    [InlineData( "frozen" )]
    [InlineData( "image" )]
    [InlineData( "live-board" )]
    [InlineData( "live-image" )]
    [InlineData( "preset" )]
    public void UnchangedResultValidityChecksAllocateNothing( string kind )
    {
        var s = Result( kind );
        var toast = Assert.Single( s.App.State.Surfaces.Items.OfType<NoticeToastSurface>( ) );
        var valid = true;
        for ( var index = 0; index < 100; index++ )
        {
            valid &= toast.Stands;
        }

        var before = GC.GetAllocatedBytesForCurrentThread( );
        for ( var index = 0; index < 1000; index++ )
        {
            valid &= toast.Stands;
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread( ) - before;
        Assert.True( valid );
        Assert.Equal( 0, allocated );
    }

    private static Scenario Result( string kind )
    {
        var s = ResultButtonTests.Draw( Scenario.StartCanvas( ) );
        if ( kind == "clear" )
        {
            return s.Command( CommandNames.ClearCanvas );
        }

        if ( kind == "preset" )
        {
            return s
                .Command( PresetSlotCommands.Save( 1 ) )
                .Command( CommandNames.EnterRectangleMode )
                .Command( PresetSlotCommands.Save( 1 ) );
        }

        if ( kind == "chrome" )
        {
            return Scenario.Start( ).Command( CommandNames.ToggleToolbar );
        }

        var asset = new AssetId( new string( 'a', 64 ) );
        if ( kind is "live-board" or "live-image" )
        {
            return LiveDesktopResult( kind, asset );
        }

        if ( kind == "frozen" )
        {
            s.Command( CommandNames.ToggleFreeze );
            var capture = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
            s.Complete( capture, new FrozenCaptured( s.Scene.Id, new( asset, true ), new byte[] { 1 } ) );

            return s;
        }

        var session = Session.Create( );
        var shapes = Enumerable.Range( 0, 1000 )
            .Select( _ => new ImageShape
            {
                Id = ShapeId.New( ),
                Placement = default,
                Asset = asset,
                Size = new( 10, 10 ),
                Style = session.Tools.StyleFor( Tool.Image )
            } )
            .Cast<Shape>( )
            .ToImmutableArray( );
        var scene = session.Document.Active with { Shapes = shapes };
        var document = session.Document with
        {
            Scenes = [scene],
            Assets = session.Document.Assets.Add( asset, new( asset, "image/png", 1, 1, 200 ) )
        };
        s = Scenario.StartCanvas( session: session with { Document = document } );
        Assert.True( s.App.State.Admits( s.Session ) );
        var admitted = s.App.State.Operations.Admit( OperationSlot.Export, UiText.English.Operations );
        var request = new ExportCanvas( admitted.Id, s.Session, s.Scene.Id, false, false );
        s.Complete( request, request.Fail( new MissingImageNotice( scene.Id, asset, shapes[^1].Id ) ) );

        return s;
    }

    private static Scenario LiveDesktopResult( string kind, AssetId asset )
    {
        var session = Session.Create( start: BoardId.Whiteboard );
        var page = session.Document.Active;
        if ( kind == "live-image" )
        {
            page = page with { Background = new ImageBackground( asset ) { Frame = new( 0, 0, 10, 10 ) } };
        }

        var document = session.Document with
        {
            Scenes = session.Document.Scenes.SetItem( session.Document.Scenes.IndexOf( session.Document.Active ), page ),
            Assets = session.Document.Assets.Add( asset, new( asset, "image/png", 1, 1, 200 ) )
        };

        return Scenario
            .StartCanvas( session: session with { Document = document } )
            .Command( CommandNames.CopyTextFromScreen );
    }
}
