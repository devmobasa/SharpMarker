using System.Text;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Interaction;

namespace SharpMarker.Desktop.Tests;

public sealed class ReplayExportTests
{
    private static readonly Lazy<Task<bool>> EncoderInstalled = new( TryRunEncoderAsync );

    [Fact]
    public void ReplayHasAHostHandler( ) =>
        Assert.NotEqual( MacEffectHandler.Pending, PreviewEffectExecutor.Coverage[typeof( SaveReplay )].Handler );

    [AvaloniaTheory]
    [InlineData( CommandNames.ExportReplayMp4, "mp4" )]
    [InlineData( CommandNames.ExportReplayGif, "gif" )]
    public async Task SaveExportsAPlayableReplayAndPreservesDrawingAndEarlierFiles( string command, string extension )
    {
        await RequireEncoderAsync( );

        using var directory = PreviewTemporaryDirectory.ForExports( );
        var clipboard = new ReplayClipboard( );

        using var session = new PreviewSession( new PreviewSessionServices { ShapeClipboard = clipboard } );
        Configure( session, directory.Root );

        session.AddTestScene( );
        var snapshot = session.Snapshot;

        var existing = directory.File( "replay." + extension );
        File.WriteAllText( existing, "keep" );

        Save( session, command );
        await WaitForReplay( session );

        var path = directory.File( "replay_1." + extension );
        Assert.True( File.Exists( path ), session.Controller.State.Notices.Text?.ToString( ) );

        var bytes = File.ReadAllBytes( path );
        Assert.True( bytes.Length > 100 );
        Assert.Contains( extension == "gif" ? "GIF89a" : "ftyp", Encoding.Latin1.GetString( bytes.AsSpan( 0, 32 ) ), StringComparison.Ordinal );
        Assert.Equal( "keep", File.ReadAllText( existing ) );
        Assert.Equal( 2, Directory.GetFiles( directory.Root ).Length );
        Assert.Same( snapshot.Document, session.Snapshot.Document );
        Assert.Same( snapshot.Histories, session.Snapshot.Histories );
        Assert.True( session.HasChanges );
        Assert.Equal( ActivityState.Done, session.Controller.State.Operations.History[0].State );
        Assert.Equal( 2, session.Controller.State.Operations.History[0].Done );
        Assert.Equal( 0, clipboard.Reads );
        Assert.Null( clipboard.Written );

        var encoder = PreviewReplayEncoder.Resolve( File.Exists );

        var decoded = await new PreviewProcessRunner( ).RunAsync( encoder, ["-v", "error", "-i", path, "-f", "null", "-"],
            new( TimeSpan.FromSeconds( Timing.TimeoutSeconds ) ), cancellationToken: TestContext.Current.CancellationToken );

        Assert.True( decoded.Success, decoded.Error );
    }

    [AvaloniaTheory]
    [InlineData( "original", true, true )]
    [InlineData( "changed", true, false )]
    [InlineData( null, true, false )]
    [InlineData( "original", false, true )]
    public async Task CopySavesAndOnlyReplacesAnUnchangedKnownClipboard( string? after, bool accepts, bool writes )
    {
        await RequireEncoderAsync( );

        using var directory = PreviewTemporaryDirectory.ForExports( );
        var clipboard = new ReplayClipboard { After = after, Accepts = accepts };

        using var session = new PreviewSession( new PreviewSessionServices { ShapeClipboard = clipboard } );
        Configure( session, directory.Root );

        session.AddTestScene( );

        Save( session, CommandNames.ExportReplayGif, copy: true );
        await WaitForReplay( session );

        var path = directory.File( "replay.gif" );
        Assert.True( File.Exists( path ) );
        Assert.Equal( 2, clipboard.Reads );
        Assert.Equal( writes, clipboard.Written is not null );
        if ( writes )
        {
            Assert.Equal( "public.file-url", clipboard.Written!.Type );
            Assert.Equal( new Uri( path ).AbsoluteUri, Encoding.UTF8.GetString( clipboard.Written.Bytes ) );
        }

        Assert.Equal( ActivityState.Done, session.Controller.State.Operations.History[0].State );

        var result = after == "original" ? ClipboardFileResult.Copied : ClipboardFileResult.LeftAlone;
        if ( !accepts && writes )
        {
            result = ClipboardFileResult.Failed;
        }

        AssertCopyNotice( session, result );
    }

    [AvaloniaTheory]
    [InlineData( "cancel" )]
    [InlineData( "replace" )]
    [InlineData( "dispose" )]
    public async Task RetiredWorkCannotStartEncodingOrPublishAFileReference( string transition )
    {
        using var directory = PreviewTemporaryDirectory.ForExports( );
        var pending = new TaskCompletionSource<string?>( TaskCreationOptions.RunContinuationsAsynchronously );
        var clipboard = new ReplayClipboard { Pending = pending };
        using var session = new PreviewSession( new PreviewSessionServices { ShapeClipboard = clipboard } );
        Configure( session, directory.Root );
        session.AddTestScene( );

        Save( session, CommandNames.ExportReplayGif, copy: true );
        Assert.Equal( 1, clipboard.Reads );
        Assert.True( session.Controller.State.Operations.IsBusy( OperationSlot.ReplayExport ) );
        if ( transition == "replace" )
        {
            session.Restore( session.Snapshot );
        }
        else if ( transition == "dispose" )
        {
            session.Dispose( );
        }
        else
        {
            var operation = session.Controller.State.Operations.History[0].Id;
            session.Controller.State.Operations.RequestCancel( OperationSlot.ReplayExport );
            session.Apply( Outcome.With( new CancelOperation( operation ) ) );
        }

        pending.SetResult( "original" );
        await session.ReplayWork.WaitAsync( TimeSpan.FromSeconds( Timing.TimeoutSeconds ), TestContext.Current.CancellationToken );

        Assert.Empty( Directory.GetFiles( directory.Root ) );
        Assert.Null( clipboard.Written );
    }

    [AvaloniaFact]
    public async Task HideLetsAnAdmittedExportFinishWithoutChangingTheDrawing( )
    {
        await RequireEncoderAsync( );

        using var directory = PreviewTemporaryDirectory.ForExports( );
        var pending = new TaskCompletionSource<string?>( TaskCreationOptions.RunContinuationsAsynchronously );
        var clipboard = new ReplayClipboard { Pending = pending };
        using var session = new PreviewSession( new PreviewSessionServices { ShapeClipboard = clipboard } );
        Configure( session, directory.Root );
        session.AddTestScene( );
        var snapshot = session.Snapshot;

        Save( session, CommandNames.ExportReplayGif, copy: true );
        session.Suspend( );
        Assert.True( session.Controller.State.Operations.IsBusy( OperationSlot.ReplayExport ) );
        pending.SetResult( "original" );
        await WaitForReplay( session );

        Assert.True( File.Exists( directory.File( "replay.gif" ) ) );
        Assert.Same( snapshot.Document, session.Snapshot.Document );
        Assert.NotNull( clipboard.Written );
    }

    internal sealed class ReplayClipboard : IPreviewShapeClipboard
    {
        internal string? After { get; init; } = "original";

        internal string? Before { get; init; } = "original";

        internal bool ReadFails { get; init; }

        internal bool Accepts { get; init; } = true;

        internal TaskCompletionSource<string?>? Pending { get; init; }

        internal int Reads { get; private set; }

        internal PreviewClipboardData? Written { get; private set; }

        public Task<string?> FingerprintAsync( CancellationToken stop )
        {
            stop.ThrowIfCancellationRequested( );

            Reads++;
            if ( ReadFails )
            {
                throw new InvalidOperationException( "The clipboard identity is unavailable." );
            }

            if ( Reads == 1 && Pending is not null )
            {
                return Pending.Task;
            }

            return Task.FromResult( Reads == 1 ? Before : After );
        }

        public Task<bool> WriteAsync( PreviewClipboardData data, CancellationToken stop )
        {
            stop.ThrowIfCancellationRequested( );

            Written = data;

            return Task.FromResult( Accepts );
        }

        public Task<PreviewClipboardData?> ReadAsync( IReadOnlyList<string> types, CancellationToken stop ) =>
            throw new InvalidOperationException( "Replay copies a file reference without reading clipboard contents." );
    }

    internal static void Configure( PreviewSession session, string directory )
    {
        var authored = session.Preferences.Authored;
        session.ApplyPreferences( session.Preferences with
        {
            Authored = authored with
            {
                Capture = authored.Capture with { ScreenshotDirectory = directory, PdfFilenameTemplate = "replay", CopyToClipboard = true },
                Drawing = authored.Drawing with { ReplayAnimateStrokes = false, ReplayHoldFirstSeconds = 0, ReplayHoldLastSeconds = 0 }
            }
        } );
    }

    internal static async Task RequireEncoderAsync( )
    {
        if ( !await EncoderInstalled.Value )
        {
            Assert.Skip( "ffmpeg is optional and unavailable; real replay encoding checks require it." );
        }
    }

    private static async Task<bool> TryRunEncoderAsync( )
    {
        var encoder = PreviewReplayEncoder.Resolve( File.Exists );
        var result = await new PreviewProcessRunner( ).RunAsync( encoder, ["-version"], new( TimeSpan.FromSeconds( Timing.TimeoutSeconds ) ) );

        return result.Success;
    }

    internal static void Save( PreviewSession session, string command, bool copy = false )
    {
        session.Execute( command );
        var key = copy ? KeyCode.C : KeyCode.S;
        session.Handle( new KeyEvent( session.Now, key, "", true, false, Modifiers.Ctrl ) );
    }

    internal static async Task WaitForReplay( PreviewSession session )
    {
        await session.ReplayWork.WaitAsync( TimeSpan.FromSeconds( Timing.TimeoutSeconds ), TestContext.Current.CancellationToken );

        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.ReplayExport ) );
    }

    internal static void AssertCopyNotice( PreviewSession session, ClipboardFileResult result )
    {
        var expected = new ReplayCopiedNotice( "replay.gif", result ).Format( UiText.English );

        Assert.Contains( session.Controller.Build( ), node => node.Payload is WidgetVisual visual && visual.Label == expected );
    }

    private static class Timing
    {
        internal const int TimeoutSeconds = 30;
    }
}
