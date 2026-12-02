using System.Collections.Immutable;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Platform.Mac;
using SkiaSharp;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class TextRecognitionTests
{
    [Fact]
    public void TextRecognitionHasAHostHandler( )
    {
        Assert.NotEqual( MacEffectHandler.Pending, PreviewEffectExecutor.Coverage[typeof( RecognizeText )].Handler );
    }

    [AvaloniaTheory]
    [InlineData( "live", 4, 3 )]
    [InlineData( "freeze", 4, 3 )]
    [InlineData( "zoom", 2, 2 )]
    public async Task RecognitionCropsRetainedPixelsCopiesTrimmedTextAndReturnsOnlyGraphemeCount( string source, int width, int height )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend( );
        using var session = ScreenCaptureTests.Session( backend, files );

        var recognizer = new TestTextRecognizer { Result = new( "  A\u0308👩‍💻\nHello  " ) };
        session.TextRecognizer = recognizer;

        session.Resize( new( 400, 300 ), 2 );

        session.ApplyPreferences( session.Preferences with
        {
            Authored = session.Preferences.Authored with { Capture = files.Config with { OcrLanguages = "eng+deu" } }
        } );

        var clipboard = new PreviewMemoryClipboard( );
        using var canvas = new PreviewCanvas( session, clipboard );

        await PrepareTextSourceAsync( session, source );

        var before = session.Snapshot;
        session.Execute( CommandNames.CopyTextFromScreen );
        await session.CaptureWork;
        PreviewTestSteps.ChooseRegion( session );
        await session.RecognitionWork;

        Assert.Equal( 1, backend.Captures );
        Assert.Equal( 0, backend.Requests );
        Assert.Equal( "eng+deu", recognizer.Languages );

        using var crop = SKBitmap.Decode( recognizer.Png.ToArray( ) );

        Assert.Equal( width, crop.Width );
        Assert.Equal( height, crop.Height );
        Assert.Equal( SKColors.Red, crop.GetPixel( 0, 0 ) );
        Assert.Equal( "A\u0308👩‍💻\nHello", await clipboard.ReadAsync( ) );
        Assert.Equal( UiText.English.RuntimeNotices.CopiedCharacters( 8, false ), session.Controller.State.Notices.Text );
        Assert.Equal( source != "live", session.Controller.State.Viewport.Frozen is not null );
        Assert.Same( before.Document, session.Snapshot.Document );
        Assert.Same( before.Histories, session.Snapshot.Histories );
        Assert.Empty( session.ImageAssets );
        Assert.Empty( Directory.GetFiles( files.Path ) );
    }

    [AvaloniaTheory]
    [InlineData( "empty" )]
    [InlineData( "failed" )]
    [InlineData( "language" )]
    [InlineData( "unexplained-language" )]
    [InlineData( "large" )]
    [InlineData( "clipboard" )]
    public async Task EmptyOrFailedRecognitionPreservesClipboardAndRetiresBusyState( string outcome )
    {
        using var files = new ExportTestDirectory( );
        using var session = ScreenCaptureTests.Session( new( ), files );
        session.TextRecognizer = new TestTextRecognizer { Result = FailureResult( outcome ) };

        var writes = 0;
        session.RecognitionTextRequested = ( _, _ ) =>
        {
            writes++;

            throw new InvalidOperationException( "Clipboard refused" );
        };

        await StartAsync( session );
        await session.RecognitionWork;

        Assert.Equal( outcome == "clipboard" ? 1 : 0, writes );
        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.TextRecognition ) );
        Assert.Equal( FailureNotice( outcome ), session.Controller.State.Notices.Text );
        Assert.Null( session.Controller.State.Viewport.Frozen );
    }

    [AvaloniaFact]
    public async Task MissingFrozenImageNeverCallsRecognitionOrClipboard( )
    {
        using var files = new ExportTestDirectory( );
        using var session = ScreenCaptureTests.Session( new( ), files );

        var recognizer = new TestTextRecognizer( );
        session.TextRecognizer = recognizer;

        var admission = session.Controller.State.Operations.Admit( OperationSlot.TextRecognition, UiText.English.Operations );
        var missing = new AssetId( new string( 'a', MissingAssetHexCharacters ) );
        session.Apply( Outcome.With( new RecognizeText( admission.Id, missing, new( 0, 0, 1, 1 ), new( 1, 1 ), "eng" ) ) );
        await session.RecognitionWork;

        Assert.Equal( 0, recognizer.Calls );
        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.TextRecognition ) );
        Assert.Equal( new FixedWorkerNotice( WorkerNoticeId.FrozenScreenMissing ).Format( UiText.English ), session.Controller.State.Notices.Text );
    }

    [AvaloniaFact]
    public async Task DefaultRecognitionAdapterIsUnavailableWithoutNativeFallback( )
    {
        using var files = new ExportTestDirectory( );
        using var session = ScreenCaptureTests.Session( new( ), files );
        Assert.Null( session.TextRecognizer );

        await StartAsync( session );
        await session.RecognitionWork;

        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.TextRecognition ) );
        Assert.Contains( "Vision", session.Controller.State.Notices.Text, StringComparison.Ordinal );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task EscapeFollowsSharedPickerAndBackgroundRecognitionPolicy( bool recognizing )
    {
        using var files = new ExportTestDirectory( );
        using var session = ScreenCaptureTests.Session( new( ), files );

        var recognizer = new TestTextRecognizer { Pending = new( TaskCreationOptions.RunContinuationsAsynchronously ) };
        session.TextRecognizer = recognizer;

        var clipboard = new PreviewMemoryClipboard( );
        using var canvas = new PreviewCanvas( session, clipboard );

        session.Resize( new( 400, 300 ), 2 );
        session.Execute( CommandNames.CopyTextFromScreen );
        await session.CaptureWork;
        if ( recognizing )
        {
            PreviewTestSteps.ChooseRegion( session );
            await recognizer.Entered.Task.WaitAsync( TimeSpan.FromSeconds( TestTimeoutSeconds ) );
        }

        session.Handle( new KeyEvent( session.Now, KeyCode.Escape, "", true, false, Modifiers.None ) );
        recognizer.Pending.SetResult( new( "Hello" ) );
        await session.RecognitionWork;

        Assert.Equal( recognizing ? 1 : 0, recognizer.Calls );
        Assert.Equal( recognizing ? "Hello" : null, await clipboard.ReadAsync( ) );
        Assert.False( session.Controller.State.Surfaces.Contains( new( "region-picker" ) ) );
    }

    [AvaloniaTheory]
    [InlineData( "host" )]
    [InlineData( "engine" )]
    [InlineData( "key" )]
    public async Task PermissionRetryReopensTextPickerBeforeStartingRecognition( string entry )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend { Granted = false, GrantOnRequest = true };
        using var session = ScreenCaptureTests.Session( backend, files );
        backend.Requesting = ( ) => Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.ZoomFreeze ) );

        session.Resize( new( 400, 300 ), 2 );
        BeginTextPicker( session, entry );
        await session.CaptureWork;
        Assert.True( session.CapturePermissionDenied );
        Assert.Equal( 0, backend.Requests );

        session.RetryScreenCapture( );
        await session.CaptureWork;

        Assert.Equal( 1, backend.Requests );
        Assert.Equal( 1, backend.Captures );
        Assert.NotNull( session.Controller.State.Viewport.Frozen );
        Assert.True( session.Controller.State.Surfaces.Contains( new( "region-picker" ) ) );
        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.TextRecognition ) );
    }

    internal static async Task StartAsync( PreviewSession session )
    {
        session.Resize( new( 400, 300 ), 2 );
        session.Execute( CommandNames.CopyTextFromScreen );
        await session.CaptureWork;
        PreviewTestSteps.ChooseRegion( session );
    }

    private static void BeginTextPicker( PreviewSession session, string entry )
    {
        if ( entry == "engine" )
        {
            session.Apply( session.Controller.Execute( CommandNames.CopyTextFromScreen ) );
        }
        else if ( entry == "key" )
        {
            session.Handle( new KeyEvent( session.Now, KeyCode.X, "x", true, false, Modifiers.Ctrl | Modifiers.Shift ) );
        }
        else
        {
            session.Execute( CommandNames.CopyTextFromScreen );
        }
    }

    private static async Task PrepareTextSourceAsync( PreviewSession session, string source )
    {
        if ( source == "live" )
        {
            return;
        }

        if ( source == "zoom" )
        {
            session.Handle( new PointerMoved( session.Now, new( 200, 150 ), PointerButtons.None, Modifiers.None ) );
        }

        session.Execute( source == "zoom" ? CommandNames.ZoomIn : CommandNames.ToggleFreeze );
        await session.CaptureWork;
        if ( source == "zoom" )
        {
            for ( var index = 1; index < ZoomSteps; index++ )
            {
                session.Execute( CommandNames.ZoomIn );
            }
        }
    }

    private static PreviewTextRecognitionResult FailureResult( string outcome ) => outcome switch
    {
        "empty" => new( " \n " ),
        "failed" => new( Failure: PreviewTextRecognitionFailure.Failed ),
        "language" => new( Failure: PreviewTextRecognitionFailure.LanguageUnavailable, LanguageNotice: new MacTextLanguageNotice( "eng" ) ),
        "unexplained-language" => new( Failure: PreviewTextRecognitionFailure.LanguageUnavailable ),
        "large" => new( new string( '界', OversizeTextCharacters ) ),
        _ => new( "Hello" )
    };

    private static string FailureNotice( string outcome )
    {
        if ( outcome == "empty" )
        {
            return UiText.English.RuntimeNotices.NoTextFound;
        }

        if ( outcome == "language" )
        {
            return "Apple Vision cannot recognize the configured languages (eng). Choose supported Text languages in Settings.";
        }

        var notice = outcome switch
        {
            "large" => WorkerNoticeId.RecognitionTooMuchText,
            "clipboard" => WorkerNoticeId.RecognitionClipboardFailed,
            _ => WorkerNoticeId.RecognitionFailed
        };

        return new FixedWorkerNotice( notice ).Format( UiText.English );
    }

    private const int OversizeTextCharacters = 400000;

    private const int MissingAssetHexCharacters = 64;

    private const int TestTimeoutSeconds = 5;

    private const int ZoomSteps = 4;
}

internal sealed class TestTextRecognizer : IPreviewTextRecognizer
{
    internal PreviewTextRecognitionResult Result { get; init; } = new( "Hello" );

    internal TaskCompletionSource<PreviewTextRecognitionResult>? Pending { get; init; }

    internal TaskCompletionSource Entered { get; } = new( TaskCreationOptions.RunContinuationsAsynchronously );

    internal ImmutableArray<byte> Png { get; private set; }

    internal string? Languages { get; private set; }

    internal CancellationToken Stop { get; private set; }

    internal int Calls { get; private set; }

    public Task<PreviewTextRecognitionResult> RecognizeAsync( ImmutableArray<byte> png, string languages, CancellationToken stop )
    {
        Calls++;
        Png = png;
        Languages = languages;
        Stop = stop;
        Entered.TrySetResult( );

        return Pending?.Task ?? Task.FromResult( Result );
    }
}
