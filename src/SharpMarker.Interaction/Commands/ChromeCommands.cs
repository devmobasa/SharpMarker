using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Boards;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Menus;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Pickers;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Interaction.Sessions;
using ConfigTokens = global::SharpMarker.Config;
using DomainTokens = global::SharpMarker.Domain;
using ProtocolNames = SharpMarker.Interaction.Names.ProtocolNames;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Commands;

internal sealed partial class ChromeCommands
{
    private readonly InteractionRuntime _owner;

    internal ChromeCommands( InteractionRuntime owner ) => _owner = owner;

    private AppState State => _owner.State;

    private InputRouter Router => _owner.Router;

    private CommandCatalog Commands => _owner.Commands;

    /// <summary>A toolbar cycled to Hidden shows nothing, so the toggle shows it, as its "Show toolbar" label says.</summary>
    private Outcome ToggleToolbar( )
    {
        var toolbar = State.Toolbar;
        State.Toolbar = toolbar with
        {
            Visible = !ToolbarShown,
            Display = toolbar.Display == ToolbarDisplay.Hidden ? ToolbarDisplay.Full : toolbar.Display
        };

        TellThePaletteStays( );

        return SaveToolbarState( );
    }

    private Outcome CycleToolbarDisplay( )
    {
        var toolbar = State.Toolbar;
        State.Toolbar = toolbar with { Visible = true, Display = ( ToolbarDisplay ) ((( int ) toolbar.Display + 1) % 3) };
        TellThePaletteStays( );

        return SaveToolbarState( );
    }

    private Outcome FocusToolbar( )
    {
        State.Toolbar = State.Toolbar with { Visible = true, Display = ToolbarDisplay.Full };
        var surface = _owner.Toolbar;
        if ( !State.Surfaces.Contains( surface.Id ) )
        {
            State.Surfaces.Push( surface );
        }

        surface.Refresh( );
        surface.FocusFirst( );

        return SaveToolbarState( );
    }

    private Outcome ChooseLayout( ToolbarLayout layout )
    {
        State.Toolbar = State.Toolbar with { Layout = layout };

        return SaveToolbarState( );
    }

    private Outcome ResetToolbarPosition( )
    {
        State.Toolbar = State.Toolbar with { PositionX = 0.5f, PositionY = 0 };

        return SaveToolbarState( );
    }

    /// <summary>Keeps the text being typed and saves the toolbar as it is now.</summary>
    private Outcome SaveToolbarState( ) => _owner
        .Text.FinishText( keep: true, exit: false )
        .Combine( Outcome.With( new SaveToolbar( State.Toolbar ) ) );

    /// <summary>Hiding the toolbar is when people lose their way in, so it says where everything still is.</summary>
    private void TellThePaletteStays( )
    {
        if ( !ToolbarShown && Key( CommandNames.OpenCommandPalette ) is { } key )
        {
            _owner.Results.HiddenChrome( CommandNames.ToggleToolbar, _owner.UiText.ChromeNotices.EverythingIsInThePalette( key ) );
        }
    }

    /// <summary>Switches a presentation pointer. Laser and Spotlight give up the Select tool for the Pen.</summary>
    internal Outcome TogglePointer( PresentationMode mode )
    {
        _owner.Presenter.NotePointerChoice( );
        var choice = _owner.TemporaryEraser.EndChoice( );
        if ( _owner.Passthrough.LightMode )
        {
            _owner.Passthrough.Tools.Chose( tool: false );
        }

        var result = choice.Combine( _owner.EndInProgress( InProgress.Text | InProgress.Capture, "Presentation mode", keepText: false, exitText: true ) );
        if ( mode != PresentationMode.Highlight && State.Session.Tools.CurrentTool == Tool.Select )
        {
            _owner.Publisher.Publish( State.Session with { Tools = State.Session.Tools with { CurrentTool = Tool.Pen } } );
            _owner.Publisher.Select( [] );
        }

        _owner.Canvas.Presentation.Toggle( mode );
        SpotlightFeedback( );

        return result.Combine( Outcome.Consumed );
    }

    /// <summary>Click highlights turned off or on by hand stay that way when Presenter mode ends.</summary>
    private Outcome ToggleClicks( )
    {
        _owner.Presenter.ChoseClicks( );
        _owner.Canvas.Presentation.ToggleClicks( );

        return _owner.RememberOverlay( OverlayPreference.ClickHighlights, _owner.Canvas.Presentation.Clicks );
    }

    /// <summary>
    /// The halo around ink on or off for this run: on, it is the configured halo, or Auto when the configuration has none; the drawing and its
    /// ink never change, only how they are shown and exported.
    /// </summary>
    private Outcome ToggleSmartGuides( )
    {
        var on = !State.Config.Drawing.SmartGuides;
        State.Config = State.Config with { Drawing = State.Config.Drawing with { SmartGuides = on } };
        State.Notices.Tell( on ? _owner.UiText.ChromeNotices.SmartGuidesOn : _owner.UiText.ChromeNotices.SmartGuidesOff );

        return Outcome.With( new SaveConfiguration( State.Config ) );
    }

    private Outcome ToggleStrokeHalo( )
    {
        var configured = State.Config.Drawing.StrokeHalo;
        State.StrokeHalo = State.StrokeHalo != StrokeHalo.Off ? StrokeHalo.Off : configured == StrokeHalo.Off ? StrokeHalo.Auto : configured;
        State.Notices.Tell( State.StrokeHalo switch
        {
            StrokeHalo.On => _owner.UiText.ChromeNotices.HaloOnEveryStrokeAndShape,
            StrokeHalo.Auto => _owner.UiText.ChromeNotices.HaloWhereInkIsHardToSee,
            _ => _owner.UiText.ChromeNotices.HaloAroundInkOff
        } );

        return Outcome.Consumed;
    }

    private Outcome ToggleStatusBar( )
    {
        State.StatusVisible = !State.StatusVisible;

        return _owner.RememberOverlay( OverlayPreference.StatusBar, State.StatusVisible );
    }

    private Outcome ToggleFloatingBadge( )
    {
        State.FloatingBadgeVisible = !State.FloatingBadgeVisible;
        var text = _owner.UiText.ChromeNotices;
        State.Notices.Tell( State.FloatingBadgeVisible ? text.FloatingBoardPageBadgeOn : text.FloatingBoardPageBadgeOff );

        return _owner.RememberOverlay( OverlayPreference.FloatingBadge, State.FloatingBadgeVisible );
    }

    /// <summary>Wayscriber's remembered zoom chip toggle: the zoom moves to the status line, or the corner badge when that is hidden.</summary>
    private Outcome ToggleZoomPill( )
    {
        State.ZoomPillVisible = !State.ZoomPillVisible;
        State.Notices.Tell( State.ZoomPillVisible ? _owner.UiText.ChromeNotices.ZoomPillOn : _owner.UiText.ChromeNotices.ZoomPillOff );

        return _owner.RememberOverlay( OverlayPreference.ZoomPill, State.ZoomPillVisible );
    }

    private Outcome ToggleHelp( bool quick )
    {
        var previous = State
            .Surfaces.Items.OfType<CommandPanelSurface>( )
            .FirstOrDefault( surface => surface.Id.Value == SurfaceNames.Help );

        if ( previous is not null && previous.Quick == quick )
        {
            State.Surfaces.Remove( previous.Id );

            return Outcome.Consumed;
        }

        return OpenContextSurface( new CommandPanelSurface( _owner.Palette, "help", _owner.Held.Pointer, quick ) );
    }

    /// <summary>Keyboard and command paths toggle a context surface; opening one closes every other context surface.</summary>
    internal Outcome TogglePanel( string name, Rect2? opener = null )
    {
        if ( State.Surfaces.Remove( new SurfaceId( name ) ) )
        {
            return Outcome.Consumed;
        }

        ISurface surface = name switch
        {
            ActivitySurface.Name => new ActivitySurface( _owner.Panels ),
            TokenNames.Sessions => new SessionPanelSurface( _owner.Sessions ),
            TokenNames.Boards => new BoardsPanelSurface( _owner.BoardsPanel ),
            TokenNames.Properties => new PropertiesSurface( _owner.Widgets, SelectionAnchor( ) ),
            TokenNames.Fonts => new FontPickerSurface( _owner.Panels, _owner.PickerAnchor( opener ), _owner.PickerCandidates, _owner.PickerLine ),
            TokenNames.Menu => new ContextMenuSurface( _owner.Panels, _owner.Held.Pointer ),
            _ => new CommandPanelSurface( _owner.Palette, name, _owner.Held.Pointer )
        };

        return OpenContextSurface( surface );
    }

    /// <summary>
    /// A secondary press asks for the context under the pointer: Properties for an object, opened or moved to the pointer and
    /// never toggled closed, otherwise the canvas menu. Either way it is the only context surface left open.
    /// </summary>
    internal Outcome OpenContextAt( Point2 position, bool onObject ) =>
        onObject ? OpenProperties( position ) : OpenContextSurface( new ContextMenuSurface( _owner.Panels, position ) );

    /// <summary>Opens the board editor for a board, the shown one unless another is named, closing every other context surface.</summary>
    internal Outcome OpenBoardEditor( BoardId? board )
    {
        var document = State.Session.Document;

        return document.FindBoard( board ?? document.ActiveBoard.Id ) is { } edited
            ? OpenContextSurface( new BoardEditorSurface( _owner.Widgets, _owner.BoardEditing, edited ) )
            : Outcome.Consumed;
    }

    /// <summary>Opens Properties for the selection, replacing an open one, at an anchor or else beside the selection.</summary>
    internal Outcome OpenProperties( Point2? anchor = null ) =>
        OpenContextSurface( new PropertiesSurface( _owner.Widgets, anchor ?? SelectionAnchor( ) ) );

    /// <summary>
    /// The single path through which the menu, Properties, palette, help, the boards panel, sessions panel and toolbar popups open, so
    /// opening any one of them closes the others. A menu or the board editor goes over the boards panel instead: while that panel is open,
    /// only it opens them, and it is there again once they close.
    /// </summary>
    internal Outcome OpenContextSurface( ISurface surface )
    {
        if ( State.ChromeMode == ChromeMode.Recording )
        {
            return Outcome.Consumed;
        }

        State.Surfaces.Remove( PageTransitionSurface.SurfaceId );
        CloseContextSurfaces( surface is ContextMenuSurface or BoardEditorSurface ? BoardsPanelSurface.SurfaceId : null );
        State.Surfaces.Push( surface );

        return Outcome.Consumed;
    }

    internal void CloseContextSurfaces( SurfaceId? keep = null )
    {
        foreach ( var surface in State
                     .Surfaces.Items.Where( item => item.Traits.HasFlag( SurfaceTraits.Context ) && item.Id != keep )
                     .ToArray( ) )
        {
            State.Surfaces.Remove( surface.Id );
        }
    }

    /// <summary>
    /// Properties describe the selection. With nothing selected they stay open only for a tool that shows its own settings there
    /// (the eraser's mode and pixel width); otherwise they close instead of showing dead, disabled rows.
    /// </summary>
    internal void CloseStaleProperties( )
    {
        if ( State.Selection.IsEmpty && State.Session.Tools.CurrentTool != Tool.Eraser )
        {
            State.Surfaces.Remove( new( SurfaceNames.Properties ) );
        }
    }

    private Point2 SelectionAnchor( )
    {
        var bounds = State.Kinds.SelectionBounds( State.Scene.Shapes.Where( shape => State.Selection.Contains( shape.Id ) ), State.ShapeContext );

        return bounds is { } selection ? State.Viewport.ToScreen( new Point2( selection.Right, selection.Top ) ) : _owner.Held.Pointer;
    }

    /// <summary>
    /// Asks for a name. A <paramref name="required"/> one is not given up by Enter on an empty field: the prompt stays and says a name needs a
    /// character.
    /// </summary>
    internal Outcome OpenPrompt( string name, string hint, Func<string, Outcome> accepted, Func<string, bool>? validate = null, bool acceptOutside = true,
        bool required = false, bool announce = true )
    {
        if ( announce )
        {
            State.Notices.Tell( hint );
        }

        var prompt = new PromptSurface( _owner.Prompts, name, accepted, validate, acceptOutside, required );
        State.Surfaces.Push( prompt );

        return Outcome.With( new EnableTextInput( prompt.Bounds ) );
    }

    internal Outcome OpenInlinePrompt( string name, string hint, InlinePrompt inline, Func<string, Outcome> accepted )
    {
        State.Notices.Tell( hint );
        var prompt = new PromptSurface( _owner.Prompts, name, accepted, acceptOutside: false, inline: inline );
        State.Surfaces.Push( prompt );

        return Outcome.With( new EnableTextInput( prompt.Bounds ) );
    }

    internal Outcome SaveLibraryPrompt( bool palette ) => OpenPrompt( palette ? ProtocolNames.PaletteName : ProtocolNames.PresetName,
        _owner.UiText.ChromeNotices.EnterANameEnterSavesEscapeCancels, name => SaveLibrary( palette, name ),
        announce: palette || State.StyleLibrary.PresetToasts );

    internal Outcome SaveLibrary( bool palette, string name )
    {
        if ( !_owner.StyleLibraryAvailable )
        {
            State.Notices.Tell( _owner.UiText.ChromeNotices.StyleLibraryPersistenceIsNotAvailableYet );

            return Outcome.Consumed;
        }

        name = name.Trim( );
        if ( name.Length is < 1 or > 64 )
        {
            return Outcome.Consumed;
        }

        if ( palette )
        {
            var item = State.StyleLibrary.Palettes[State.StyleLibrary.ChosenPalette] with { Name = name };
            State.StyleLibrary.Keep( item );
        }
        else
        {
            var selected = State.Scene.Shapes.FirstOrDefault( shape => shape.Id == State.Primary );
            var style = selected?.Style ?? State.Session.Tools.StyleFor( State.Session.Tools.CurrentTool );
            var existing = State.StyleLibrary.Presets.FirstOrDefault( preset => preset.Name == name );
            var item = new ToolPreset( existing?.Id ?? Guid.CreateVersion7( ), name, State.Session.Tools.CurrentTool, style, State.Session.Tools.Text );
            State.StyleLibrary.Keep( item );
        }

        var announce = palette || State.StyleLibrary.PresetToasts;
        if ( announce )
        {
            State.Notices.Tell( _owner.UiText.ChromeNotices.Saving( name, ConfigTokens.StorageNames.CurrentDirectory ) );
        }

        return Outcome.With( State.StyleLibrary.Save( ) with { AnnounceSuccess = announce } );
    }

    internal Outcome OpenConfigurator( string? section = null, ConfiguratorFieldTarget? field = null, string? search = null )
    {
        if ( section == ConfiguratorSections.WhatsNew && State.Notices.Kind == NoticeKind.InstalledRelease )
        {
            State.Notices.Clear( );
        }

        return StartOperation( OperationSlot.Configurator, operation => new LaunchConfigurator( operation, section, field, search ) );
    }

    internal Outcome OpenAbout( ) => StartOperation( OperationSlot.About, operation => new LaunchAbout( operation ) );

    /// <summary>
    /// A condition action or companion window is one cancelable operation in its own slot. It is refused during a held gesture or while the
    /// operation policy refuses it, keeps typed text, and closes the transient panels before the overlay is unmapped for it.
    /// </summary>
    internal Outcome StartOperation( OperationSlot slot, Func<OperationId, Effect> launch )
    {
        if ( _owner.Canvas.HasGesture )
        {
            State.Notices.Tell( _owner.UiText.Operations.Finish );

            return Outcome.Consumed;
        }

        var admission = State.Operations.Admit( slot, _owner.UiText.Operations );
        if ( !admission.Accepted )
        {
            State.Notices.Tell( admission.Refusal ?? _owner.UiText.Operations.Finish );

            return Outcome.Consumed;
        }

        var result = _owner.Text.FinishText( keep: true, exit: false );
        CloseContextSurfaces( );
        State.Surfaces.Push( new ProgressSurface( _owner.Operations, slot ) );

        return result.Combine( Outcome.With( launch( admission.Id ) ) );
    }

    /// <summary>Starts the operation a command's metadata describes; the shape clipboard keeps its own paste placement.</summary>
    internal Outcome StartOperation( OperationCommand operation )
    {
        if ( operation is ShapeClipboardCommand clipboard )
        {
            return _owner.StartShapeClipboard( clipboard );
        }

        var slot = operation.Slot;
        var admission = State.Operations.Admit( slot, _owner.UiText.Operations, operation.Choosing );
        if ( !admission.Accepted )
        {
            State.Notices.Tell( admission.Refusal ?? _owner.UiText.Operations.Finish );

            return Outcome.Consumed;
        }

        var pageLabelFormat = _owner.UiText.CommandPanel.MarkdownExport[MarkdownExportTextKey.PageLabel];
        var effect = Request( operation, admission.Id, pageLabelFormat );
        if ( operation is PdfCommand pdf )
        {
            State.Operations.History.Describe( admission.Id, _owner.UiText.Activity.Pdf( pdf.Scope ) );
        }

        if ( operation is MarkdownCommand )
        {
            State.Operations.History.Describe( admission.Id, _owner.Commands.Get( CommandNames.SaveBoardMarkdown ).Label );
        }

        if ( operation is SvgCommand svg )
        {
            State.Operations.History.Describe( admission.Id, _owner.UiText.Activity.Svg( svg.WholeBoard ) );
        }

        if ( operation is CaptureCommand screenshot )
        {
            var name = screenshot.ProblemReport ? _owner.UiText.Capture.ProblemReportTitle : _owner.UiText.Activity.Screenshot( screenshot.Area );
            State.Operations.History.Describe( admission.Id, name );
        }

        if ( effect is CaptureScreen { ProblemReport: false } capture )
        {
            LabelCaptureDelivery( capture.Sink );
            _owner.AwaitCaptureFlash( capture );
        }

        if ( slot is OperationSlot.Review or OperationSlot.Import or OperationSlot.PdfImport or OperationSlot.Capture )
        {
            State.Surfaces.Push( new ProgressSurface( _owner.Operations, slot ) );
        }

        if ( slot == OperationSlot.Export )
        {
            State.Surfaces.Push( new ExportProgressSurface( _owner.Operations ) );
        }

        return Outcome.With( effect );
    }

    /// <summary>What the delivery's progress says while a screenshot is copied or saved, and whether the overlay closes after.</summary>
    internal void LabelCaptureDelivery( string sink )
    {
        var copying = sink == ConfigTokens.TokenNames.Clipboard || sink == TokenNames.Default && State.Config.Capture.CopyToClipboard;
        var closing = _owner.CaptureExitOverride ?? (sink == ConfigTokens.TokenNames.Clipboard || State.Config.Capture.ExitAfterCapture);
        _owner.CaptureDeliveryCaption = text => text.Operations.CaptureDelivery( copying, closing );
    }
}
