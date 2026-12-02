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

    /// <summary>
    /// Lets a file dialog the panel opens come in front of it while <paramref name="active"/>, and puts the panel back above the drawing
    /// afterwards. Nothing by default.
    /// </summary>
    void SetPanelDialogMode( Window panel, bool active )
    {
    }
}

/// <summary>
/// Reads Avalonia's screens and leaves windows where Avalonia puts them. A platform's host adds its native rules for which screens count,
/// their backing scale, and where the drawing and the panel go.
/// </summary>
internal class PreviewDisplays( Func<TopLevel?> owner ) : IPreviewDisplays
{
    public IReadOnlyList<PreviewDisplay> Read( )
    {
        var displays = new List<PreviewDisplay>( );
        foreach ( var screen in Screens( ) )
        {
            var handle = screen.TryGetPlatformHandle( );
            if ( ReadScale( screen, handle ) is not (var scale, var builtIn ) )
            {
                continue;
            }

            if ( !double.IsFinite( scale ) || scale <= 0 )
            {
                continue;
            }

            var display = new PreviewDisplay( handle?.Handle ?? 0, screen.DisplayName ?? "Display", screen.Bounds, screen.Scaling, scale, screen.IsPrimary,
                builtIn )
            {
                WorkingArea = screen.WorkingArea
            };

            displays.Add( display );
        }

        return displays;
    }

    public virtual void Place( Window window, PreviewDisplay display, bool windowed )
    {
    }

    public virtual bool IsValid( Window window, PreviewDisplay display, bool windowed )
    {
        return windowed && window.ClientSize.Width > 0 && window.ClientSize.Height > 0 && window.RenderScaling > 0;
    }

    public virtual void SetInput( Window window, bool drawing, bool windowed )
    {
    }

    public virtual void ConfigurePanel( Window window )
    {
    }

    public virtual void SetPanelDialogMode( Window panel, bool active )
    {
    }

    /// <summary>A screen's backing scale and whether it is built in; null leaves the screen out.</summary>
    protected virtual (double Scale, bool BuiltIn)? ReadScale( Screen screen, IPlatformHandle? handle ) => (screen.Scaling, false);

    private IReadOnlyList<Screen> Screens( ) => owner( )?.Screens?.All ?? [];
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
