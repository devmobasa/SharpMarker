using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Pickers;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Sessions;
using ProtocolNames = SharpMarker.Interaction.Names.ProtocolNames;

namespace SharpMarker.Interaction.Runtime.Host;

internal sealed partial class InteractionRuntime
{
    private Outcome DispatchInput( InputEvent input )
    {
        if ( input is OperationProgress jobProgress )
        {
            State.Operations.History.Progress( jobProgress.Operation, jobProgress.Done, jobProgress.Total );

            return Outcome.Consumed;
        }

        if ( input is InputNotice notice )
        {
            State.Notices.Tell( notice.Feedback.Format( UiText ) );

            return Outcome.Consumed;
        }

        Held.Observe( input );
        if ( input is HeldTabChanged )
        {
            return Outcome.Consumed;
        }

        TrackDragModifiers( input );

        // Whichever surface takes a fresh Space press, the canvas's claim on an earlier one is over.
        if ( input is KeyEvent { Key: KeyCode.Space, Pressed: true, Repeat: false } )
        {
            Canvas.ForgetSpaceClaim( );
        }

        if ( input is FocusChanged { Gained: false } )
        {
            Styles.Active?.Cancel( );
        }

        if ( input is Tick tick )
        {
            ViewMotion.Tick( tick.Timestamp );
            State.Notices.Expire( tick.Timestamp );
            NoteProgressSurfaces( );
            var eyedropperExpired = State.Operations.NextDeadline <= tick.Timestamp && State.Operations.IsBusy( OperationSlot.ColorSample );
            var redactionExpired = State.Operations.NextDeadline <= tick.Timestamp && State.Operations.IsBusy( OperationSlot.RedactionFreeze );
            var expired = State.Operations.ExpireWithNotice( tick.Timestamp, UiText );
            var recording = expired.IsEmpty ? Outcome.Ignored : Recording.SettleExpiredRecording( );

            if ( State.Freeze.IsCaptureStranded )
            {
                State.Freeze.EndStrandedCapture( this );
            }

            var redactionFallback = redactionExpired && !State.Operations.IsBusy( OperationSlot.RedactionFreeze ) ? Redactions.Fail( ) : Outcome.Ignored;
            if ( eyedropperExpired && !State.Operations.IsBusy( OperationSlot.ColorSample ) )
            {
                State.Surfaces.Remove( new( SurfaceNames.Eyedropper ) );
            }

            RemoveFinishedProgress( );
            var text = TickTextRecognition( );
            RetireCopyFlash( );
            var outcome = Router.Route( input );

            return outcome
                .Combine( redactionFallback )
                .Combine( recording )
                .Combine( text )
                .Combine( expired.IsEmpty ? Outcome.Ignored : new( true, [.. expired.Select( id => new CancelOperation( id ) )] ) );
        }

        if ( input is AcquisitionFinished acquired )
        {
            return FinishAcquisition( acquired );
        }

        if ( input is Completed completed )
        {
            return Complete( completed.Operation, completed.Result );
        }

        return Router.Route( input );
    }

    /// <summary>The progress surfaces on the stack as a tick began, kept in a list of the runtime's so a tick copies nothing.</summary>
    private readonly List<IOperationSurface> _progress = [];

    private void NoteProgressSurfaces( )
    {
        _progress.Clear( );
        foreach ( var surface in State.Surfaces.Items )
        {
            if ( surface is IOperationSurface progress )
            {
                _progress.Add( progress );
            }
        }
    }

    /// <summary>Takes away the progress surfaces of the operations that are no longer under way.</summary>
    private void RemoveFinishedProgress( )
    {
        foreach ( var surface in _progress )
        {
            if ( !State.Operations.IsBusy( surface.Slot ) )
            {
                State.Surfaces.Remove( surface.Id );
            }
        }

        _progress.Clear( );
    }

    private Outcome FinishAcquisition( AcquisitionFinished acquired )
    {
        if ( !State.Operations.TryFinishChoosing( acquired.Operation, out var slot ) ||
             State
                 .Operations.CancelRequests( slot )
                 .Contains( acquired.Operation ) )
        {
            return Outcome.Consumed;
        }

        if ( slot is OperationSlot.Capture or OperationSlot.ShapeClipboard )
        {
            State.Surfaces.Remove( OperationSpecs.For( slot )
                .Surface );

            State.Surfaces.Push( new DeliverySurface( Operations, slot,
                 slot == OperationSlot.Capture ? CaptureDeliveryCaption : static text => text.RuntimeNotices.AddingImage ) );
        }

        return Outcome.Consumed;
    }

    private Outcome Shortcut( KeyEvent key )
    {
        ShortcutKey = key.Key;
        ShortcutTool = key.StylusTool;
        try
        {
            return RunShortcut( key );
        }
        finally
        {
            ShortcutKey = null;
            ShortcutTool = null;
        }
    }

    private Outcome RunShortcut( KeyEvent key )
    {
        var original = key.Mods;
        key = Commands.ResolveShapeDragKey( key, Canvas.HoldsShapeDrag && Text.Active is null && !Router.AcceptsText );
        if ( !Held.TryKeepShortcut( key, original ) )
        {
            return Outcome.Consumed;
        }

        var matches = Styles.Formatting.ActiveShortcuts( Commands.Matches( key ) );
        if ( matches.Count == 0 && Commands.Owners( key ).Count > 0 )
        {
            return Outcome.Consumed;
        }

        Availability? refusal = null;
        foreach ( var command in matches )
        {
            if ( !Styles.Formatting.AllowsShortcut( command, Router ) )
            {
                continue;
            }

            var availability = ScreenQuestion.CommandRestriction( this, command, UiText ) ?? command.CanRun( Context( command, key.Mods, null ) );
            if ( availability.Available )
            {
                return Execute( command.Name, mods: key.Mods, fromKey: true );
            }

            refusal ??= availability;
        }

        if ( Router.LimitsShortcuts )
        {
            if ( refusal is { } unavailable )
            {
                State.Notices.Tell( unavailable.Text ?? UiText.Refusals.Reasons[unavailable.Reason] );
            }

            return Outcome.Consumed;
        }

        if ( matches.Count == 0 ||
             matches.All( command => command.CanRun( Context( command, key.Mods, null ) )
                                         .Reason ==
                                     RefusalReason.SelectToolRequired ) )
        {
            return Outcome.Ignored;
        }

        return Execute( matches[0].Name, mods: key.Mods, fromKey: true );
    }

    internal Outcome ExecuteShortcut( string name ) =>
        SettleAfterChange( Router.RouteCommand( name, RunCommandShortcut, State.Notices.Tell, UiText.CommandRefusal ) );

    private Outcome RunCommandShortcut( string name )
    {
        var command = Commands.Get( name );
        if ( !Styles.Formatting.AllowsShortcut( command, Router ) )
        {
            return Outcome.Consumed;
        }

        return Execute( name, fromKey: true );
    }

    public Outcome ApplyConfiguration( AppConfig config, UiText? uiText = null )
    {
        if ( config.Toolbar.StrokeControls != ToolbarStrokeControls.Panel )
        {
            State.Surfaces.Remove( PenFeelSurface.SurfaceId );
        }

        var canceled = Router.CancelCapture( "Configuration changed" ).Combine( ApplyUiText( uiText ?? UiText ) );
        Styles.Active?.Cancel( );
        var normalized = StyleView.ReconcileHighlightRadius( ReferenceEquals( config, State.Config ) ? config : config.Normalize( ) );
        var tools = State.Session.Tools;
        var drawing = normalized.Drawing;
        var previous = State.Config.Drawing;
        var panned = State.Config.Boards.PanEnabled;

        InputHud.Trim( normalized.InputHud );
        if ( normalized.Overlay.SpotlightMagnification != State.Config.Overlay.SpotlightMagnification )
        {
            State.SpotlightMagnification = normalized.Overlay.SpotlightMagnification;
        }

        State.ReloadProfiles( normalized );

        // As with the profile, a reload that leaves the halo setting as it was keeps the halo chosen in the overlay.
        // The eraser's brush follows its setting the same way; the text halo's colour has no overlay choice, so it always follows it.
        var eraserShape = normalized.Drawing.EraserShape != State.Config.Drawing.EraserShape;
        if ( normalized.Drawing.StrokeHalo != State.Config.Drawing.StrokeHalo )
        {
            State.StrokeHalo = normalized.Drawing.StrokeHalo;
        }

        State.Config = normalized;
        Playback.RefreshReplaySettings( );
        if ( normalized.Ui.MotionReduced )
        {
            SettleVisualTransitions( );
        }

        if ( eraserShape )
        {
            State.EraserShape = SessionDefaults.StartingEraserShape( State.Config );
        }

        if ( normalized.Boards.PanEnabled != panned )
        {
            // Panning turned off shows the board from its start; turned on again, where it was moved to.
            canceled = canceled.Combine( Scenes.SyncBoardOffset( ) );
        }

        var overlay = ReconcileOverlayPreferences( );
        var styles = previous.MinThickness == drawing.MinThickness && previous.MaxThickness == drawing.MaxThickness
            ? tools.Styles
            : tools.Styles.ToImmutableDictionary( pair => pair.Key,
                pair => pair.Value with
                {
                    Width = previous.MinThickness != drawing.MinThickness || previous.MaxThickness != drawing.MaxThickness
                        ? Math.Clamp( pair.Value.Width, drawing.MinThickness, drawing.MaxThickness )
                        : pair.Value.Width
                } );

        var reloaded = tools.WithDrawingSettings( styles,
            tools.Text with
            {
                Family = drawing.FontFamily == previous.FontFamily ? tools.Text.Family : drawing.FontFamily,
                Size = drawing.FontSize == previous.FontSize ? tools.Text.Size : drawing.FontSize
            }, drawing.MinThickness, drawing.MaxThickness,
            drawing.SmoothingPasses == previous.SmoothingPasses ? tools.SmoothingPasses : drawing.SmoothingPasses );

        Publisher.Publish( State.Session with
        {
            Tools = reloaded with { StampSize = drawing.StampSize == previous.StampSize ? tools.StampSize : drawing.StampSize }
        } );

        Commands = new( normalized, UiText.Commands, UiText.Drag, _chordGroups );

        // Presenter may choose a tool; reconcile after publishing the drawing settings so that choice survives the reload.
        overlay = overlay.Combine( Presenter.Reconcile( ) );

        foreach ( var capture in State.Surfaces.Items.OfType<ShortcutCaptureSurface>( ) )
        {
            capture.RefreshBindings( );
        }

        ToolbarCommands.RestoreToolbar( normalized.Toolbar );
        Onboarding.Reconfigure( );
        Decisions.ObserveSessionLimits( start: true );

        return SettleAfterChange( canceled.Combine( overlay ), flushHighlightSave: false );
    }

    public Availability Availability( string name, object? value, UiText text )
    {
        var command = Commands.Get( name );

        return ScreenQuestion.CommandRestriction( this, command, text ) ?? command.CanRun( Context( command, value, NotRun, text ) );
    }

    Outcome ICommandRunner.Execute( string name, object? value ) => Execute( name, value );

    Outcome ICommandRunner.ApplyConfiguration( AppConfig config ) => ApplyConfiguration( config );

    Outcome ICommandRunner.RememberOverlay<T>( OverlayPreference<T> preference, T value ) => RememberOverlay( preference, value );

    /// <param name="slow">Run the long way, from the toolbar, a panel such as the palette or a menu, or the radial menu: such runs count towards a tip.</param>
    /// <remarks>However a command ends, refused or not, everything settles after what it changed, such as a notice widening the status line.</remarks>
    public Outcome Execute( string name, object? value = null, Modifiers mods = Modifiers.None, Point2? anchor = null, bool fromPalette = false,
        bool fromKey = false, bool slow = false )
    {
        Actions++;

        return SettleAfterChange( ScreenQuestion.RefuseCommand( this, name ) ?? RunCommand( name, value, mods, anchor, fromPalette, fromKey, slow ) );
    }

    private Outcome RunCommand( string name, object? value, Modifiers mods, Point2? anchor, bool fromPalette, bool fromKey, bool slow )
    {
        // A command stops a playback first, so it finds the drawing whole after a replay; saving a replay needs the replay it saves.
        var keeps = name is CommandNames.FocusNextOutput or CommandNames.FocusPrevOutput or CommandNames.ExportReplayMp4 or CommandNames.ExportReplayGif;
        var stopped = keeps ? Outcome.Ignored : Playback.Stop( );
        stopped = stopped.Combine( Scenes.EndTouchForViewCommand( name ) );
        if ( name is CommandNames.Undo or CommandNames.Redo or CommandNames.UndoAll or CommandNames.RedoAll && ImageCrop is not null )
        {
            return stopped.Combine( FinishImageCrop( false ) );
        }

        var command = Commands.Get( name );
        var before = !StyleView.IsHighlightRadiusStep( command.Name ) && !Styles.RequiresTextStyleAdmission( name, value ) &&
                     (command.Specification.CategoryId == CommandGroups.Style ||
                      name.StartsWith( ProtocolNames.SetSelection, StringComparison.Ordinal ) ||
                      name.StartsWith( ProtocolNames.SetDrawing, StringComparison.Ordinal ) ||
                      name == CommandNames.OpenSelectionProperties)
            ? Canvas.FinishBend( )
            : Outcome.Ignored;

        var context = Context( command, mods, anchor, value, fromKey );
        var availability = command.CanRun( context );
        if ( !availability.Available )
        {
            TellUnavailable( name, availability );

            return stopped.Combine( Outcome.Consumed );
        }

        if ( fromPalette )
        {
            TellPaletteRun( command );
        }

        var undone = UndoDepth;
        var result = stopped
            .Combine( before )
            .Combine( command.Run( context, value ) );

        DescribeActivityRequests( result, command );
        Onboarding.Used( command, slow, fromPalette );

        // Undo meets the tour's goal only when history went back: one that only cancels a stroke in progress does not.
        if ( command.Name is CommandNames.Undo or CommandNames.UndoAll && UndoDepth < undone )
        {
            Onboarding.Meet( TourGoal.Undo );
        }

        // Hiding meets the tour's last goal only when the overlay does hide: an exit refused, as just after typing, does not.
        if ( command.Name == CommandNames.Exit && result.Effects.Any( effect => effect is Exit ) )
        {
            Onboarding.Meet( TourGoal.Hide );
        }

        if ( command.Specification.CategoryId == CommandGroups.Toolbar )
        {
            Toolbar.Refresh( );
        }

        if ( fromPalette && command.Specification.Exposure.HasFlag( CommandVisibility.Palette ) )
        {
            PaletteHistory.NotePaletteCommand( command.Id );
        }

        return result;
    }
}
