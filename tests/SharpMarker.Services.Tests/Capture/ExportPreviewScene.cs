using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Rendering;
using SharpMarker.Services.Capture;

namespace SharpMarker.Services.Tests;

/// <summary>One canvas export at its native size: the scene, what stands behind it and the images it shows.</summary>
internal sealed record ExportPreviewScene( string Name, Scene Scene, Backdrop Backdrop, Viewport Viewport, int Width, int Height )
{
    public ImmutableDictionary<AssetId, AssetInfo> Metadata { get; init; } = ImmutableDictionary<AssetId, AssetInfo>.Empty;

    public ImmutableDictionary<AssetId, byte[]> Assets { get; init; } = ImmutableDictionary<AssetId, byte[]>.Empty;

    /// <summary>An annotated export, which keeps the viewport's verified frozen desktop under the drawings.</summary>
    public bool Annotated { get; init; }

    public ExportPlan Plan => new( Width, Height, Width / Viewport.Size.Width, null, null );

    public ReadOnlyMemory<byte>? Read( AssetId id )
    {
        if ( Assets.TryGetValue( id, out var png ) )
        {
            return png;
        }

        return null;
    }

    public AssetInfo? Info( AssetId id ) => Metadata.GetValueOrDefault( id );

    /// <summary>The image the export prepares, as the worker asks for it: for the review card, or for a direct export with no preview.</summary>
    public async Task<ReviewImage> PrepareAsync( CancellationToken stop, bool preview = true )
    {
        var prepared = await new ExportPreparationService( )
            .PrepareAsync( Scene, Backdrop, Viewport, Plan, Metadata, Read, Annotated, stop, preview: preview )
            .ConfigureAwait( false );

        return Assert.IsType<ReviewImage>( prepared.Value );
    }

    /// <summary>The same render as a PNG on its own, as an export that needs no review encodes it.</summary>
    public byte[] Png( ) => DocumentRaster.Render( Scene, Backdrop, ExportedViewport, Width, Height, Read, Info );

    /// <summary>What the export draws behind the page: a live page of a canvas export keeps no frozen desktop.</summary>
    public Viewport ExportedViewport => Backdrop.IsLive && !Annotated ? Viewport with { Frozen = null } : Viewport;

    public override string ToString( ) => Name;
}
