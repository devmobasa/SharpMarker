using System.Collections.Immutable;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using SkiaSharp;
using Wayscriber.Config;
using Wayscriber.Interaction.Runtime.Host;
using Wayscriber.Services.Capture;

namespace Wayscriber.Desktop;

internal sealed class PreviewMenu : IDisposable
{
    private readonly PreviewPanel _panel;

    private readonly PreviewSession _session;

    private readonly TrayIcon _icon;

    private readonly IDisposable? _trayOpened;

    private readonly bool _windowsTooltip;

    private readonly TrayStatus _status = new( ) { ShowHiddenBoardAndPage = false };

    private string? _sourceCaption;

    private readonly DispatcherTimer _refresh = new( );

    private readonly List<(NativeMenu Menu, NativeMenuItem Header)> _menus = [];

    private readonly List<NativeMenuItem> _drawingItems = [];

    private readonly List<(NativeMenuItem Settings, NativeMenuItem Retry)> _captureItems = [];

    private readonly List<NativeMenuItem> _recentMenus = [];

    private readonly List<NativeMenuItem> _updateItems = [];

    private readonly CaptureRecents? _history;

    private ImmutableArray<RecentCapture> _recent = [];

    private int _recentRead;

    private bool _disposed;

    internal PreviewMenu( Application application, PreviewPanel panel, PreviewSession session, bool? windowsTooltip = null )
    {
        _panel = panel;
        _session = session;
        _history = session.Exports.RecentCaptures;
        _windowsTooltip = windowsTooltip ?? OperatingSystem.IsWindows( );
        _icon = new( ) { Icon = CreateIcon( ), ToolTipText = PreviewBuild.AppName, Menu = CreateMenu( ) };
        TrayIcon.SetIcons( application, new TrayIcons { _icon } );
        if ( OperatingSystem.IsMacOS( ) )
        {
            MacOSProperties.SetIsTemplateIcon( _icon, true );
            NativeMenu.SetMenu( application, CreateMenu( applicationMenu: true ) );
            NativeDock.SetMenu( application, CreateMenu( ) );
        }

        panel.StateChanged += Refresh;
        panel.EnableMenuBar( );
        session.StateApplied += RefreshCaption;
        session.DrawingChanged += RefreshCaptionOutsideApply;
        session.OperationChanged += RefreshCaption;
        _refresh.Tick += RefreshElapsed;
        Refresh( );

        if ( _history is not null )
        {
            _trayOpened = Window.WindowOpenedEvent.AddClassHandler<Window>( TrayPopupOpened, RoutingStrategies.Direct );
            _history.Recorded += CaptureRecorded;
            ReadRecentScreenshots( );
        }
    }

    public void Dispose( )
    {
        _disposed = true;
        if ( _history is not null )
        {
            _history.Recorded -= CaptureRecorded;
        }

        _trayOpened?.Dispose( );
        _panel.StateChanged -= Refresh;
        _session.StateApplied -= RefreshCaption;
        _session.DrawingChanged -= RefreshCaptionOutsideApply;
        _session.OperationChanged -= RefreshCaption;
        _refresh.Stop( );
        _refresh.Tick -= RefreshElapsed;
        foreach ( var (menu, _) in _menus )
        {
            menu.NeedsUpdate -= RefreshBeforeOpen;
        }

        _icon.Dispose( );
    }

    internal NativeMenu CreateMenu( bool applicationMenu = false )
    {
        var menu = new NativeMenu( );
        var header = new NativeMenuItem { Header = MenuHeader( _icon?.ToolTipText ), IsEnabled = false };
        _menus.Add( (menu, header) );
        menu.Items.Add( header );
        AddUpdate( menu );
        menu.Items.Add( Item( "Show controls", _panel.ShowControls ) );
        menu.Items.Add( Item( "Settings…", _panel.OpenSettings ) );

        var drawing = Item( "Draw", _panel.ToggleDrawing );
        _drawingItems.Add( drawing );
        menu.Items.Add( drawing );
        menu.Items.Add( Item( "Pass through", _panel.PassThrough ) );
        menu.Items.Add( Item( "Hide ink", _panel.HideOverlay ) );
        AddCaptureRecovery( menu );
        AddRecentScreenshots( menu );
        menu.NeedsUpdate += RefreshBeforeOpen;
        menu.Items.Add( new NativeMenuItemSeparator( ) );
        menu.Items.Add( Item( "Open drawing…", ( ) => _ = _panel.OpenDrawingAsync( ) ) );
        menu.Items.Add( Item( "Save drawing…", ( ) => _ = _panel.SaveDrawingAsync( ) ) );
        menu.Items.Add( Item( "Export PNG…", ( ) => _ = _panel.ExportPngAsync( ) ) );
        menu.Items.Add( new NativeMenuItemSeparator( ) );
        menu.Items.Add( Item( "Drawing shortcut…", _panel.ShowControls ) );
        var quit = Item( $"Quit {PreviewBuild.AppName}", ( ) => _ = _panel.RequestQuitAsync( ) );
        if ( applicationMenu )
        {
            quit.Gesture = new KeyGesture( Key.Q, KeyModifiers.Meta );
        }

        menu.Items.Add( quit );

        return menu;
    }

    /// <summary>The entry that opens a newer release's page, which shows only while the release check knows one.</summary>
    private void AddUpdate( NativeMenu menu )
    {
        var update = Item( "", ( ) => _ = _session.Links.OpenReleasePageAsync( ) );
        UpdateReleaseItem( update );

        _updateItems.Add( update );
        menu.Items.Add( update );
    }

    private void UpdateReleaseItem( NativeMenuItem item )
    {
        var release = _session.Links.Updates?.Available;
        item.IsVisible = release is not null;
        item.Header = release is null ? "" : _session.Controller.UiText.HostNotices.UpdateAvailable( release.Candidate );
    }

    private void AddRecentScreenshots( NativeMenu menu )
    {
        if ( _history is null )
        {
            return;
        }

        var parent = new NativeMenuItem( _session.Controller.UiText.Capture.RecentScreenshots );
        _recentMenus.Add( parent );
        UpdateRecentMenu( parent, _session, _recent );
        menu.Items.Add( parent );
    }

    private void CaptureRecorded( RecentCapture _ ) => Dispatcher.UIThread.Post( ReadRecentScreenshots );

    private void TrayPopupOpened( Window window, RoutedEventArgs _ )
    {
        // Win32 shows a managed popup with these items instead of raising NativeMenu.NeedsUpdate.
        if ( window.Content is MenuFlyoutPresenter presenter && ReferenceEquals( presenter.ItemsSource, _icon.Menu?.Items ) )
        {
            RefreshMenu( );
        }
    }

    private void ReadRecentScreenshots( )
    {
        if ( !_disposed && _history is { } history )
        {
            _ = ReadRecentScreenshotsAsync( history, ++_recentRead );
        }
    }

    private async Task ReadRecentScreenshotsAsync( CaptureRecents history, int read )
    {
        var captures = await Task
            .Run( history.Read )
            .ConfigureAwait( false );

        Dispatcher.UIThread.Post( ( ) => ApplyRecentScreenshots( captures, read ) );
    }

    private void ApplyRecentScreenshots( ImmutableArray<RecentCapture> captures, int read )
    {
        if ( _disposed || read != _recentRead )
        {
            return;
        }

        _recent = captures;
        foreach ( var parent in _recentMenus )
        {
            UpdateRecentMenu( parent, _session, captures );
        }
    }

    private void UpdateRecentMenu( NativeMenuItem parent, PreviewSession session, ImmutableArray<RecentCapture> captures )
    {
        var text = session.Controller.UiText.Capture;
        var menu = new NativeMenu( );
        foreach ( var capture in captures.Take( CaptureRecents.MenuLimit ) )
        {
            var actions = new NativeMenu( );
            actions.Items.Add( Item( text.Copy, ( ) => _ = CopyRecentScreenshotAsync( session, capture.Path ) ) );
            actions.Items.Add( Item( text.ShowScreenshotInFolder, ( ) => _ = RevealRecentScreenshotAsync( session, capture.Path ) ) );
            var label = text.RecentScreenshotLabel( Path.GetFileName( capture.Path ), capture.CapturedAt );
            menu.Items.Add( new NativeMenuItem( label ) { Menu = actions } );
        }

        parent.Header = text.RecentScreenshots;
        parent.IsEnabled = menu.Items.Count > 0;
        parent.Menu = menu;
    }

    private async Task CopyRecentScreenshotAsync( PreviewSession session, string path )
    {
        try
        {
            await session.Exports.CopyRecentScreenshotAsync( path );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException or InvalidOperationException )
        {
            ReadRecentScreenshots( );
            session.TellHostNotice( session.Controller.UiText.Capture.RecentScreenshotCopyFailed );
        }
    }

    private async Task RevealRecentScreenshotAsync( PreviewSession session, string path )
    {
        var history = session.Exports.RecentCaptures;
        var capture = await Task.Run( ( ) => history?.ReadExisting( path ) );
        if ( capture is null )
        {
            ReadRecentScreenshots( );
            session.TellHostNotice( session.Controller.UiText.Capture.RecentScreenshotMissing );

            return;
        }

        await session.Links.OpenSavedFolderAsync( capture.Path );
    }

    private void AddCaptureRecovery( NativeMenu menu )
    {
        var text = MacCapturePermissionText.For( _session.Controller.UiText.Language );
        var missing = _panel.IsCaptureAccessMissing;
        var settings = Item( text.OpenSettings, _panel.OpenCaptureSettings );
        var retry = Item( text.Retry, _panel.RetryCapture );
        settings.IsVisible = missing;
        retry.IsVisible = missing;

        _captureItems.Add( (settings, retry) );
        menu.Items.Add( settings );
        menu.Items.Add( retry );
    }

    private void RefreshElapsed( object? sender, EventArgs args )
    {
        _refresh.Stop( );
        RefreshCaption( );
    }

    private void RefreshBeforeOpen( object? sender, EventArgs args ) => RefreshMenu( );

    private void RefreshMenu( )
    {
        Refresh( );
        ReadRecentScreenshots( );
    }

    private void RefreshCaptionOutsideApply( )
    {
        if ( !_session.IsApplying )
        {
            RefreshCaption( );
        }
    }

    private void RefreshCaption( )
    {
        var previous = _status.RefreshAt;
        var caption = _status.Capture( _session.Controller, _panel.IsInkVisible, !_panel.IsDrawing );
        if ( _sourceCaption != caption )
        {
            _sourceCaption = caption;
            caption = _windowsTooltip ? FitWindowsTooltip( caption ) : caption;
            _icon.ToolTipText = caption;
            var menuHeader = MenuHeader( caption );
            foreach ( var (_, header) in _menus )
            {
                header.Header = menuHeader;
            }
        }

        ScheduleRefresh( previous );
    }

    // Fluent treats a single underscore as an access-key marker.
    private string? MenuHeader( string? caption ) => _windowsTooltip ? caption?.Replace( "_", "__", StringComparison.Ordinal ) : caption;

    private static string FitWindowsTooltip( string caption )
    {
        if ( caption.Length <= WindowsTooltipCodeUnits )
        {
            return caption;
        }

        var end = WindowsTooltipCodeUnits - CaptionEllipsis.Length;
        if ( char.IsHighSurrogate( caption[end - 1] ) )
        {
            end--;
        }

        return string.Concat( caption.AsSpan( 0, end ), CaptionEllipsis.AsSpan( ) );
    }

    private void ScheduleRefresh( long? previous )
    {
        if ( _status.RefreshAt is not { } deadline )
        {
            _refresh.Stop( );

            return;
        }

        if ( _refresh.IsEnabled && previous == deadline )
        {
            return;
        }

        var delay = _session.Elapsed( _session.Now, deadline );
        _refresh.Stop( );
        _refresh.Interval = delay > TimeSpan.Zero ? delay : TimeSpan.Zero;
        _refresh.Start( );
    }

    private void Refresh( )
    {
        RefreshCaption( );

        var action = _panel.IsDrawing ? "Hide drawing" : "Draw";
        foreach ( var item in _drawingItems )
        {
            item.Header = action;
        }

        foreach ( var item in _updateItems )
        {
            UpdateReleaseItem( item );
        }

        var text = MacCapturePermissionText.For( _session.Controller.UiText.Language );
        var missing = _panel.IsCaptureAccessMissing;
        foreach ( var (settings, retry) in _captureItems )
        {
            settings.Header = text.OpenSettings;
            settings.IsVisible = missing;
            retry.Header = text.Retry;
            retry.IsVisible = missing;
        }
    }

    private static NativeMenuItem Item( string title, Action run ) => new( title ) { Command = new MenuAction( run ) };

    internal static WindowIcon CreateIcon( )
    {
        using var bitmap = new SKBitmap( IconPixels, IconPixels, SKColorType.Bgra8888, SKAlphaType.Premul );
        bitmap.Erase( SKColors.Transparent );
        using var canvas = new SKCanvas( bitmap );
        using var paint = new SKPaint { Color = SKColors.Black, IsAntialias = true, StrokeWidth = MarkerWidth, StrokeCap = SKStrokeCap.Square };
        canvas.DrawLine( MarkerStart, MarkerEnd, MarkerEnd, MarkerStart, paint );
        paint.StrokeWidth = NibWidth;
        canvas.DrawLine( NibTipX, NibTipY, NibShoulderX, NibShoulderY, paint );
        using var data = bitmap.Encode( SKEncodedImageFormat.Png, PngQuality );
        using var stream = data.AsStream( );

        return new WindowIcon( stream );
    }

    private sealed class MenuAction( Action run ) : ICommand
    {
        public event EventHandler? CanExecuteChanged
        {
            add { }
            remove { }
        }

        public bool CanExecute( object? parameter ) => true;

        public void Execute( object? parameter ) => run( );
    }

    private const int IconPixels = 32;

    private const int WindowsTooltipCodeUnits = 127;

    private const string CaptionEllipsis = "…";

    private const float MarkerWidth = 9;

    private const float NibWidth = 4;

    private const float MarkerStart = 12;

    private const float MarkerEnd = 24;

    private const float NibTipX = 7;

    private const float NibTipY = 29;

    private const float NibShoulderX = 10;

    private const float NibShoulderY = 26;

    private const int PngQuality = 100;
}
