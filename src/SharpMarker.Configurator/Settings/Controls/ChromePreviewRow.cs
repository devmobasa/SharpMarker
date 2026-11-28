using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using SharpMarker.Config;
using SharpMarker.Services.Previews;

namespace SharpMarker.Configurator;

/// <summary>Owns a visible row's raster and capped animation. Scrolling, page changes and closing retire its timer.</summary>
internal sealed class ChromePreviewRow : StackPanel, IDisposable
{
    private const double PreviewHeight = 160;

    private const double FrameIntervalMs = 34;

    private const double LoopPauseMs = 300;

    private const double StillProgress = .4;

    private readonly Func<AppConfig> _draft;

    private readonly ChromePreviewKind _kind;

    private readonly Func<bool> _reduced;

    private readonly StylePreviewImage _image;

    private readonly DispatcherTimer _timer = new( ) { Interval = TimeSpan.FromMilliseconds( FrameIntervalMs ) };

    private long _started = Stopwatch.GetTimestamp( );

    private bool _inViewport;

    private bool _disposed;

    private Window? _window;

    internal ChromePreviewRow( string name, ChromePreviewKind kind, Func<AppConfig> draft, Func<StylePreviewRenderer> renderer,
        SettingsStructureText text, StylePreviewText sampleText, Func<bool> reduced, ChromePreviewText pillText )
    {
        _draft = draft;
        _kind = kind;
        _reduced = reduced;
        Spacing = CompanionTheme.Unit;
        Margin = new Thickness( 2 * CompanionTheme.Unit, CompanionTheme.Unit, 2 * CompanionTheme.Unit, 2 * CompanionTheme.Unit );
        var sample = new ChromePreviewSample( "Ctrl Z", text.SampleClick, "Ctrl", sampleText, pillText );
        var failure = SettingsLayout.Note( "" );
        failure.IsVisible = false;
        _image = new StylePreviewImage( name, ( width, height, scale ) =>
            renderer( ).RenderChrome( draft( ), kind, width, height, scale, ElapsedMs( ), sample ), error =>
        {
            failure.Text = error;
            failure.IsVisible = error is not null;
        } )
        { Height = PreviewHeight, HorizontalAlignment = HorizontalAlignment.Stretch };

        Children.Add( _image );
        if ( kind == ChromePreviewKind.ClickHighlight )
        {
            var replay = new Button { Name = name + LocalNames.ReplaySuffix, Content = text.Replay, Theme = CompanionTheme.Kit.GhostButton };
            replay.Click += ( _, _ ) =>
            {
                _started = Stopwatch.GetTimestamp( );
                Refresh( );
            };

            Children.Add( replay );
        }

        Children.Add( failure );
        _timer.Tick += ( _, _ ) => Refresh( );
        EffectiveViewportChanged += ( _, args ) =>
        {
            _inViewport = args.EffectiveViewport.Intersects( new Rect( Bounds.Size ) );
            Refresh( );
        };

        AttachedToVisualTree += ( _, _ ) => AttachWindow( );
        DetachedFromVisualTree += ( _, _ ) => DetachWindow( );
        PropertyChanged += ( _, args ) =>
        {
            if ( args.Property == IsVisibleProperty )
            {
                Refresh( );
            }
        };

        Refresh( );
    }

    internal bool IsAnimationRunning => _timer.IsEnabled;

    internal int RenderCount => _image.RenderCount;

    private void AttachWindow( )
    {
        _window = TopLevel.GetTopLevel( this ) as Window;
        if ( _window is not null )
        {
            _window.PropertyChanged += OnWindowChanged;
        }

        Refresh( );
    }

    private void DetachWindow( )
    {
        if ( _window is not null )
        {
            _window.PropertyChanged -= OnWindowChanged;
        }

        _window = null;
        _timer.Stop( );
    }

    internal void Refresh( )
    {
        if ( _disposed )
        {
            return;
        }

        var visible = _window is { IsVisible: true, WindowState: not WindowState.Minimized } && IsEffectivelyVisible && _inViewport;
        var animate = visible && _kind == ChromePreviewKind.ClickHighlight && !_reduced( );
        _timer.IsEnabled = animate;
        // Viewport changes can arrive faster than the timer; they share the same animation frame key.
        var frame = animate ? Math.Floor( ElapsedMs( ) / FrameIntervalMs ) : StillProgress;
        _image.Show( (_draft( ), frame) );
    }

    private void OnWindowChanged( object? sender, AvaloniaPropertyChangedEventArgs args )
    {
        if ( args.Property == Window.WindowStateProperty || args.Property == IsVisibleProperty )
        {
            Refresh( );
        }
    }

    private double ElapsedMs( )
    {
        var duration = _draft( ).ClickHighlight.DurationMs;
        if ( _reduced( ) )
        {
            return duration * StillProgress;
        }

        return Stopwatch.GetElapsedTime( _started ).TotalMilliseconds % (duration + LoopPauseMs);
    }

    public void Dispose( )
    {
        _disposed = true;
        DetachWindow( );
        _image.Dispose( );
    }
}

file static class LocalNames
{
    internal const string ReplaySuffix = "_replay";
}
