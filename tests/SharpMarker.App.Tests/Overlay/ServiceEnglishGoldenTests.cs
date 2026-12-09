using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Config;
using SharpMarker.Services.Capture;
using SharpMarker.Services.Shortcuts;
using SharpMarker.Services.Updates;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

/// <summary>English output captured before Phase 3b extraction, using APIs present on the original main revision.</summary>
[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
public sealed partial class ServiceEnglishGoldenTests
{
    [Fact]
    public async Task ServiceEnglishRemainsUnchanged( )
    {
        var rows = new StringBuilder( );
        Tray( rows );
        foreach ( var pair in ServiceText.English.Shortcuts.OrderBy( pair => pair.Key, StringComparer.Ordinal ) )
        {
            rows.AppendLine( $"Portal | {pair.Key} | {pair.Value}" );
        }

        Recognition( rows );
        rows.AppendLine( "Update | " + (await new UpdateCheck( null, null ).RunAsync( TestContext.Current.CancellationToken )).Message );
        rows.AppendLine( "Update | " + (await new UpdateCheck( null, new string( 'a', 40 ) )
            .RunAsync( TestContext.Current.CancellationToken )).Message );

        await Delivery( rows );
        await Workers( rows );
        Verify( rows.ToString( ) );
    }

    private static void Tray( StringBuilder rows )
    {
        var s = Scenario.Start( );
        var menu = new TrayMenuModel( );
        CaptureTray( rows, "Hidden", menu.Capture( s.App, false, TrayText.English ) );
        s.Advance( 1000 );
        CaptureTray( rows, "Shown", menu.Capture( s.App, true, TrayText.English ) );
        s.Command( CommandNames.SwitchBoard, new SharpMarker.Domain.BoardId( "whiteboard" ) );
        s.Advance( 1000 );
        CaptureTray( rows, "Whiteboard", menu.Capture( s.App, true, TrayText.English ) );
        s.Command( CommandNames.SwitchBoard, new SharpMarker.Domain.BoardId( "overlay" ) );
        s.App.PassthroughSupported = true;
        s.Command( CommandNames.TogglePassthrough );
        s.Advance( 1000 );
        CaptureTray( rows, "Passthrough", menu.Capture( s.App, true, TrayText.English ) );
    }

    private static void CaptureTray( StringBuilder rows, string state, SharpMarker.Services.Tray.TraySnapshot snapshot )
    {
        rows.AppendLine( $"Tray {state} | {snapshot.Description}" );
        foreach ( var item in snapshot.Items.Where( item => !item.Separator ) )
        {
            rows.AppendLine( $"{item.Id} | {item.Label} | {item.Enabled} | {item.Checked}".TrimEnd( ) );
        }
    }

    private static void Recognition( StringBuilder rows )
    {
        var completion = typeof( CaptureCoordinator ).GetMethod( "TextCompletion", BindingFlags.NonPublic | BindingFlags.Static )!;
        foreach ( var outcome in Enum.GetValues<ScreenTextOutcome>( ) )
        {
            using var result = ( OperationCompletion ) completion.Invoke( null, [new ScreenTextResult( outcome ), "eng+deu"] )!;
            var s = Scenario.Start( ).Command( CommandNames.CopyTextFromScreen );
            s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ),
                new FrozenCaptured( s.Scene.Id, new( new( new string( 'a', 64 ) ), true ), new byte[] { 1 } ) );
            s.Key( TestKeys.CtrlA );
            var request = Assert.Single( s.Effects.OfType<RecognizeText>( ) );
            s.Complete( request.Operation, result );
            var helper = s.App.Build( )
                .Where( node => node.Key.Owner == "helper-missing:label" )
                .Select( node => (( WidgetVisual ) node.Payload).Label )
                .SingleOrDefault( );
            rows.AppendLine( $"Recognition {outcome} | {helper ?? s.App.State.Notices.Text}".TrimEnd( ) );
        }
    }

    private static async Task Delivery( StringBuilder rows )
    {
        var root = Directory.CreateTempSubdirectory( "sm-english-golden-" );
        try
        {
            using var copy = new StandInTool( "cat >/dev/null\n" );
            using var fail = new StandInTool( "cat >/dev/null\nexit 2\n" );
            foreach ( var writer in new[] { copy.Path, fail.Path } )
            {
                var delivery = new CaptureDeliveryService( NullLogger.Instance, new( TimeProvider.System, writer: writer ) );
                foreach ( var sink in new[] { "file", "clipboard", "both" } )
                {
                    var config = new CaptureConfig { ScreenshotDirectory = root.FullName, FilenameTemplate = "sample", CopyToClipboard = false };
                    var result = await delivery.DeliverAsync( [1], sink, config, new( "Saved name" ), TestContext.Current.CancellationToken );
                    rows.AppendLine( $"Delivery {sink} | {result.Success} | {result.Text}" );
                }
            }

            var saver = new CaptureFileSaver( );
            foreach ( var format in new[] { "png", "pdf" } )
            {
                var result = saver.Save( root.FullName, "sample", new( "Saved name" ), format, [], DateTimeOffset.UnixEpoch );
                var failed = Assert.IsType<CaptureFileResult.NotPublished>( result );
                rows.AppendLine( $"Empty {format} | {failed.Failure.Format( UiText.English )}" );
            }
        }
        finally
        {
            root.Delete( recursive: true );
        }
    }

    internal static void Verify( string actual, [CallerFilePath] string source = "" )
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
