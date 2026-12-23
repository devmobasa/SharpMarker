using System.Runtime.CompilerServices;
using System.Text;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Why each command is refused, or "-" where it may run, while something holds the overlay: a running export, the open Settings app, a
/// dialog, the board editor, the board peek, a held button, a screen question and the tour's practice board. Each situation is a real one in
/// the runtime, which alone computes the busy rule; <see cref="CommandAvailabilityTableTests"/> covers what a context by itself decides. The
/// table was captured before the busy rule moved from the runtime into the command rows, and it shows what the code did then, also where a row
/// looks wrong.
///
/// Three things do not show in it. Nothing is selected, so copy_shapes, cut_shapes and copy_shapes_image say NoSelection where they would be
/// busy with a selection. The open Settings app also has a modal panel, so its column does not tell the overlay's hold from the panel. The font
/// commands that are busy only for a certain preset, repeat or value are asked without one.
/// </summary>
public sealed class CommandBusyTableTests
{
    private const string Header = "command\tidle\texporting\tconfigurator\tdialog\tboard-editor\tpeek\tpressing\tquestion\tpractice";

    private static readonly AssetId Desktop = new( new string( 'e', 64 ) );

    [Fact]
    public void EveryCommandIsRefusedForTheSameReasonInEachSituation( )
    {
        var situations = Situations( );
        var rows = new StringBuilder( );
        rows.Append( Header + '\n' );
        foreach ( var command in situations[0].App.Commands.All )
        {
            var reasons = situations.Select( s => Reason( s.App.Availability( command.Name ) ) );
            rows.Append( command.Name + '\t' + string.Join( '\t', reasons ) + '\n' );
        }

        Verify( rows.ToString( ) );
    }

    /// <summary>The situations in the order of <see cref="Header"/>, each in a scenario of its own.</summary>
    private static Scenario[] Situations( ) =>
        [Scenario.Start( ), Exporting( ), Configurator( ), Dialog( ), BoardEditor( ), Peek( ), Pressing( ), Question( ), Practice( )];

    private static Scenario Exporting( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.SaveCanvasPng );

        Assert.True( s.App.State.Operations.IsHeld( OperationHold.Document ) );
        Assert.True( s.App.State.Operations.IsHeld( OperationHold.Overlay ) );

        return s;
    }

    private static Scenario Configurator( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.OpenConfigurator );

        Assert.True( s.App.State.Operations.IsHeld( OperationHold.Overlay ) );
        Assert.False( s.App.State.Operations.IsHeld( OperationHold.Document ) );

        return s;
    }

    private static Scenario Dialog( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.RenameScene );

        Assert.Contains( "rename", s.Surfaces );

        return s;
    }

    private static Scenario BoardEditor( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.EditBoard );

        Assert.Contains( TestSurfaceNames.BoardEditor, s.Surfaces );

        return s;
    }

    private static Scenario Peek( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.PeekBoards );

        Assert.Contains( TestSurfaceNames.Peek, s.Surfaces );

        return s;
    }

    private static Scenario Pressing( )
    {
        var s = Scenario
            .Start( )
            .Press( 240, 220 );

        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
        Assert.True( s.App.Router.ButtonsHeld );
        Assert.True( s.App.HasGesture );

        return s;
    }

    private static Scenario Question( )
    {
        var s = Scenario.Start( );
        s.App.DirectCapture = true;

        var question = Assert.IsType<ScreenQuestion>( s.App.BeginScreenQuestion( "Which button?", QuestionTarget.Screen, ExternalCommandOrigin.Cli ) );
        var capture = Assert.Single( question.Opening.Effects.OfType<CaptureBackground>( ) );
        s.Complete( capture, new FrozenCaptured( s.Scene.Id, new( Desktop, true ), new byte[] { 1 } ) );

        Assert.Null( question.Result );
        Assert.Equal( Desktop, s.App.State.Viewport.Frozen?.Asset );

        return s;
    }

    private static Scenario Practice( )
    {
        var s = Scenario.Start( size: new( 1000, 700 ) );
        s.App.ConfigureOnboarding( new( ) );

        Assert.NotNull( s.App.DrawingBeforeTour );

        return s;
    }

    private static string Reason( Availability availability ) => availability.Available ? "-" : availability.Reason.ToString( );

    private static void Verify( string actual, [CallerFilePath] string source = "" )
    {
        var path = Path.ChangeExtension( source, ".verified.txt" );
        var expected = File.Exists( path ) ? File.ReadAllText( path ) : "";
        if ( expected != actual )
        {
            File.WriteAllText( Path.ChangeExtension( source, ".received.txt" ), actual );
        }

        Assert.Equal( expected, actual );
    }
}
