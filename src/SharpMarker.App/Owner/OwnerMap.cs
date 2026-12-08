using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Interaction.Sessions;

namespace SharpMarker.App;

/// <summary>The collaborator that runs an Interaction effect or takes an owner result on Linux.</summary>
internal enum EffectOwner
{
    Showing, Desktop, Sessions, Settings, Capture, Content, Application
}

/// <summary>
/// Which collaborator owns each effect and each owner result. The owner offers an effect to its participants in order and then runs it
/// itself, and hands a result to the participant that takes it; this map does not dispatch anything. It states the rule
/// <see cref="IOwnerParticipant"/> relies on, that every effect and result type belongs to exactly one owner, and a test keeps it equal to
/// every concrete type, so a new effect with no owner fails the test instead of telling a user "feature unavailable".
/// </summary>
internal static partial class OwnerMap
{
    internal static IReadOnlyDictionary<Type, EffectOwner> Effects { get; } = new Dictionary<Type, EffectOwner>
    {
        [typeof( Exit )] = EffectOwner.Showing,
        [typeof( FocusOutput )] = EffectOwner.Showing,
        [typeof( SetCursor )] = EffectOwner.Showing,
        [typeof( EnableTextInput )] = EffectOwner.Showing,
        [typeof( CheckForUpdates )] = EffectOwner.Desktop,
        [typeof( CopyDebugInfo )] = EffectOwner.Desktop,
        [typeof( LaunchAbout )] = EffectOwner.Desktop,
        [typeof( LaunchConfigurator )] = EffectOwner.Desktop,
        [typeof( LaunchTrayLink )] = EffectOwner.Desktop,
        [typeof( TrayLinkFinished )] = EffectOwner.Desktop,
        [typeof( OpenCaptureDirectory )] = EffectOwner.Desktop,
        [typeof( SetupBackgroundMode )] = EffectOwner.Desktop,
        [typeof( DismissRecoveries )] = EffectOwner.Sessions,
        [typeof( SaveSession )] = EffectOwner.Sessions,
        [typeof( SessionFileAccepted )] = EffectOwner.Sessions,
        [typeof( SessionFileRequest )] = EffectOwner.Sessions,
        [typeof( ChangeInterfaceLanguage )] = EffectOwner.Settings,
        [typeof( SaveConfiguration )] = EffectOwner.Settings,
        [typeof( SaveOverlayPreferences )] = EffectOwner.Settings,
        [typeof( SavePaletteRecents )] = EffectOwner.Settings,
        [typeof( SaveStyleLibrary )] = EffectOwner.Settings,
        [typeof( SaveToolbar )] = EffectOwner.Settings,
        [typeof( AbandonScreenRecording )] = EffectOwner.Capture,
        [typeof( CaptureBackground )] = EffectOwner.Capture,
        [typeof( CaptureRegionObject )] = EffectOwner.Capture,
        [typeof( CaptureScreen )] = EffectOwner.Capture,
        [typeof( ClearFrozenAsset )] = EffectOwner.Capture,
        [typeof( DeliverReview )] = EffectOwner.Capture,
        [typeof( DiscardScreenRecording )] = EffectOwner.Capture,
        [typeof( ExportCanvas )] = EffectOwner.Capture,
        [typeof( FinishScreenRecording )] = EffectOwner.Capture,
        [typeof( ImportPdfFile )] = EffectOwner.Capture,
        [typeof( InsertReviewedRegion )] = EffectOwner.Capture,
        [typeof( InstallFrozenAsset )] = EffectOwner.Capture,
        [typeof( ListWindows )] = EffectOwner.Capture,
        [typeof( PrepareRegionReview )] = EffectOwner.Capture,
        [typeof( PrepareReviewCuts )] = EffectOwner.Capture,
        [typeof( RecognizeText )] = EffectOwner.Capture,
        [typeof( SampleScreen )] = EffectOwner.Capture,
        [typeof( SaveBoardMarkdown )] = EffectOwner.Capture,
        [typeof( SavePdf )] = EffectOwner.Capture,
        [typeof( SaveReplay )] = EffectOwner.Capture,
        [typeof( SaveSvg )] = EffectOwner.Capture,
        [typeof( StartReviewPreparation )] = EffectOwner.Capture,
        [typeof( StartScreenRecording )] = EffectOwner.Capture,
        [typeof( SwitchFrozenDesktop )] = EffectOwner.Capture,
        [typeof( ClipboardRead )] = EffectOwner.Content,
        [typeof( ClipboardWrite )] = EffectOwner.Content,
        [typeof( CopyShapes )] = EffectOwner.Content,
        [typeof( ColorClipboardRead )] = EffectOwner.Content,
        [typeof( CopyMarkdown )] = EffectOwner.Content,
        [typeof( ReadPaste )] = EffectOwner.Content,
        [typeof( ReadTextClipboard )] = EffectOwner.Content,
        [typeof( TextClipboardWrite )] = EffectOwner.Content,
        [typeof( DecodeBackgroundImage )] = EffectOwner.Content,
        [typeof( DecodeObjectImage )] = EffectOwner.Content,
        [typeof( InsertImageFile )] = EffectOwner.Content,
        [typeof( InstallBackgroundPixels )] = EffectOwner.Content,
        [typeof( InstallImageAsset )] = EffectOwner.Content,
        [typeof( InstallObjectPixels )] = EffectOwner.Content,
        [typeof( LoadImage )] = EffectOwner.Content,
        [typeof( OpenFileDialog )] = EffectOwner.Content,
        [typeof( CancelOperation )] = EffectOwner.Application,
        [typeof( OpenFolder )] = EffectOwner.Application,
        [typeof( RefusedOperationResult )] = EffectOwner.Application,
        [typeof( ReleaseOperationResult )] = EffectOwner.Application,
        [typeof( SaveOnboarding )] = EffectOwner.Application
    };
}
