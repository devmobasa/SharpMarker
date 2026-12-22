using System.Text;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App.Tests;

public sealed partial class DaemonControlTests
{
    /// <summary>Owner notices after the first showing on an owned fake compositor, without contacting the desktop.</summary>
    [Fact]
    [System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
    public void DaemonEnglishRemainsUnchanged( )
    {
        var rows = new StringBuilder( );
        using var daemon = new Daemon( );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        var config = daemon.Controller.State.Config;
        foreach ( var error in Enum.GetValues<SettingsError>( ) )
        {
            daemon.Handle( new ConfigChanged( new( config, "/profile/config.json", "/profile/config.json",
                [new( "/profile/config.json", error )] ) ) );
            rows.AppendLine( $"Configuration {error} | {DecisionMessage( daemon )}" );
        }

        daemon.Handle( new ConfigChanged( new( config, "/profile/config.json", "/profile/config.json",
            [new( "/profile/config.json", SettingsError.InvalidValue, "drawing.defaultThickness" )] ) ) );
        rows.AppendLine( "Configuration invalid | " + DecisionMessage( daemon ) );

        // Another version of the file, so the reload applies it; only a keybinding is invalid now.
        var keybindings = new ConfigLoadResult( config, "/profile/config.json", "/profile/config.json",
            [new( "/profile/config.json", SettingsError.InvalidValue, "keybindings.tool.pen" )] )
        {
            Version = new( "/profile/config.json", "keybindings" )
        };

        daemon.Handle( new ConfigChanged( keybindings ) );
        rows.AppendLine( "Keybindings invalid | " + DecisionMessage( daemon ) );
        daemon.Controller.Execute( CommandNames.OpenCommandPalette );
        daemon.Handle( new TrayRequested( new( "toggle" ) ) );
        rows.AppendLine( "Tray busy | " + daemon.Controller.State.Notices.Text );
        foreach ( var error in Enum.GetValues<LoadError>( ) )
        {
            rows.AppendLine( $"Load {error} | {SessionDiagnosticText.Describe( new LoadResult( null, error ) )}" );
        }

        foreach ( var error in Enum.GetValues<SessionOperationError>( ) )
        {
            rows.AppendLine( $"Session {error} | {SessionDiagnosticText.Describe( new SessionOperationResult( null, Error: error ) )}" );
        }

        foreach ( var cause in Enum.GetValues<StorageFailureCause>( ) )
        {
            var failure = new StorageFailure( cause, "/profile/default.wayscriber", new IOException( ) );
            var result = new SessionOperationResult( null, SessionOperationError.SaveFailed ) { SaveError = SaveError.Io, Failure = failure };
            rows.AppendLine( $"Storage {cause} | {SessionDiagnosticText.Describe( result )}" );
        }

        ServiceEnglishGoldenTests.Verify( rows.ToString( ) );
    }

    /// <summary>The current decision's facts and resolving actions, excluding its shared Later button.</summary>
    private static string DecisionMessage( Daemon daemon )
    {
        var nodes = daemon.Controller.Build( );
        var message = string.Join( " · ", nodes
            .Where( node => node.Key.Owner == "recoveries:label" )
            .Select( node => (( WidgetVisual ) node.Payload).Label ) );

        var buttons = nodes
            .Where( IsDecisionButton )
            .Select( node => "[" + (( WidgetVisual ) node.Payload).Label + "]" );

        return message + " " + string.Join( " ", buttons );
    }

    private static bool IsDecisionButton( DisplayNode node ) => node.Key.Owner.StartsWith( "recoveries:", StringComparison.Ordinal ) &&
        node.Key.Owner is not "recoveries:later" && node.Payload is WidgetVisual { Kind: WidgetKinds.ActionButton };
}
