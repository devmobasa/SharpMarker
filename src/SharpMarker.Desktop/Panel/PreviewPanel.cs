using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using SharpMarker.Config;
using SharpMarker.Domain;

namespace SharpMarker.Desktop;

internal sealed partial class PreviewPanel : Window, IDisposable
{
    private readonly PreviewSession _session;

    private readonly PreviewCanvas _canvas;

    private readonly Window _overlay;

    private readonly bool _windowed;

    private readonly bool _profileAvailable;

    private readonly bool _windowedSample;

    private readonly PanelStatus _status;

    private readonly PanelGate _gate;

    private readonly PanelProfile _profile;

    private readonly FrameMetricsText _metrics = new( );

    private readonly PanelChoosers _choosers;

    private readonly ShortcutControls _shortcutControls;

    private readonly ComboBox _displays = new( ) { HorizontalAlignment = HorizontalAlignment.Stretch };

    private PreviewDisplay? _screen;

    private bool _initializedWindows;

    internal PreviewPanel( PreviewPanelOptions options, Action quit, PreviewSession? session = null, PreviewPanelServices? services = null )
    {
        ArgumentNullException.ThrowIfNull( options );

        _session = session ?? new( );
        _dialogs = services?.Dialogs ?? new PreviewDialogs( );
        _settingsPath = options.SettingsPath ?? PreviewFileIO.SettingsPath;
        _quit = quit;
        _windowed = options.Windowed;
        _profileAvailable = options.ProfileAvailable;
        _windowedSample = options.WindowedSample;
        _displayHost = services?.Displays ?? new PreviewDisplays( ( ) => this );
        _composition = services?.Composition ?? new PreviewComposition( );
        _readinessTime = services?.Time ?? TimeProvider.System;
        Title = $"{PreviewBuild.AppName} — controls";
        Width = PanelWidth;
        MaxHeight = PanelMaximumHeight;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        _autosave = new( _session, CanAutosave, AutosaveBlocked, StartAutosave );
        _gate = new( ( ) => _autosave.Observe( ) );
        _status = new( _session );
        _canvas = new( _session, services?.Clipboard, _composition ) { Focusable = true };
        _profile = new( _session, _canvas, _gate, _status, StateDirectory, CurrentRecoveryStart, InitializeRecoveryAsync );
        _profile.Applied += ApplyLoadedProfile;
        _lifecycle = new( services?.Lifecycle, ApplyLifecycleTransition, LifecycleAvailabilityChanged, _canvas.DeactivateApplication );
        _recovery = new( this, _session, _lifecycle, _profile.SettingsSaves, options.ProfileAvailable, options.WindowedSample,
            options.RevealRecoveredInk, _readinessTime );
        Shortcuts = new( this, _session, _settingsPath, services?.ShortcutRegister, _readinessTime );
        _displaySelection = new( _displayHost, _session, _canvas );
        _canvas.InputCancellationRequested += LoseFocus;
        _overlay = CreateOverlay( );
        _foregroundReturn = new( this, options.Windowed ? null : services?.TemporaryF6, _overlay, _displayHost, _lifecycle, options.Windowed );
        _choosers = new( this, _session, _dialogs, _gate, _displayHost, ( ) => _screen, SuppressCaptureControls, ShowControls, SetDialogMode );
        _shortcutControls = new( Shortcuts, _session, _foregroundReturn );
        _profile.ConfigChanged += _shortcutControls.RefreshLocalShortcut;

        ConnectSession( );
        ConnectWindowEvents( );
        Content = Controls( );
    }

    public void Dispose( )
    {
        if ( !_gate.TryBeginDispose( ) )
        {
            return;
        }

        _profile.StopWatching( );
        _metrics.Dispose( );
        // Quit and system shutdown drain first. A panel disposed without them must not leave a queued write, such as the first-run
        // tour progress, landing in a profile folder that its owner is already removing.
        if ( !_profile.SettingsSaved.IsCompleted )
        {
            _profile.DrainForShutdown( );
        }

        CancelShowing( );
        ReleaseWindowInput( );
        _lifecycle.Dispose( );
        CancelLifecycleInput( finishText: true );
        Shortcuts.Dispose( );
        _session.HideRequested -= HideOverlay;
        _session.DrawingChanged -= UpdateDrawingStatus;
        _session.DrawingChanged -= _recovery.Schedule;
        _session.SettingsChanged -= _profile.SaveSettings;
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

    /// <summary>Completes after all queued writes have succeeded or reported their failure.</summary>
    internal Task SettingsSaved => _profile.SettingsSaved;

    /// <summary>Raised on the owner thread with the preferences a reload read and then put off, because a stroke was held.</summary>
    internal event Action<PreviewPreferences>? ProfileReloadDeferred
    {
        add => _profile.ReloadDeferred += value;
        remove => _profile.ReloadDeferred -= value;
    }

    internal Task InitializeWindowsProfileAsync( ) => _profile.InitializeWindowsAsync( );

    internal Task ReloadProfileAsync( ) => _profile.ReloadAsync( );

    private RecoveryStart CurrentRecoveryStart( ) => _recovery.Start;

    private void ApplyLoadedProfile( PreviewPreferences preferences )
    {
        _autosave.Observe( );
        _shortcutControls.RefreshLocalShortcut( );
        if ( _displaySelection.Prefer( preferences.Authored.Overlay.PreferredOutput ) )
        {
            RefreshDisplays( resetSelection: true );
        }
    }

    internal void ToggleDrawing( )
    {
        if ( Shortcuts.RecordingAction is not null )
        {
            Shortcuts.RecordShortcut( Shortcuts.DrawingShortcut );

            return;
        }

        if ( _gate.Quitting || _gate.Busy )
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
        content.Children.Add( _shortcutControls.Status );
        content.Children.Add( _shortcutControls.Build( ) );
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
        content.Children.Add( _status.Control );
        content.Children.Add( _captureAccess );
        content.Children.Add( _metrics.Block );
        _status.Set( _session.Notice );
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
        if ( _gate.Busy || _gate.Quitting )
        {
            return;
        }

        _session.AddTestScene( );
        _canvas.RequestFrame( );
    }

    private void Command( string name, object? value = null )
    {
        if ( _gate.Busy || _gate.Quitting )
        {
            return;
        }

        _session.Execute( name, value );
        _canvas.RequestFrame( );
    }

    private bool CanStartControlsShortcut => !_gate.Busy && IsDrawing && Shortcuts.RecordingAction is null;

    private void CommandKey( KeyEventArgs args, bool pressed )
    {
        if ( !_gate.Quitting && !_canvas.RouteControlsKey( args, pressed, CanStartControlsShortcut ) )
        {
            Shortcuts.CaptureShortcut( args, pressed );
        }
    }

    private void InitializeWindows( )
    {
        if ( _initializedWindows || _gate.Quitting )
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

    internal static WrapPanel Row( params (string Label, Action Run)[] actions )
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
