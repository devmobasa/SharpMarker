using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using SkiaSharp;

namespace SharpMarker.DesktopPreview;

internal sealed class PreviewMenu : IDisposable
{
    private readonly PreviewPanel _panel;

    private readonly TrayIcon _icon;

    private readonly List<NativeMenuItem> _drawingItems = [];

    private readonly List<NativeMenuItem> _captureItems = [];

    internal PreviewMenu( Application application, PreviewPanel panel )
    {
        _panel = panel;
        _icon = new( ) { Icon = CreateIcon( ), ToolTipText = PreviewBuild.AppName, Menu = CreateMenu( ) };
        TrayIcon.SetIcons( application, new TrayIcons { _icon } );
        if ( OperatingSystem.IsMacOS( ) )
        {
            MacOSProperties.SetIsTemplateIcon( _icon, true );
            NativeMenu.SetMenu( application, CreateMenu( ) );
            NativeDock.SetMenu( application, CreateMenu( ) );
        }

        panel.StateChanged += UpdateDrawingItems;
        panel.EnableMenuBar( );
        UpdateDrawingItems( );
    }

    public void Dispose( )
    {
        _panel.StateChanged -= UpdateDrawingItems;
        _icon.Dispose( );
    }

    internal NativeMenu CreateMenu( )
    {
        var menu = new NativeMenu( );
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
        menu.NeedsUpdate += ( _, _ ) => UpdateDrawingItems( );
        menu.Items.Add( new NativeMenuItemSeparator( ) );
        menu.Items.Add( Item( "Open drawing…", ( ) => _ = _panel.OpenDrawingAsync( ) ) );
        menu.Items.Add( Item( "Save drawing…", ( ) => _ = _panel.SaveDrawingAsync( ) ) );
        menu.Items.Add( Item( "Export PNG…", ( ) => _ = _panel.ExportPngAsync( ) ) );
        menu.Items.Add( new NativeMenuItemSeparator( ) );
        menu.Items.Add( Item( "Drawing shortcut…", _panel.ShowControls ) );
        var quit = Item( $"Quit {PreviewBuild.AppName}", ( ) => _ = _panel.RequestQuitAsync( ) );
        quit.Gesture = new KeyGesture( Key.Q, KeyModifiers.Meta );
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

    private void UpdateDrawingItems( )
    {
        foreach ( var item in _drawingItems )
        {
            var action = _panel.IsDrawing ? "Hide drawing" : "Draw";
            item.Header = _panel.Shortcuts.RegisteredShortcut( PreviewShortcutAction.Toggle ) is { } gesture
                ? $"{action} ({_panel.Shortcuts.DisplayShortcut( gesture )})" : action;
        }

        var missing = _panel.IsCaptureAccessMissing;
        foreach ( var item in _captureItems )
        {
            item.IsVisible = missing;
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
