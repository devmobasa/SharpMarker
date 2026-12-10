using System.Collections.Frozen;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview;

internal enum MacEffectHandler
{
    Preferences, Clipboard, Images, PdfImport, Shapes, Canvas, Vector, Replay, Capture, Sessions, Companion, Launch, Folder, Release, RefusedResult,
    Hide, Cursor, Cancel, TextInput, Frozen, Freeze, Regions, Windows, Sampling, Recognition, Recording, TrayResult, Host, Pending
}

/// <summary>A feature the Mac host does not offer yet: the name a user knows it by, and the adapter it waits for.</summary>
internal sealed record MacPendingFeature( string Name, string Stage );

internal sealed record MacEffectDisposition( MacEffectHandler Handler, MacPendingFeature? Pending = null );

internal sealed record MacFeatureUnavailable( MacPendingFeature Feature, OperationId? Operation )
{
    internal string Text => $"{Feature.Name} is unavailable on Mac yet ({Feature.Stage}).";
}

/// <summary>The complete Mac effect boundary. The same explicit table drives dispatch and the engine coverage contract.</summary>
internal sealed class PreviewEffectExecutor( PreviewSession session )
{
    internal static IReadOnlyDictionary<Type, MacEffectDisposition> Coverage { get; } = CreateCoverage( );

    internal void Execute( Effect effect )
    {
        if ( effect is ReadPaste { AsNotes: true } )
        {
            session.Unavailable( effect, NotesPaste );

            return;
        }

        if ( !Coverage.TryGetValue( effect.GetType( ), out var disposition ) )
        {
            throw new InvalidOperationException( "No Mac disposition for engine effect: " + effect.GetType( ).Name );
        }

        if ( disposition.Pending is { } pending )
        {
            session.Unavailable( effect, pending );

            return;
        }

        session.ExecuteHostEffect( effect, disposition.Handler );
    }

    private static FrozenDictionary<Type, MacEffectDisposition> CreateCoverage( )
    {
        var entries = new Dictionary<Type, MacEffectDisposition>( );
        AddHandled( entries );
        AddCanvasHandlers( entries );
        AddImageHandlers( entries );
        AddCaptureHandlers( entries );
        entries.Add( typeof( SetupBackgroundMode ), new( MacEffectHandler.Pending, new( "Background mode setup", "Linux background integration" ) ) );
        entries.Add( typeof( CopyMarkdown ), new( MacEffectHandler.Pending, new( "Copy as Markdown", "Markdown clipboard adapter" ) ) );
        entries.Add( typeof( SaveBoardMarkdown ), new( MacEffectHandler.Pending, new( "Save board as Markdown", "board Markdown export adapter" ) ) );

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

    private static readonly MacPendingFeature NotesPaste = new( "Paste as notes", "notes clipboard adapter" );
}
