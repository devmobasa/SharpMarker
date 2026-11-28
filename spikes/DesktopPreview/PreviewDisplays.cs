using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;
using Avalonia.Rendering.Composition;
using SharpMarker.Config;

namespace SharpMarker.DesktopPreview;

/// <summary>Identity is native and boot-local. Bounds stay in Avalonia's desktop coordinate system.</summary>
internal sealed record PreviewDisplay( nint Id, string Name, PixelRect Bounds, double LayoutScale, double BackingScale,
    bool IsPrimary = false, bool IsBuiltIn = false )
{
    internal Size LogicalSize => new( Bounds.Width / LayoutScale, Bounds.Height / LayoutScale );

    /// <summary>The Windows logical output name. The OS may reassign it when the display topology changes.</summary>
    internal string? OutputName { get; init; }

    internal WindowsDisplayIdentity? WindowsIdentity { get; init; }

    internal PixelRect? WorkingArea { get; init; }

    internal double WorkingHeight => (WorkingArea ?? Bounds).Height / LayoutScale;

    internal bool HasSameGeometry( PreviewDisplay other ) =>
        Id == other.Id && Bounds == other.Bounds && LayoutScale == other.LayoutScale && BackingScale == other.BackingScale &&
        string.Equals( OutputName, other.OutputName, StringComparison.OrdinalIgnoreCase );
}

internal interface IPreviewDisplays
{
    bool SupportsPreferredOutput => false;

    IReadOnlyList<PreviewDisplay> Read( );

    IReadOnlyList<PreviewDisplay> ReadPlacement( ) => Read( );

    int? ReadRefreshRate( string outputName ) => null;

    void Place( Window window, PreviewDisplay display, bool windowed );

    bool IsValid( Window window, PreviewDisplay display, bool windowed );

    void SetInput( Window window, bool drawing, bool windowed );

    void ConfigurePanel( Window window );

    bool RequiresForegroundForReturn => false;

    bool TryTakeForeground( Window window ) => false;

    bool OwnsForeground( Window window ) => false;

    bool IsClickThrough( Window window ) => false;
}

internal sealed class PreviewDisplays( Window owner ) : IPreviewDisplays
{
    public IReadOnlyList<PreviewDisplay> Read( )
    {
        var displays = new List<PreviewDisplay>( );
        foreach ( var screen in owner.Screens.All )
        {
            var handle = screen.TryGetPlatformHandle( );
            var id = handle?.Handle ?? 0;
            var scale = screen.Scaling;
            var builtIn = false;
            if ( OperatingSystem.IsMacOS( ) )
            {
                if ( handle is not { HandleDescriptor: NativeDisplayHandle } )
                {
                    continue;
                }

                scale = MacWindow.BackingScale( id );
                builtIn = MacWindow.IsBuiltIn( screen );
            }

            if ( !double.IsFinite( scale ) || scale <= 0 )
            {
                continue;
            }

            var display = new PreviewDisplay( id, screen.DisplayName ?? "Display", screen.Bounds, screen.Scaling, scale, screen.IsPrimary, builtIn )
            {
                WorkingArea = screen.WorkingArea
            };

            displays.Add( display );
        }

        return displays;
    }

    public void Place( Window window, PreviewDisplay display, bool windowed )
    {
        if ( OperatingSystem.IsMacOS( ) && !windowed )
        {
            MacWindow.Place( window, display );
        }
    }

    public bool IsValid( Window window, PreviewDisplay display, bool windowed )
    {
        if ( windowed )
        {
            return window.ClientSize.Width > 0 && window.ClientSize.Height > 0 && window.RenderScaling > 0;
        }

        return OperatingSystem.IsMacOS( ) && MacWindow.IsValid( window, display );
    }

    public void SetInput( Window window, bool drawing, bool windowed )
    {
        if ( OperatingSystem.IsMacOS( ) && !windowed )
        {
            MacWindow.Configure( window, panel: false, passThrough: !drawing );
        }
    }

    public void ConfigurePanel( Window window )
    {
        if ( OperatingSystem.IsMacOS( ) )
        {
            MacWindow.Configure( window, panel: true, passThrough: false );
        }
    }

    internal const string NativeDisplayHandle = "CGDirectDisplayID";
}

internal interface IPreviewComposition
{
    Task RenderedAsync( PreviewCanvas canvas );
}

internal sealed class PreviewComposition : IPreviewComposition
{
    public Task RenderedAsync( PreviewCanvas canvas )
    {
        var visual = ElementComposition.GetElementVisual( canvas );
        if ( visual is null )
        {
            throw new InvalidOperationException( "The drawing canvas has no composition visual." );
        }

        var frame = visual.Compositor.RequestCompositionBatchCommitAsync( );

        return frame.Rendered.WaitAsync( TimeSpan.FromSeconds( RenderTimeoutSeconds ) );
    }

    private const int RenderTimeoutSeconds = 10;
}
