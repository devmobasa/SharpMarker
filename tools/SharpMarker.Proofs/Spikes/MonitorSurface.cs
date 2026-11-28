using System.Text.Json.Nodes;
using Wayland;
using Wayland.SourceGenerator;
using WlrLayerShellUnstable;

namespace SharpMarker.Proofs.Spikes;

/// <summary>
/// One output's full-screen overlay layer surface, filled with a translucent colour of its own at the output's integer scale. It starts
/// with on-demand keyboard interactivity, as the overlay does.
/// </summary>
internal sealed class MonitorSurface : IDisposable, ZwlrLayerSurfaceV1.IEvents, WlSurface.IEvents
{
    private const uint CreateSurfaceOpcode = 0;

    private const uint GetLayerSurfaceOpcode = 0;

    private const int BytesPerPixel = 4;

    /// <summary>Premultiplied BGRA fills, one per surface index, so screenshots show which surface covers which output.</summary>
    private static readonly byte[][] Fills = [[0x40, 0x10, 0x00, 0x40], [0x00, 0x20, 0x40, 0x40], [0x10, 0x40, 0x10, 0x40]];

    private readonly MonitorSurfaces _owner;

    private readonly int _index;

    private readonly MonitorOutput _output;

    private readonly ZwlrLayerSurfaceV1 _layer;

    private WlShmPool? _pool;

    private WlBuffer? _buffer;

    public MonitorSurface( MonitorSurfaces owner, int index, MonitorOutput output )
    {
        _owner = owner;
        _index = index;
        _output = output;
        Surface = MonitorSurfaces.Child( owner.Compositor, CreateSurfaceOpcode, WlSurface.BindFactory, [WlArgument.NewId] );
        Surface.Events = this;

        using var name = new Utf8Buffer( LocalNames.Namespace );
        _layer = MonitorSurfaces.Child( owner.Layers, GetLayerSurfaceOpcode, ZwlrLayerSurfaceV1.BindFactory,
            [WlArgument.NewId, Surface, output.Output, ( uint ) ZwlrLayerShellV1.LayerEnum.Overlay, name] );

        _layer.Events = this;
        _layer.SetAnchor( ZwlrLayerSurfaceV1.AnchorEnum.Top |
                          ZwlrLayerSurfaceV1.AnchorEnum.Bottom |
                          ZwlrLayerSurfaceV1.AnchorEnum.Left |
                          ZwlrLayerSurfaceV1.AnchorEnum.Right );

        _layer.SetExclusiveZone( -1 );
        _layer.SetSize( 0, 0 );
        SetKeyboard( ZwlrLayerSurfaceV1.KeyboardInteractivityEnum.OnDemand );
    }

    public WlSurface Surface { get; }

    public bool Drawn { get; private set; }

    public void SetKeyboard( ZwlrLayerSurfaceV1.KeyboardInteractivityEnum mode )
    {
        _layer.SetKeyboardInteractivity( mode );
        Surface.Commit( );
    }

    public void OnConfigure( uint serial, uint width, uint height )
    {
        _layer.AckConfigure( serial );
        Draw( checked(( int ) width), checked(( int ) height) );
        _owner.Report( LocalNames.Configure, new JsonObject
        {
            [LocalNames.Surface] = _index,
            [LocalNames.Output] = _output.Name,
            [LocalNames.Width] = width,
            [LocalNames.Height] = height,
            [LocalNames.Scale] = _output.Scale
        } );
    }

    public void OnClosed( ) => _owner.Report( LocalNames.Closed, new JsonObject { [LocalNames.Surface] = _index } );

    public void OnEnter( WlOutput output ) =>
        _owner.Report( LocalNames.SurfaceEnter, new JsonObject { [LocalNames.Surface] = _index, [LocalNames.Output] = _owner.NameOf( output ) } );

    public void OnLeave( WlOutput output ) =>
        _owner.Report( LocalNames.SurfaceLeave, new JsonObject { [LocalNames.Surface] = _index, [LocalNames.Output] = _owner.NameOf( output ) } );

    public void OnPreferredBufferScale( int factor ) =>
        _owner.Report( LocalNames.PreferredScale, new JsonObject { [LocalNames.Surface] = _index, [LocalNames.Scale] = factor } );

    public void OnPreferredBufferTransform( WlOutput.TransformEnum transform )
    {
    }

    /// <summary>A fresh buffer at the output's scale from a file in the private runtime folder, which the compositor maps.</summary>
    private void Draw( int width, int height )
    {
        var scale = _output.Scale;
        var (pixelsWide, pixelsHigh) = (width * scale, height * scale);
        var stride = pixelsWide * BytesPerPixel;
        var length = stride * pixelsHigh;
        var pixels = new byte[length];
        var fill = Fills[_index % Fills.Length];
        for ( var offset = 0; offset < length; offset += BytesPerPixel )
        {
            fill.CopyTo( pixels, offset );
        }

        var path = Path.Combine( _owner.Runtime, LocalNames.BufferPrefix + _index.ToString( System.Globalization.CultureInfo.InvariantCulture ) );
        File.WriteAllBytes( path, pixels );

        using ( var file = File.Open( path, FileMode.Open, FileAccess.ReadWrite ) )
        {
            _buffer?.Destroy( );
            _pool?.Destroy( );
            _pool = _owner.Shm.CreatePool( checked(( int ) file.SafeFileHandle.DangerousGetHandle( )), length );
            _buffer = _pool.CreateBuffer( 0, pixelsWide, pixelsHigh, stride, WlShm.FormatEnum.Argb8888 );
        }

        File.Delete( path );
        Surface.SetBufferScale( scale );
        Surface.Attach( _buffer, 0, 0 );
        Surface.DamageBuffer( 0, 0, pixelsWide, pixelsHigh );
        Surface.Commit( );
        Drawn = true;
    }

    public void Dispose( )
    {
        _layer.Destroy( );
        Surface.Destroy( );
        _buffer?.Destroy( );
        _pool?.Destroy( );
    }
}

file static class LocalNames
{
    internal const string BufferPrefix = "monitor-surface-";

    internal const string Closed = "closed";

    internal const string Configure = "configure";

    internal const string Height = "height";

    internal const string Namespace = "wayscriber-monitor-spike";

    internal const string Output = "output";

    internal const string PreferredScale = "surface.scale";

    internal const string Scale = "scale";

    internal const string Surface = "surface";

    internal const string SurfaceEnter = "surface.enter";

    internal const string SurfaceLeave = "surface.leave";

    internal const string Width = "width";
}
