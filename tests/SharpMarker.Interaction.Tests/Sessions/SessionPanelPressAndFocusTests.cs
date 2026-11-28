using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class SessionPanelPressAndFocusTests
{
    private const string RowOwner = "sessions:row";

    /// <summary>
    /// As in Help and the canvas menu, the pointer moves the one current row: the row under it has the plate without the ring, a click there
    /// activates that row, and a key moves the same highlight on and gives it the ring.
    /// </summary>
    [Fact]
    public void ThePointerAndTheKeyboardMoveTheSameSingleHighlight( )
    {
        var s = Scenario.Start( );
        s.App.ConfigureSessions( new( "Current", FileOperationsAvailable: true ) );
        s.Command( CommandNames.OpenSessionPanel );

        Assert.Equal( "New…", Current( s ).Label );

        var open = Row( s, "Open…" ).Bounds.Center;
        s.Move( open.X, open.Y );

        Assert.Equal( ("Open…", true, false), Highlight( Current( s ) ) );

        s.Key( TestKeys.ArrowDown );

        Assert.Equal( ("Save", false, true), Highlight( Current( s ) ) );

        s.Move( open.X, open.Y );
        s
            .Press( open.X, open.Y )
            .Release( );

        Assert.Equal( SessionFileAction.Open, Assert.Single( s.Effects.OfType<SessionFileRequest>( ) ).Action );
    }

    [Fact]
    public void ANoticeDoesNotReflowAnOpenPanelOrDropItsPressedSaveButton( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleStatusBar );

        s.App.ConfigureSessions( new( "Current", FileOperationsAvailable: true ) );
        s.Command( CommandNames.OpenSessionPanel );
        var before = s
            .App.Build( )
            .Single( node => node.Key.Owner == "sessions:panel" ).Bounds;

        var save = s
            .App.Build( )
            .Single( node => node.Payload is WidgetVisual { Label: "Save" } );

        s.Press( save.Bounds.Center.X, save.Bounds.Center.Y );
        s.Send( new InputNotice( 0, new DiagnosticWorkerNotice( "Background operation finished" ) ) );
        Assert.Equal( before, s
            .App.Build( )
            .Single( node => node.Key.Owner == "sessions:panel" )
            .Bounds );

        s.Release( );
        Assert.Contains( s.Effects, effect => effect is SaveSession );
    }

    [Fact]
    public void SessionsInitiallyFocusesTheFirstAvailableAction( )
    {
        var scenario = Scenario
            .Start( )
            .Command( CommandNames.OpenSessionPanel );

        Assert.Contains( scenario.App.Build( ), node => node.Payload is WidgetVisual { Label: "Save", Focused: true, Enabled: true } );
        scenario.Key( TestKeys.Enter );
        Assert.Single( scenario.Effects.OfType<SaveSession>( ) );
    }

    private static DisplayNode Row( Scenario s, string label ) => s
        .App.Build( )
        .Single( node => node.Key.Owner == RowOwner && node.Payload is WidgetVisual visual && visual.Label == label );

    /// <summary>The one row with a plate, whether the pointer or the keyboard put it there.</summary>
    private static WidgetVisual Current( Scenario s ) => Assert.Single( s
        .App.Build( )
        .Where( node => node.Key.Owner == RowOwner )
        .Select( node => ( WidgetVisual ) node.Payload ), row => row is { Hovered: true } or { Focused: true } );

    private static (string Label, bool Hovered, bool Focused) Highlight( WidgetVisual row ) => (row.Label, row.Hovered, row.Focused);
}
