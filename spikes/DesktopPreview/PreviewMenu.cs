using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using SharpMarker.Interaction.Runtime.Host;
using SkiaSharp;

namespace SharpMarker.DesktopPreview;

internal sealed class PreviewMenu : IDisposable
{
    private readonly PreviewPanel _panel;

    private readonly PreviewSession _session;

    private readonly TrayIcon _icon;

    private readonly bool _windowsTooltip;

    private readonly TrayStatus _status = new( ) { ShowHiddenBoardAndPage = false };

    private string? _sourceCaption;

    private readonly DispatcherTimer _refresh = new( );

    private readonly List<(NativeMenu Menu, NativeMenuItem Header)> _menus = [];

    private readonly List<NativeMenuItem> _drawingItems = [];

    private readonly List<NativeMenuItem> _captureItems = [];

    internal PreviewMenu( Application application, PreviewPanel panel, PreviewSession session, bool? windowsTooltip = null )
    {
        _panel = panel;
        _session = session;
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
        session.DrawingChanged += RefreshCaption;
        session.OperationChanged += RefreshCaption;
        _refresh.Tick += RefreshElapsed;
        Refresh( );
    }

    public void Dispose( )
    {
        _panel.StateChanged -= Refresh;
        _session.StateApplied -= RefreshCaption;
        _session.DrawingChanged -= RefreshCaption;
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
        menu.Items.Add( Item( "Show controls", _panel.ShowControls ) );
        if ( OperatingSystem.IsWindows( ) )
        {
            menu.Items.Add( Item( "Settings…", _panel.OpenSettings ) );
        }

        var drawing = Item( "Draw", _panel.ToggleDrawing );
        _drawingItems.Add( drawing );
        menu.Items.Add( drawing );
        menu.Items.Add( Item( "Pass through", _panel.PassThrough ) );
        menu.Items.Add( Item( "Hide ink", _panel.HideOverlay ) );
        AddCaptureRecovery( menu, "Open Screen Recording settings…", _panel.OpenCaptureSettings );
        AddCaptureRecovery( menu, "Retry capture", _panel.RetryCapture );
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

    private void AddCaptureRecovery( NativeMenu menu, string title, Action run )
    {
        var item = Item( title, run );
        item.IsVisible = _panel.IsCaptureAccessMissing;
        _captureItems.Add( item );
        menu.Items.Add( item );
    }

    private void RefreshElapsed( object? sender, EventArgs args )
    {
        _refresh.Stop( );
        RefreshCaption( );
    }

    private void RefreshBeforeOpen( object? sender, EventArgs args ) => Refresh( );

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

        var missing = _panel.IsCaptureAccessMissing;
        foreach ( var item in _captureItems )
        {
            item.IsVisible = missing;
        }
    }

    private static NativeMenuItem Item( string title, Action run ) => new( title ) { Command = new MenuAction( run ) };

    private static WindowIcon CreateIcon( )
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
