using System.Reflection;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Interaction;

namespace SharpMarker.Desktop.Tests;

public sealed class DefaultServiceSafetyTests
{
    [AvaloniaFact]
    public async Task DefaultSessionCaptureIsUnavailableWithoutNativeServices( )
    {
        using var files = new ExportTestDirectory( );
        using var session = new PreviewSession( );
        Assert.Null( session.ScreenCapture );

        session.CaptureTargetRequested = ( ) => new PreviewCaptureTarget( 7, 8, 6, Environment.ProcessId );
        session.ApplyPreferences( session.Preferences with { Authored = session.Preferences.Authored with { Capture = files.Config } } );
        session.Execute( CommandNames.CaptureClipboardFull );
        await session.CaptureWork;

        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.Capture ) );
        Assert.False( session.CapturePermissionDenied );
        Assert.Equal( new PreviewCaptureNotice( PreviewCaptureFailure.Unavailable ).Format( session.Controller.UiText ), session.Notice );
        Assert.Empty( Directory.GetFiles( files.Path ) );
    }

    [Fact]
    public async Task DefaultSessionClipboardsRetainOnlyLocalData( )
    {
        using var session = new PreviewSession( );
        var images = Field<IPreviewImageClipboard>( session.Clipboard, Fields.Images );
        var shapes = Field<IPreviewShapeClipboard>( session.Clipboard, Fields.Shapes );
        Assert.IsType<PreviewMemoryClipboard>( images );
        Assert.IsType<PreviewMemoryClipboard>( shapes );

        var stop = TestContext.Current.CancellationToken;
        var png = TestImages.Png( );
        await images.WritePngAsync( png, stop );
        var read = await shapes.ReadAsync( PreviewClipboardTypes.Images, stop );
        Assert.NotNull( read );
        Assert.Equal( "image/png", read.Type );
        Assert.Equal( png, read.Bytes );

        using var other = new PreviewSession( );
        var otherShapes = Field<IPreviewShapeClipboard>( other.Clipboard, Fields.Shapes );
        Assert.Null( await otherShapes.ReadAsync( PreviewClipboardTypes.Paste, stop ) );

        var before = await shapes.FingerprintAsync( stop );
        var editable = new PreviewClipboardData( SharpMarker.Services.Clipboard.ShapeClipboardCodec.Mime, png );
        Assert.True( await shapes.WriteAsync( editable, stop ) );
        Assert.NotEqual( before, await shapes.FingerprintAsync( stop ) );
        var copied = await shapes.ReadAsync( PreviewClipboardTypes.Paste, stop );
        Assert.NotNull( copied );
        Assert.Equal( editable.Type, copied.Type );
        Assert.Equal( editable.Bytes, copied.Bytes );
        Assert.Null( await shapes.ReadAsync( PreviewClipboardTypes.Images, stop ) );
    }

    [AvaloniaFact]
    public async Task DefaultCanvasClipboardIsLocalAndIsolated( )
    {
        using var canvas = new PreviewCanvas( new PreviewSession( ) );
        var clipboard = Field<IPreviewClipboard>( canvas, Fields.Text );
        Assert.IsType<PreviewMemoryClipboard>( clipboard );
        Assert.Null( await clipboard.ReadAsync( ) );

        await clipboard.WriteAsync( "local text" );
        Assert.Equal( "local text", await clipboard.ReadAsync( ) );

        using var other = new PreviewCanvas( new PreviewSession( ) );
        Assert.Null( await Field<IPreviewClipboard>( other, Fields.Text ).ReadAsync( ) );
    }

    [AvaloniaFact]
    public void DefaultPanelUsesOnlySafeSessionAndCanvasServices( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var panel = new PreviewPanel( new PreviewPanelOptions( Windowed: false ) { SettingsPath = directory.File( "settings.json" ) }, ( ) => { },
            services: new PreviewPanelServices { Displays = new FakeDisplays( ) } );
        var session = Field<PreviewSession>( panel, Fields.Session );
        var canvas = Field<PreviewCanvas>( panel, Fields.Canvas );

        Assert.Null( session.ScreenCapture );
        Assert.IsType<PreviewMemoryClipboard>( Field<IPreviewImageClipboard>( session.Clipboard, Fields.Images ) );
        Assert.IsType<PreviewMemoryClipboard>( Field<IPreviewShapeClipboard>( session.Clipboard, Fields.Shapes ) );
        Assert.IsType<PreviewMemoryClipboard>( Field<IPreviewClipboard>( canvas, Fields.Text ) );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task PanelCompanionAndDebugHandoffsUseTheComposedClipboard( bool injected )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var composed = injected ? new PreviewMemoryClipboard( ) : null;

        using var panel = new PreviewPanel( new PreviewPanelOptions( Windowed: false ) { SettingsPath = directory.File( "settings.json" ) }, ( ) => { },
            services: new PreviewPanelServices { Displays = new FakeDisplays( ), Clipboard = composed } );

        var session = Field<PreviewSession>( panel, Fields.Session );
        var canvas = Field<PreviewCanvas>( panel, Fields.Canvas );
        var clipboard = Assert.IsType<PreviewMemoryClipboard>( Field<IPreviewClipboard>( canvas, Fields.Text ) );
        if ( injected )
        {
            Assert.Same( composed, clipboard );
        }

        await session.DebugTextRequested!( "debug text", TestContext.Current.CancellationToken );
        Assert.Equal( "debug text", await clipboard.ReadAsync( ) );

        await panel.KeepCompanionTextAsync( "companion text", TestContext.Current.CancellationToken );
        Assert.Equal( "companion text", await clipboard.ReadAsync( ) );
    }

    private static T Field<T>( object owner, string name ) where T : class
    {
        var field = owner.GetType( ).GetField( name, BindingFlags.Instance | BindingFlags.NonPublic );
        Assert.NotNull( field );

        return Assert.IsAssignableFrom<T>( field.GetValue( owner ) );
    }

    private static class Fields
    {
        internal const string Session = "_session";

        internal const string Canvas = "_canvas";

        internal const string Images = "_imageClipboard";

        internal const string Shapes = "_shapeTransport";

        internal const string Text = "_clipboard";
    }
}
