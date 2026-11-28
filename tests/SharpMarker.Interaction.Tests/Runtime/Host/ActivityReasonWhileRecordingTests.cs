using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// A recording hides the chrome, so no notice is told while it runs; an operation that fails meanwhile still keeps the reason it was
/// refused for in its activity row, to be read once the recording ends.
/// </summary>
public sealed class ActivityReasonWhileRecordingTests
{
    [Fact]
    public void APasteRefusedWhileRecordingKeepsItsReason( )
    {
        var s = Recording( );
        var paste = s.App.State.Operations.Admit( OperationSlot.ShapeClipboard, UiText.English.Operations );
        s.Complete( paste.Id, OperationCompletion.Of<ShapeClipboardResult>( new PastedShapes( SceneId.New( ), [Note( s )], [], "objects" ) ) );

        var entry = s.App.State.Operations.History[0];
        Assert.Equal( ActivityState.Failed, entry.State );
        Assert.Equal( "Paste canceled because the page changed", entry.Reason );
        Assert.Null( s.App.State.Notices.Text );
    }

    [Fact]
    public void APastedImageOverTheStorageBudgetWhileRecordingKeepsItsReason( )
    {
        var s = Recording( );
        var asset = new AssetInfo( new( new string( 'b', 64 ) ), "image/png", 10, 10, long.MaxValue / 4 );
        var image = new ImageShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = s.Session.Tools.StyleFor( Tool.Image ),
            Size = new( 10, 10 ),
            Asset = asset.Id
        };

        var pasted = new PastedShapes( s.Scene.Id, [image], [new( asset, new byte[] { 1 } )], "image" );
        var paste = s.App.State.Operations.Admit( OperationSlot.ShapeClipboard, UiText.English.Operations );
        s.Complete( paste.Id, OperationCompletion.Of<ShapeClipboardResult>( pasted ) );

        var entry = s.App.State.Operations.History[0];
        Assert.Equal( ActivityState.Failed, entry.State );
        Assert.Equal( "Image storage budget is full; delete unneeded pages or start a new session", entry.Reason );
        Assert.Empty( s.Scene.Shapes );
    }

    private static Shape Note( Scenario s ) => new RectangleShape
    {
        Id = ShapeId.New( ),
        Placement = new( new( 300, 300 ), 0 ),
        Style = s.Session.Tools.StyleFor( Tool.Rectangle ),
        Size = new( 40, 30 )
    };

    /// <summary>A recording under way: its first frame has arrived and the chrome is hidden.</summary>
    private static Scenario Recording( )
    {
        var s = Scenario
            .StartCanvas( )
            .Command( CommandNames.RecordScreen );

        var start = s
            .App.Build( )
            .Last( node => node.Payload is WidgetVisual { Label: "Start" } )
            .Bounds.Center;

        s.Press( start.X, start.Y )
            .Release( );

        s.Complete( Assert.Single( s.Effects.OfType<StartScreenRecording>( ) ), new RecordingBegun( ) );
        Assert.Equal( ChromeMode.Recording, s.App.State.ChromeMode );

        return s;
    }
}
