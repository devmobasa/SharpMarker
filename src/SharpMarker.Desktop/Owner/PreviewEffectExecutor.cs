using System.Collections.Frozen;
using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Interaction;

namespace SharpMarker.Desktop;

internal enum MacEffectHandler
{
    Preferences, Clipboard, Images, PdfImport, Shapes, Canvas, Vector, Replay, Capture, Sessions, Companion, Launch, Folder, Release, RefusedResult,
    Hide, Cursor, Cancel, TextInput, Frozen, Freeze, Regions, Windows, Sampling, Recognition, Recording, TrayResult, Host, Pending
}

/// <summary>How the host handles an effect; a pending one names the feature that the host does not offer.</summary>
internal sealed record MacEffectDisposition( MacEffectHandler Handler, HostFeature? Pending = null );

internal sealed record MacFeatureUnavailable( HostFeature Feature, OperationId? Operation )
{
    /// <summary>Says that this build, by its own name, does not offer the feature.</summary>
    internal static string Describe( HostFeature feature, UiText text ) =>
        text.HostNotices.FeatureUnavailable( text.HostNotices.Features[feature], PreviewBuild.BuildName );
}

/// <summary>The complete effect boundary of the desktop hosts. The same explicit table drives dispatch and the engine coverage contract.</summary>
internal sealed class PreviewEffectExecutor
{
    private readonly PreviewSession _session;

    private readonly Queue<Effect> _effects = new( );

    private bool _applying;

    internal PreviewEffectExecutor( PreviewSession session )
    {
        ArgumentNullException.ThrowIfNull( session );

        _session = session;
    }

    internal static IReadOnlyDictionary<Type, MacEffectDisposition> Coverage { get; } = CreateCoverage( );

    internal bool Drain( ImmutableArray<Effect> effects )
    {
        foreach ( var effect in effects )
        {
            _effects.Enqueue( effect );
        }

        if ( _applying )
        {
            return false;
        }

        _applying = true;
        try
        {
            while ( _effects.TryDequeue( out var effect ) )
            {
                Execute( effect );
            }
        }
        finally
        {
            _applying = false;
        }

        return true;
    }

    private void Execute( Effect effect )
    {
        if ( effect is ReadPaste { AsNotes: true } )
        {
            _session.Unavailable( effect, HostFeature.PasteAsNotes );

            return;
        }

        if ( !Coverage.TryGetValue( effect.GetType( ), out var disposition ) )
        {
            throw new InvalidOperationException( "No host disposition for engine effect: " + effect.GetType( ).Name );
        }

        if ( disposition.Pending is { } pending )
        {
            _session.Unavailable( effect, pending );

            return;
        }

        _session.ExecuteHostEffect( effect, disposition.Handler );
    }

    private static FrozenDictionary<Type, MacEffectDisposition> CreateCoverage( )
    {
        var entries = new Dictionary<Type, MacEffectDisposition>( );
        AddHandled( entries );
        AddCanvasHandlers( entries );
        AddImageHandlers( entries );
        AddCaptureHandlers( entries );
        entries.Add( typeof( SetupBackgroundMode ), new( MacEffectHandler.Pending, HostFeature.BackgroundSetup ) );
        entries.Add( typeof( CopyMarkdown ), new( MacEffectHandler.Pending, HostFeature.CopyMarkdown ) );
        entries.Add( typeof( SaveBoardMarkdown ), new( MacEffectHandler.Pending, HostFeature.SaveBoardMarkdown ) );

        return entries.ToFrozenDictionary( );
    }

    private static void AddHandled( Dictionary<Type, MacEffectDisposition> entries )
    {
        entries.Add( typeof( SaveToolbar ), new( MacEffectHandler.Preferences ) );
        entries.Add( typeof( SaveOverlayPreferences ), new( MacEffectHandler.Preferences ) );
        entries.Add( typeof( SavePaletteRecents ), new( MacEffectHandler.Preferences ) );
        entries.Add( typeof( SaveConfiguration ), new( MacEffectHandler.Preferences ) );
        entries.Add( typeof( ChangeInterfaceLanguage ), new( MacEffectHandler.Preferences ) );
        entries.Add( typeof( SaveStyleLibrary ), new( MacEffectHandler.Preferences ) );
        entries.Add( typeof( SaveOnboarding ), new( MacEffectHandler.Preferences ) );
        entries.Add( typeof( DismissRecoveries ), new( MacEffectHandler.Host ) );
        entries.Add( typeof( CheckForUpdates ), new( MacEffectHandler.Host ) );
        entries.Add( typeof( CopyDebugInfo ), new( MacEffectHandler.Host ) );
        entries.Add( typeof( FocusOutput ), new( MacEffectHandler.Host ) );
        entries.Add( typeof( SaveSession ), new( MacEffectHandler.Sessions ) );
        entries.Add( typeof( SessionFileRequest ), new( MacEffectHandler.Sessions ) );
        entries.Add( typeof( SessionFileAccepted ), new( MacEffectHandler.Sessions ) );
        entries.Add( typeof( ReadTextClipboard ), new( MacEffectHandler.Clipboard ) );
        entries.Add( typeof( TextClipboardWrite ), new( MacEffectHandler.Clipboard ) );
        entries.Add( typeof( ReleaseOperationResult ), new( MacEffectHandler.Release ) );
        entries.Add( typeof( RefusedOperationResult ), new( MacEffectHandler.RefusedResult ) );
        entries.Add( typeof( Exit ), new( MacEffectHandler.Hide ) );
        entries.Add( typeof( SetCursor ), new( MacEffectHandler.Cursor ) );
        entries.Add( typeof( CancelOperation ), new( MacEffectHandler.Cancel ) );
        entries.Add( typeof( EnableTextInput ), new( MacEffectHandler.TextInput ) );
        entries.Add( typeof( ClearFrozenAsset ), new( MacEffectHandler.Frozen ) );
        entries.Add( typeof( TrayLinkFinished ), new( MacEffectHandler.TrayResult ) );
    }

    private static void AddCanvasHandlers( Dictionary<Type, MacEffectDisposition> entries )
    {
        entries.Add( typeof( ExportCanvas ), new( MacEffectHandler.Canvas ) );
        entries.Add( typeof( StartReviewPreparation ), new( MacEffectHandler.Canvas ) );
        entries.Add( typeof( DeliverReview ), new( MacEffectHandler.Canvas ) );
        entries.Add( typeof( SavePdf ), new( MacEffectHandler.Vector ) );
        entries.Add( typeof( SaveSvg ), new( MacEffectHandler.Vector ) );
        entries.Add( typeof( SaveReplay ), new( MacEffectHandler.Replay ) );
        entries.Add( typeof( ClipboardWrite ), new( MacEffectHandler.Clipboard ) );
        entries.Add( typeof( ColorClipboardRead ), new( MacEffectHandler.Clipboard ) );
        entries.Add( typeof( OpenCaptureDirectory ), new( MacEffectHandler.Launch ) );
        entries.Add( typeof( OpenFolder ), new( MacEffectHandler.Folder ) );
        entries.Add( typeof( LaunchTrayLink ), new( MacEffectHandler.Launch ) );
        entries.Add( typeof( LaunchAbout ), new( MacEffectHandler.Companion ) );
        entries.Add( typeof( LaunchConfigurator ), new( MacEffectHandler.Companion ) );
    }

    private static void AddImageHandlers( Dictionary<Type, MacEffectDisposition> entries )
    {
        entries.Add( typeof( OpenFileDialog ), new( MacEffectHandler.Images ) );
        entries.Add( typeof( InsertImageFile ), new( MacEffectHandler.Images ) );
        entries.Add( typeof( ImportPdfFile ), new( MacEffectHandler.PdfImport ) );
        entries.Add( typeof( ClipboardRead ), new( MacEffectHandler.Shapes ) );
        entries.Add( typeof( CopyShapes ), new( MacEffectHandler.Shapes ) );
        entries.Add( typeof( ReadPaste ), new( MacEffectHandler.Shapes ) );
        entries.Add( typeof( DecodeBackgroundImage ), new( MacEffectHandler.Images ) );
        entries.Add( typeof( DecodeObjectImage ), new( MacEffectHandler.Images ) );
        entries.Add( typeof( LoadImage ), new( MacEffectHandler.Images ) );
        entries.Add( typeof( InstallImageAsset ), new( MacEffectHandler.Images ) );
        entries.Add( typeof( InstallBackgroundPixels ), new( MacEffectHandler.Images ) );
        entries.Add( typeof( InstallObjectPixels ), new( MacEffectHandler.Images ) );
    }

    private static void AddCaptureHandlers( Dictionary<Type, MacEffectDisposition> entries )
    {
        entries.Add( typeof( CaptureScreen ), new( MacEffectHandler.Capture ) );
        entries.Add( typeof( CaptureBackground ), new( MacEffectHandler.Freeze ) );
        entries.Add( typeof( InstallFrozenAsset ), new( MacEffectHandler.Frozen ) );
        entries.Add( typeof( SwitchFrozenDesktop ), new( MacEffectHandler.Frozen ) );
        entries.Add( typeof( PrepareRegionReview ), new( MacEffectHandler.Regions ) );
        entries.Add( typeof( PrepareReviewCuts ), new( MacEffectHandler.Regions ) );
        entries.Add( typeof( CaptureRegionObject ), new( MacEffectHandler.Regions ) );
        entries.Add( typeof( InsertReviewedRegion ), new( MacEffectHandler.Regions ) );
        entries.Add( typeof( ListWindows ), new( MacEffectHandler.Windows ) );
        entries.Add( typeof( SampleScreen ), new( MacEffectHandler.Sampling ) );
        entries.Add( typeof( RecognizeText ), new( MacEffectHandler.Recognition ) );
        entries.Add( typeof( StartScreenRecording ), new( MacEffectHandler.Recording ) );
        entries.Add( typeof( FinishScreenRecording ), new( MacEffectHandler.Recording ) );
        entries.Add( typeof( DiscardScreenRecording ), new( MacEffectHandler.Recording ) );
        entries.Add( typeof( AbandonScreenRecording ), new( MacEffectHandler.Recording ) );
    }

    /// <summary>Whether a command would only lead to a pending effect, so the host shows it as unavailable instead of running it.</summary>
    internal static bool IsPendingCommand( string command ) =>
        command is CommandNames.CopyAsMarkdown or CommandNames.SaveBoardMarkdown or CommandNames.PasteAsNotes;
}
