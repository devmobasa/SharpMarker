using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Recording;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

internal sealed partial class InteractionRuntime
{
    private LayoutContext? _layoutContext;

    /// <summary>
    /// The frame: what every surface shows, as the entry points settled it. Only the dodges move with the frame's time, as their slides go
    /// on between ticks and something changed outside an input or a command, such as a notice told from outside, may have moved chrome over
    /// a contact. Building a frame twice builds the same frame.
    /// </summary>
    public ImmutableArray<DisplayNode> Build( )
    {
        SettleDodges( );
        var builder = _displayBuilder;
        builder.Clear( );
        builder.ChromeLanguage = UiText.Language;
        var recording = State.RecordingStage.HidesChrome;
        var layout = _layoutContext;
        if ( layout is null || layout.Viewport != State.Viewport.Size )
        {
            _layoutContext = layout = new( State.Viewport.Size );
        }

        var showPortalPurpose = State.Recording == RecordingPhase.Starting && State.Notices.Kind == NoticeKind.RecordingPortalPurpose;
        FrameSurfaces.Add( State.Surfaces, builder, layout, recording, showPortalPurpose, Passthrough.Question.ChipOnly );
        if ( !recording && !Passthrough.Question.ChipOnly )
        {
            BuildDragToolHint( builder );
            TouchInput.BuildLongPress( builder );
        }

        return builder.Build( );
    }

    public TimeSpan? NextDelay( )
    {
        long? earliest = null;
        var now = State.Clock.Timestamp;
        var surfaces = State.Surfaces.Items;
        for ( var index = 0; index < surfaces.Count; index++ )
        {
            InteractionClock.IncludeDeadline( ref earliest, surfaces[index].NextDeadline( now ) );
        }

        InteractionClock.IncludeDeadline( ref earliest, State.Operations.NextDeadline );
        InteractionClock.IncludeDeadline( ref earliest, Deadlines.Earlier( State.Notices.Deadline, StyleView.HighlightSaveDeadline ) );
        InteractionClock.IncludeDeadline( ref earliest, ViewMotion.Deadline );
        InteractionClock.IncludeDeadline( ref earliest, Playback.Deadline );
        InteractionClock.IncludeDeadline( ref earliest, HoldHints.Deadline );
        InteractionClock.IncludeDeadline( ref earliest, Dodges.NextDeadline );
        InteractionClock.IncludeDeadline( ref earliest, TouchInput.Deadline );

        return State.Clock.DelayUntil( earliest );
    }

    internal Outcome DecodeBackground( AssetId asset )
    {
        var admission = State.Operations.Admit( OperationSlot.BackgroundDecode, UiText.Operations );

        return new( true, [
            .. admission.Canceled.Select( id => ( Effect ) new CancelOperation( id ) ),
            new DecodeBackgroundImage( admission.Id, asset, State.Session )
        ] );
    }

    private Outcome CompleteRecordingStart( OperationCompletion<RecordingBegun> completion )
    {
        if ( completion.TryGetValue( out _ ) )
        {
            return Recording.RecordingStarted( );
        }

        Recording.RecordingOver( );

        return Fallback( OperationSlot.RecordingStart, completion );
    }

    private Outcome CompleteRecordingFinish( OperationCompletion<OperationMessage> completion, OperationId operation )
    {
        Recording.RecordingOver( );

        return CompleteMessage( OperationSlot.RecordingFinish, completion, operation );
    }

    /// <summary>A new board at the end, opened on its first page. The pages fit the view, as an imported page does.</summary>
    private Outcome CompletePdfImport( OperationCompletion<ImportedPdf> completion )
    {
        if ( !completion.TryGetValue( out var imported ) )
        {
            return Fallback( OperationSlot.PdfImport, completion );
        }

        State.Surfaces.Remove( OperationSpecs.For( OperationSlot.PdfImport )
            .Surface );

        var viewport = State.Viewport with { Offset = default };
        var view = Rect2.FromPoints( viewport.ToScene( new( 0, 0 ) ), viewport.ToScene( new( viewport.Size.Width, viewport.Size.Height ) ) );
        var pages = imported
            .Pages.Select( page => page.Asset )
            .ToArray( );

        var edit = ImageSceneEdits.ImportBoard( Text.PreparedSession( ), imported.Name, pages, State.Kinds, view, State.Config.Boards.MaxCount );
        if ( !edit.Success )
        {
            Publisher.TellRefusal( edit.Refusal );

            return Outcome.With( new ReleaseOperationResult( completion ) );
        }

        var board = State.Session.Document.ActiveBoard;
        var shown = edit.Value.Document.PagesOf( edit.Value.Document.Active.Board ).Count( );
        var finished = Scenes.FinishForSceneChange( );
        edit = ImageSceneEdits.ImportBoard( State.Session, imported.Name, pages, State.Kinds, view, State.Config.Boards.MaxCount );
        if ( !Publisher.Publish( edit.Value, PublicationIntent.AdmittedContent ) )
        {
            return finished.Combine( Outcome.With( new ReleaseOperationResult( completion ) ) );
        }

        Scenes.Arrived( board );
        State.Notices.Tell( UiText.RuntimeNotices.ImportedPdf( imported.Name, shown, imported.LeftOut + imported.Pages.Length - shown ) );
        var outcome = finished.Combine( Scenes.RefreshForScene( ) );
        foreach ( var page in imported.Pages.Take( shown ) )
        {
            outcome = outcome.Combine( Outcome.With( new InstallImageAsset( page.Asset.Id, page.Png ) ) );
        }

        return outcome;
    }

    private bool IsRetriedImageReferenced( ImportedImage imported )
    {
        if ( imported.AnySessionReference )
        {
            if ( !State.Session.Document.Assets.TryGetValue( imported.Asset.Id, out var current ) || current != imported.Asset )
            {
                return false;
            }

            var referenced = ImageSceneEdits.ReferencedAssets( State.Session, State.Kinds );

            return referenced.Contains( imported.Asset.Id );
        }

        if ( imported.ObjectAsset )
        {
            return State.Scene.Shapes.Any( shape => State.Kinds
                .For( shape )
                .Inspect( shape, State.Session.Document.Assets ).Assets
                .Contains( imported.Asset.Id ) );
        }

        return State.Scene.Background is ImageBackground background && background.Asset == imported.Asset.Id;
    }

    private Outcome CompleteImport( OperationCompletion<ImportedImage> completion )
    {
        if ( !completion.TryGetValue( out var imported ) )
        {
            return Fallback( OperationSlot.Import, completion );
        }

        State.Surfaces.Remove( OperationSpecs.For( OperationSlot.Import )
            .Surface );

        if ( imported.ExistingScene is { } existing )
        {
            if ( State.Scene.Id != existing || !IsRetriedImageReferenced( imported ) )
            {
                return Outcome.With( new ReleaseOperationResult( completion ) );
            }

            State.Notices.Tell( imported.ObjectAsset ? UiText.RuntimeNotices.ImageReloaded : UiText.RuntimeNotices.PageImageReloaded );

            return Outcome.With( new InstallImageAsset( imported.Asset.Id, imported.Png ) );
        }

        // The new scene shows the image, which never moves as a board does, so it fits the view the scene will have.
        var viewport = State.Viewport with { Offset = default };
        var view = Rect2.FromPoints( viewport.ToScene( new( 0, 0 ) ), viewport.ToScene( new( viewport.Size.Width, viewport.Size.Height ) ) );
        var edit = ImageSceneEdits.Import( Text.PreparedSession( ), imported.Asset, imported.Name, State.Kinds, view, State.Config.Boards.MaxCount );
        if ( !edit.Success )
        {
            Publisher.TellRefusal( edit.Refusal );

            return Outcome.With( new ReleaseOperationResult( completion ) );
        }

        var finished = Scenes.FinishForSceneChange( );
        edit = ImageSceneEdits.Import( State.Session, imported.Asset, imported.Name, State.Kinds, view, State.Config.Boards.MaxCount );
        var board = State.Session.Document.ActiveBoard;
        if ( !Publisher.Publish( edit.Value, PublicationIntent.AdmittedContent ) )
        {
            return finished.Combine( Outcome.With( new ReleaseOperationResult( completion ) ) );
        }

        Scenes.Arrived( board );
        State.Notices.Tell( UiText.RuntimeNotices.Imported( State.Scene.Name ) );

        return finished
            .Combine( Scenes.RefreshForScene( ) )
            .Combine( Outcome.With( new InstallImageAsset( imported.Asset.Id, imported.Png ) ) );
    }
}

file static class FrameSurfaces
{
    internal static void Add( SurfaceStack surfaces, DisplayListBuilder builder, LayoutContext layout, bool recording, bool showPortalPurpose, bool chipOnly )
    {
        if ( chipOnly )
        {
            surfaces.Find<PassthroughChipSurface>( )?.Build( builder, layout );

            return;
        }

        foreach ( var surface in surfaces.Items )
        {
            if ( recording && surface is not CanvasSurface && !(showPortalPurpose && surface is StatusBarSurface) )
            {
                continue;
            }

            // Chrome that dodges a stroke is drawn where it is hit: its nodes take its shift.
            builder.Offset = surface.Shift;
            builder.CoordinateScale = surface.CoordinateScale;
            if ( recording && surface is CanvasSurface canvas )
            {
                canvas.Build( builder, layout, recording: true );
            }
            else
            {
                surface.Build( builder, layout );
            }
        }

        builder.Offset = default;
        builder.CoordinateScale = 1;
    }
}
