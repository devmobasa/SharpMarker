using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>A paste belongs to the session it was started in, so every session file action is refused until it has ended.</summary>
public sealed class PasteSessionTests
{
    public static TheoryData<SessionFileAction> EveryAction { get; } = [.. Enum.GetValues<SessionFileAction>( )];

    [Theory]
    [MemberData( nameof( EveryAction ) )]
    public void EveryActionIsRefusedUntilThePasteIsOnThePage( SessionFileAction action )
    {
        var app = Start( );
        var paste = StartPaste( app );

        var refused = app.Sessions.Request( action, "Lecture" );

        Assert.Empty( refused.Effects );
        Assert.False( app.State.Operations.IsBusy( OperationSlot.SessionFile ) );
        Assert.Equal( UiText.English.SessionActions.FinishTheCurrentOperationFirst, app.State.Notices.Text );

        Deliver( app, paste );

        var pasted = Assert.Single( app.State.Scene.Shapes );
        var request = Assert.Single( app.Sessions.Request( action, "Lecture" ).Effects.OfType<SessionFileRequest>( ) );
        Assert.Equal( pasted.Id, Assert.Single( request.Snapshot.Document.Active.Shapes ).Id );
    }

    [Fact]
    public void AnActionStartsAfterThePasteFailed( )
    {
        var app = Start( );
        var paste = StartPaste( app );

        app.Handle( new Completed( 0, paste.Operation, OperationCompletion<ShapeClipboardResult>.Failed( "Nothing to paste" ) ) );

        AssertOpens( app );
    }

    [Fact]
    public void AnActionStartsAfterThePasteWasCancelled( )
    {
        var app = Start( );
        StartPaste( app );

        app.State.Operations.Cancel( OperationSlot.ShapeClipboard );

        AssertOpens( app );
    }

    [Fact]
    public void ASaveDuringAPasteStartsAndThePasteStillLands( )
    {
        var app = Start( );
        var paste = StartPaste( app );

        var effects = app.Execute( CommandNames.SaveSession ).Effects;

        Assert.Single( effects.OfType<SaveSession>( ) );
        Assert.True( app.State.Operations.IsBusy( OperationSlot.ShapeClipboard ) );

        Deliver( app, paste );

        Assert.Single( app.State.Scene.Shapes );
    }

    [Fact]
    public void ARemoteRequestIsRefusedWithTheSameReason( )
    {
        var app = StartRemote( );
        var command = app.Commands.Get( PaletteCommandNames.Session );
        app.Execute( CommandNames.PasteShapes );

        var refused = app.ExecuteExternalCommand( command, "Lecture", ExternalCommandOrigin.Cli );

        Assert.Equal( ExternalCommandError.Refused, refused.Error );
        Assert.Equal( UiText.English.SessionActions.FinishTheCurrentOperationFirst, refused.Reason );
        Assert.Empty( refused.Outcome.Effects );

        app.State.Operations.Cancel( OperationSlot.ShapeClipboard );
        var accepted = app.ExecuteExternalCommand( command, "Lecture", ExternalCommandOrigin.Cli );

        Assert.Null( accepted.Reason );
        Assert.Single( accepted.Outcome.Effects.OfType<SessionFileRequest>( ) );
    }

    [Theory]
    [InlineData( CommandNames.PasteShapes, "请先完成当前操作" )]
    [InlineData( CommandNames.ReplayTour, "请先选择“跳过导览”，再执行此操作。" )]
    public void ARemoteSanitizedCopyIsRefusedWithTheReasonInTheCallersLanguage( string running, string reason )
    {
        var app = StartRemote( );
        app.Execute( running );

        var refused = app.ExecuteExternalCommand( app.Commands.Get( CommandNames.SaveSanitizedCopy ), null, ExternalCommandOrigin.Cli,
            UiText.SimplifiedChinese );

        Assert.Equal( ExternalCommandError.Refused, refused.Error );
        Assert.Equal( reason, refused.Reason );
        Assert.Empty( refused.Outcome.Effects );
    }

    [Fact]
    public void ARefusedRemoteSanitizedCopyLeavesItsReasonOnTheScreen( )
    {
        var app = StartRemote( );
        app.Execute( CommandNames.PasteShapes );

        app.ExecuteExternalCommand( app.Commands.Get( CommandNames.SaveSanitizedCopy ), null, ExternalCommandOrigin.Cli );

        Assert.Equal( UiText.English.SessionActions.FinishTheCurrentOperationFirst, app.State.Notices.Text );
    }

    [Fact]
    public void AnOpenPaletteOpensARecentSessionOnceThePasteHasLanded( )
    {
        var s = StartPalette( out var paste )
            .Text( "Lecture" )
            .Key( TestKeys.ArrowDown );

        s.Key( TestKeys.Enter );

        Assert.Equal( "Lecture two", Focused( s ).Label );
        Assert.False( Focused( s ).Enabled );
        Assert.Contains( TestSurfaceNames.Palette, s.Surfaces );
        Assert.Empty( s.Effects.OfType<SessionFileRequest>( ) );

        s.Send( Landed( s.Session, paste ) );

        Assert.Equal( "Lecture two", Focused( s ).Label );
        Assert.True( Focused( s ).Enabled );

        s.Key( TestKeys.Enter );

        var request = Assert.Single( s.Effects.OfType<SessionFileRequest>( ) );
        Assert.Equal( SessionFileAction.Open, request.Action );
        Assert.Equal( "/sessions/two.wayscriber", request.Target );
    }

    /// <summary>The pasted objects are selected, so the palette adds their commands above the row in focus.</summary>
    [Fact]
    public void ThePaletteKeepsItsRowInFocusWhenThePasteAddsRowsAboveIt( )
    {
        var s = StartPalette( out var paste )
            .Key( TestKeys.ArrowDown )
            .Key( TestKeys.ArrowDown );

        var focused = Focused( s ).Label;

        s.Send( Landed( s.Session, paste ) );

        Assert.NotEmpty( s.App.State.Selection );
        Assert.Equal( focused, Focused( s ).Label );
    }

    private static Scenario StartPalette( out ReadPaste paste )
    {
        var s = Scenario.Start( new AppConfig { Overlay = new( ) { AnimatePalette = false } } );
        s.App.ConfigureSessions( new( "Current", FileOperationsAvailable: true,
            Recent: [new( "Lecture one", "/sessions/one.wayscriber" ), new( "Lecture two", "/sessions/two.wayscriber" )] ) );

        s.Command( CommandNames.PasteShapes );
        paste = Assert.Single( s.Effects.OfType<ReadPaste>( ) );

        return s.Command( CommandNames.OpenCommandPalette );
    }

    private static WidgetVisual Focused( Scenario s ) => s.App.Build( )
        .Where( node => node.Key.Owner == TestNodeNames.PaletteRow )
        .Select( node => node.Payload )
        .OfType<WidgetVisual>( )
        .Single( row => row.Focused || row.Hovered );

    private static InteractionRuntime Start( )
    {
        var app = new InteractionRuntime( new( ), new ManualTimeProvider( ), new TestTextLayout( ), new( 1000, 700 ) );
        app.ConfigureSessions( new( "Current", FileOperationsAvailable: true ) );

        return app;
    }

    private static InteractionController StartRemote( )
    {
        var app = new InteractionController( new( ), new ManualTimeProvider( ), new TestTextLayout( ), new( 1000, 700 ) );
        app.ConfigureSessions( new( "Current", FileOperationsAvailable: true, Recent: [new( "Lecture", "/sessions/lecture.wayscriber" )] ) );

        return app;
    }

    private static ReadPaste StartPaste( InteractionRuntime app ) =>
        Assert.Single( app.Execute( CommandNames.PasteShapes ).Effects.OfType<ReadPaste>( ) );

    private static void Deliver( InteractionRuntime app, ReadPaste paste ) => app.Handle( Landed( app.State.Session, paste ) );

    private static Completed Landed( Session session, ReadPaste paste )
    {
        var shape = new RectangleShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Size = new( 100, 50 ),
            Style = session.Tools.StyleFor( Tool.Rectangle )
        };

        var pasted = new PastedShapes( paste.Scene, [shape], [], "shapes" );

        return new( 0, paste.Operation, OperationCompletion.Of<ShapeClipboardResult>( pasted ) );
    }

    private static void AssertOpens( InteractionRuntime app ) =>
        Assert.Single( app.Sessions.Request( SessionFileAction.Open, "Lecture" ).Effects.OfType<SessionFileRequest>( ) );
}
