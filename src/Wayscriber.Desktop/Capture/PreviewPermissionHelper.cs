using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Wayscriber.Config;

namespace Wayscriber.Desktop;

internal enum PermissionRelaunchOverlay
{
    Hidden, Drawing, PassThrough
}

internal sealed class PreviewPermissionHelper : IDisposable
{
    internal const string ResumeDrawingOption = "--resume-drawing";

    internal const string ResumePassThroughOption = "--resume-pass-through";

    internal const string BackgroundOption = "--background";

    private const int Width = 310;

    private const int Margin = 16;

    private const int IconSize = 32;

    private const string BundleSuffix = ".app";

    private const string BundleContents = "Contents";

    private const string ExecutableDirectory = "MacOS";

    private readonly Window _window;

    internal event EventHandler? Closed
    {
        add => _window.Closed += value;

        remove => _window.Closed -= value;
    }

    private PreviewPermissionHelper( Window owner, MacCapturePermissionText text, string? bundle, Func<Task> relaunch )
    {
        var content = new StackPanel { Margin = new( Margin ), Spacing = Margin };
        if ( bundle is not null )
        {
            AddAppIcon( content, bundle );
        }

        AddPermissionDescription( content, text );
        content.Children.Add( new TextBlock { Text = text.Enable, TextWrapping = TextWrapping.Wrap } );
        if ( bundle is not null )
        {
            var restart = new Button { Content = text.Relaunch };
            restart.Click += async ( _, _ ) => await relaunch( );

            content.Children.Add( restart );
        }

        _window = new( )
        {
            Title = text.Title,
            Content = content,
            Width = Width,
            CanResize = false,
            SizeToContent = SizeToContent.Height,
            ShowActivated = false,
            ShowInTaskbar = false,
            Topmost = true
        };

        var screen = owner.Screens?.ScreenFromWindow( owner ) ?? owner.Screens?.Primary;
        if ( screen is not null )
        {
            _window.Position = HelperPosition( screen.WorkingArea, screen.Scaling );
        }

        _window.Show( );
    }

    internal static PreviewPermissionHelper Show( Window owner, MacCapturePermissionText text, Func<Task> relaunch ) =>
        new( owner, text, BundlePath( Environment.ProcessPath ), relaunch );

    internal static bool UpdateInlineControls( StackPanel panel, PreviewSession session, Action open )
    {
        if ( !session.CapturePermissionDenied )
        {
            return false;
        }

        var language = session.Controller.UiText.Language;
        if ( !Equals( panel.Tag, language ) )
        {
            panel.Tag = language;
            var text = MacCapturePermissionText.For( language );
            panel.Children.Clear( );
            AddPermissionDescription( panel, text );
            panel.Children.Add( PreviewPanel.Row( (text.Allow, open), (text.Retry, session.RetryScreenCapture) ) );
        }

        return true;
    }

    private static void AddPermissionDescription( StackPanel panel, MacCapturePermissionText text )
    {
        panel.Children.Add( new TextBlock { Text = text.Waiting, TextWrapping = TextWrapping.Wrap } );
        panel.Children.Add( new TextBlock { Text = text.Purpose, TextWrapping = TextWrapping.Wrap } );
    }

    internal static PixelPoint HelperPosition( PixelRect available, double scale )
    {
        var width = ( int ) Math.Ceiling( (Width + Margin) * scale );
        var left = Math.Max( available.X, available.Right - width );
        var top = available.Y + ( int ) Math.Ceiling( Margin * scale );

        return new( left, top );
    }

    internal static string? BundlePath( string? executable )
    {
        var macOs = Path.GetDirectoryName( executable );
        var contents = Path.GetDirectoryName( macOs );
        var bundle = Path.GetDirectoryName( contents );

        if ( Path.GetFileName( macOs ) != ExecutableDirectory || Path.GetFileName( contents ) != BundleContents )
        {
            return null;
        }

        return bundle is not null && bundle.EndsWith( BundleSuffix, StringComparison.OrdinalIgnoreCase ) ? bundle : null;
    }

    internal static PermissionRelaunchOverlay ResumeOverlay( IEnumerable<string> arguments )
    {
        foreach ( var argument in arguments )
        {
            if ( argument == ResumeDrawingOption )
            {
                return PermissionRelaunchOverlay.Drawing;
            }

            if ( argument == ResumePassThroughOption )
            {
                return PermissionRelaunchOverlay.PassThrough;
            }
        }

        return PermissionRelaunchOverlay.Hidden;
    }

    internal static ProcessStartInfo RelaunchStart( string bundle, PermissionRelaunchOverlay overlay )
    {
        var start = new ProcessStartInfo( "/usr/bin/open" ) { ArgumentList = { "-n", bundle }, RedirectStandardInput = true };
        start.ArgumentList.Add( "--args" );
        start.ArgumentList.Add( overlay switch
        {
            PermissionRelaunchOverlay.Drawing => ResumeDrawingOption,
            PermissionRelaunchOverlay.PassThrough => ResumePassThroughOption,
            _ => BackgroundOption
        } );

        return start;
    }

    internal static void Relaunch( string bundle, PermissionRelaunchOverlay overlay )
    {
        var start = RelaunchStart( bundle, overlay );
        using var process = Process.Start( start );
        process?.StandardInput.Close( );
    }

    public void Dispose( )
    {
        if ( _window.IsVisible )
        {
            _window.Close( );
        }
    }

    private static void AddAppIcon( StackPanel content, string bundle )
    {
        using var bytes = new MemoryStream( );
        PreviewMenu.CreateIcon( ).Save( bytes );
        bytes.Position = 0;
        var bitmap = new Bitmap( bytes );
        var icon = new Image { Source = bitmap, Width = IconSize, Height = IconSize };
        icon.DetachedFromVisualTree += ( _, _ ) => bitmap.Dispose( );
        icon.PointerPressed += async ( _, pressed ) => await DragBundle( icon, pressed, bundle );

        content.Children.Add( icon );
    }

    private static async Task DragBundle( Control icon, PointerPressedEventArgs pressed, string bundle )
    {
        var owner = TopLevel.GetTopLevel( icon );
        if ( owner is null )
        {
            return;
        }

        using var folder = await owner.StorageProvider.TryGetFolderFromPathAsync( new Uri( bundle ) );
        if ( folder is null )
        {
            return;
        }

        var transfer = new DataTransfer( );
        transfer.Add( DataTransferItem.CreateFile( folder ) );
        await DragDrop.DoDragDropAsync( pressed, transfer, DragDropEffects.Copy );
    }
}
