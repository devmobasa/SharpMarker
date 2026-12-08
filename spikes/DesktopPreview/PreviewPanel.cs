using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using SharpMarker.Config;
using SharpMarker.Domain;

namespace SharpMarker.DesktopPreview;

internal sealed partial class PreviewPanel : Window, IDisposable
{
    private readonly PreviewSession _session;

    private readonly PreviewCanvas _canvas;

    private readonly Window _overlay;

    private readonly bool _windowed;

    private readonly bool _profileAvailable;

    private readonly bool _windowedSample;

    private readonly TextBlock _status = new( ) { TextWrapping = TextWrapping.Wrap };

    private readonly FrameMetricsText _metrics = new( );

    private readonly TextBlock _shortcutStatus = new( ) { TextWrapping = TextWrapping.Wrap };

    private readonly ComboBox _displays = new( ) { HorizontalAlignment = HorizontalAlignment.Stretch };

    private PreviewDisplay? _screen;

    private bool _quitting;

    private bool _initializedWindows;

    internal PreviewPanel( bool windowed, Action quit, PreviewSession? session = null, IPreviewDialogs? dialogs = null,
        string? settingsPath = null, IPreviewLifecycleSource? lifecycleSource = null, IPreviewDisplays? displays = null,
        IPreviewComposition? composition = null, TimeProvider? readinessTime = null, IPreviewClipboard? clipboard = null,
        PreviewShortcutRegister? shortcutRegister = null, bool profileAvailable = true, bool windowedSample = true,
        PreviewTemporaryShortcutRegister? registerTemporaryF6 = null, bool revealRecoveredInk = true, PreviewDiagnosticLog? diagnosticLog = null )
    {
        _session = session ?? new( );
        _dialogs = dialogs ?? new PreviewDialogs( );
        _settingsPath = settingsPath ?? PreviewFileIO.SettingsPath;
        _settingsSaves = new( ReportSettingsError );
        _quit = quit;
        _windowed = windowed;
        _profileAvailable = profileAvailable;
        _windowedSample = windowedSample;
        _displayHost = displays ?? new PreviewDisplays( ( ) => this );
        _composition = composition ?? new PreviewComposition( );
        _readinessTime = readinessTime ?? TimeProvider.System;
        Title = $"{PreviewBuild.AppName} — controls";
        Width = PanelWidth;
        MaxHeight = PanelMaximumHeight;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        _canvas = new( _session, clipboard, _composition ) { Focusable = true };
        _lifecycle = new( lifecycleSource, ApplyLifecycleTransition, LifecycleAvailabilityChanged, _canvas.DeactivateApplication );
        _recovery = new( this, _session, _lifecycle, _settingsSaves, profileAvailable, windowedSample, revealRecoveredInk, _readinessTime, diagnosticLog );
        _autosave = new( _session, CanAutosave, AutosaveBlocked, StartAutosave );
        Shortcuts = new( this, _session, _settingsPath, shortcutRegister, _readinessTime );
        _displaySelection = new( _displayHost, _session, _canvas );
        _canvas.InputCancellationRequested += LoseFocus;
        _overlay = CreateOverlay( );
        _foregroundReturn = new( this, windowed ? null : registerTemporaryF6, _overlay, _displayHost, _lifecycle, windowed );

        ConnectSession( );
        ConnectWindowEvents( );
        Content = Controls( );
    }

    public void Dispose( )
    {
        if ( _quitting )
        {
            return;
        }

        _quitting = true;
        _profileMonitor?.Dispose( );
        _profileReloadTimer?.Dispose( );
        _metrics.Dispose( );
        // Quit and system shutdown drain first. A panel disposed without them must not leave a queued write, such as the first-run
        // tour progress, landing in a profile folder that its owner is already removing.
        if ( !_settingsSaves.Saved.IsCompleted )
        {
            DrainProfileWritesForShutdown( );
        }

        CancelShowing( );
        ReleaseWindowInput( );
        _lifecycle.Dispose( );
        CancelLifecycleInput( finishText: true );
        Shortcuts.Dispose( );
        _session.HideRequested -= HideOverlay;
        _session.DrawingChanged -= UpdateDrawingStatus;
        _session.DrawingChanged -= _recovery.Schedule;
        _session.SettingsChanged -= SaveSettings;
        _session.SessionEffectRequested -= SessionEffect;
        _session.RecoveryDismissRequested -= _recovery.DismissNotices;
        _session.HostNoticeChanged -= ShowHostNotice;
        _autosave.Stop( );
        RetireSessionFiles( );
        _session.PassthroughChanged -= EnginePassthroughChanged;
        _session.CursorRequested -= _canvas.SetCursorShape;
        _session.AcquisitionRequested -= SuppressAcquisition;
        _session.ExportGeometryRequested = null;
        _session.CaptureTargetRequested = null;
        _session.RecordingDisplayRequested = null;
        _session.SampleLocationRequested = null;
        _session.RetainAssetsRequested = null;
        _session.ReloadImageRequested = null;
        _session.ImageFileRequested = null;
        _session.PdfFileRequested = null;
        _session.VectorFileRequested = null;
        _session.CompanionRequested = null;
        _canvas.InputCancellationRequested -= LoseFocus;
        _canvas.ShowingFrameComposed -= ShowingFrameComposed;
        _recovery.Dispose( );
        Screens.Changed -= DisplaysChanged;
        _overlay.Close( );
        _canvas.Dispose( );
    }

    internal bool IsDrawing => _overlay.IsVisible && _canvas.Drawing;

    internal bool IsInkVisible => _overlay.IsVisible;

    internal void ToggleDrawing( )
    {
        if ( Shortcuts.RecordingAction is not null )
        {
            Shortcuts.RecordShortcut( Shortcuts.DrawingShortcut );

            return;
        }

        if ( _quitting || _busy )
        {
            RefuseOverlay( );

            return;
        }

        if ( IsDrawing || _awaitingDrawing )
        {
            HideOverlay( );
        }
        else
        {
            ShowOverlay( true );
        }
    }

    private Control Controls( )
    {
        var content = new StackPanel { Margin = new Thickness( PanelMargin ), Spacing = ControlSpacing };
        content.Children.Add( new TextBlock { Text = PreviewBuild.Identity, TextWrapping = TextWrapping.Wrap } );
        content.Children.Add( new TextBlock
        {
            Text = OperatingSystem.IsWindows( )
                ? "Escape twice hides the canvas. Save drawing keeps ink editable."
                : "US keyboard layout • ⌘ chords act as Ctrl • Escape twice hides • Save drawing keeps editable ink",
            TextWrapping = TextWrapping.Wrap
        } );
        content.Children.Add( _shortcutStatus );
        content.Children.Add( ShortcutControls( ) );
        content.Children.Add( _displays );
        ConfigureDisplayChoices( );
        content.Children.Add( Row( ("Draw", ( ) => ShowOverlay( true )), ("Pass through", ( ) => ShowOverlay( false )),
            ("Hide", HideOverlay), ("Show", ( ) => ShowOverlay( _resumeDrawing )), ("Hide controls", HideControls),
            ("Quit", ( ) => _ = RequestQuitAsync( )) ) );
        if ( OperatingSystem.IsWindows( ) )
        {
            content.Children.Add( Row( ("Settings…", OpenSettings) ) );
        }

        content.Children.Add( Row( ("Open drawing…", ( ) => _ = OpenDrawingAsync( )), ("Save drawing", ( ) => _ = SaveDrawingAsync( )),
            ("Save as…", ( ) => _ = SaveDrawingAsync( saveAs: true )), ("Export PNG…", ( ) => _ = ExportPngAsync( )) ) );
        if ( _session.HasDisplayCapture )
        {
            content.Children.Add( Row( ("Capture display PNG", ( ) => Command( CommandNames.CaptureFullScreen )) ) );
        }

        content.Children.Add( _drawingStatus );
        content.Children.Add( _recoveryStatus );
        content.Children.Add( Row( ("Pen", ( ) => Command( CommandNames.EnterPenMode )),
            ("Highlighter", ( ) => Command( CommandNames.EnterHighlighterMode )),
            ("Rectangle", ( ) => Command( CommandNames.EnterRectangleMode )), ("Arrow", ( ) => Command( CommandNames.EnterArrowMode )) ) );
        content.Children.Add( Row( ("Select", ( ) => Command( CommandNames.EnterSelectMode )),
            ("Text", ( ) => Command( CommandNames.EnterTextMode )), ("Eraser", ( ) => Command( CommandNames.EnterObjectEraserMode )) ) );
        content.Children.Add( Row( (OperatingSystem.IsWindows( ) ? "Undo (Ctrl+Z)" : "Undo ⌘Z", ( ) => Command( CommandNames.Undo )),
            (OperatingSystem.IsWindows( ) ? "Redo (Ctrl+Shift+Z)" : "Redo ⌘⇧Z", ( ) => Command( CommandNames.Redo )),
            ("Clear (E)", ( ) => Command( CommandNames.ClearCanvas )), ("Test scene", AddTestScene) ) );
        content.Children.Add( Row( ("Red", ( ) => Color( PreviewInk.Red )), ("Blue", ( ) => Color( PreviewInk.Blue )),
            ("Yellow", ( ) => Color( PreviewInk.Yellow )), ("White", ( ) => Color( PreviewInk.White )) ) );
        content.Children.Add( Row( ("Thin", ( ) => Command( CommandNames.SetDrawingThickness, ThinWidth )),
            ("Medium", ( ) => Command( CommandNames.SetDrawingThickness, MediumWidth )),
            ("Thick", ( ) => Command( CommandNames.SetDrawingThickness, ThickWidth )) ) );
        content.Children.Add( _status );
        content.Children.Add( CapturePermissionControls( ) );
        content.Children.Add( _metrics.Block );
        _status.Text = _session.Notice;
        UpdateDrawingStatus( );

        return new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }

    private void ConfigureDisplayChoices( )
    {
        _displays.SelectionChanged += ( _, _ ) =>
        {
            if ( !_refreshingDisplays && _displays.SelectedItem is PreviewDisplay screen )
            {
                SelectDisplay( screen.Id );
            }
        };
        _displays.ItemTemplate = new FuncDataTemplate<PreviewDisplay>( ( screen, _ ) => new TextBlock
        {
            Text = $"{DisplayLabel( screen )} — {screen?.Bounds.Width}×{screen?.Bounds.Height} @{screen?.BackingScale:0.##}"
        } );
    }

    private static string? DisplayLabel( PreviewDisplay? screen ) =>
        screen?.OutputName is { } output && !string.Equals( output, screen.Name, StringComparison.OrdinalIgnoreCase )
            ? $"{screen.Name} ({output})"
            : screen?.Name;

    private void Color( Rgba color ) => Command( CommandNames.SetDrawingColor, color );

    private void AddTestScene( )
    {
        if ( _busy || _quitting )
        {
            return;
        }

        _session.AddTestScene( );
        _canvas.RequestFrame( );
    }

    private void Command( string name, object? value = null )
    {
        if ( _busy || _quitting )
        {
            return;
        }

        _session.Execute( name, value );
        _canvas.RequestFrame( );
    }

    private bool CanStartControlsShortcut => !_busy && IsDrawing && Shortcuts.RecordingAction is null;

    private void CommandKey( KeyEventArgs args, bool pressed )
    {
        if ( !_quitting && !_canvas.RouteControlsKey( args, pressed, CanStartControlsShortcut ) )
        {
            Shortcuts.CaptureShortcut( args, pressed );
        }
    }

    private void InitializeWindows( )
    {
        if ( _initializedWindows || _quitting )
        {
            return;
        }

        _initializedWindows = true;
        RefreshDisplays( );
        if ( _screen is { } screen )
        {
            MaxHeight = Math.Min( PanelMaximumHeight, screen.WorkingHeight - PanelMargin * 2 );
        }

        if ( !_windowed )
        {
            _displayHost.ConfigurePanel( this );
        }

        if ( _windowed && _windowedSample )
        {
            _session.AddTestScene( );
            ShowOverlay( true );
        }
    }

    private void DisplaysChanged( object? sender, EventArgs e )
    {
        _displayCaptureRevision++;
        RefreshDisplays( );
        MonitorDiscoveryChanged?.Invoke( this, EventArgs.Empty );
    }

    private static WrapPanel Row( params (string Label, Action Run)[] actions )
    {
        var row = new WrapPanel( );
        foreach ( var action in actions )
        {
            var button = new Button { Content = action.Label, Margin = new Thickness( ButtonMargin ) };
            button.Click += ( _, _ ) => action.Run( );
            row.Children.Add( button );
        }

        return row;
    }

    private const int PanelWidth = 650;

    private const int PanelMaximumHeight = 900;

    private const int PanelMargin = 16;

    private const int ControlSpacing = 8;

    private const int ButtonMargin = 3;

    private const float ThinWidth = 2;

    private const float MediumWidth = 5;

    private const float ThickWidth = 12;
}
