using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Rendering;

namespace SharpMarker.Services.Capture;

/// <summary>A page's SVG, and the page's name for {page}.</summary>
public sealed record SvgFile( byte[] Svg, string Page );

/// <summary>The SVG files made, one for each page in order, or why they could not be.</summary>
public union SvgPrepared( IReadOnlyList<SvgFile>, WorkerNotice );

/// <summary>Scenes of a session snapshot as SVG files, on a worker; no overlay or owner-thread state enters it.</summary>
public static class SvgExportService
{
    /// <param name="rasterScale">Pixels per unit for a page drawn as a picture, as for a scene with a redaction: the output's own.</param>
    public static SvgPrepared Prepare( Session snapshot, IReadOnlyList<PdfScene> pages, float rasterScale, Func<AssetId, ReadOnlyMemory<byte>?> assets,
        CancellationToken stop, InkColors? colors = null, Action<int, int>? progress = null )
    {
        var metadata = snapshot.Document.Assets;
        var scenes = snapshot.Document.Scenes.ToDictionary( scene => scene.Id );
        var rendered = new List<PdfPage>( pages.Count );
        foreach ( var page in pages )
        {
            stop.ThrowIfCancellationRequested( );
            if ( !scenes.TryGetValue( page.Scene, out var scene ) )
            {
                return new FixedWorkerNotice( WorkerNoticeId.ExportSceneGone );
            }

            if ( ExportPreparationService.MissingImage( scene, metadata, assets ) is { } missing )
            {
                return pages.Count == 1 ? missing : new SceneExportFailedNotice( scene.Name, missing );
            }

            rendered.Add( new( scene, snapshot.Document.BackdropOf( scene ), page.View ) );
        }

        try
        {
            var files = DocumentSvg.Render( rendered, rasterScale, assets, id => metadata.GetValueOrDefault( id ), stop: stop, colors: colors,
                progress: progress );

            IReadOnlyList<SvgFile> prepared = [.. files.Select( ( svg, index ) => new SvgFile( svg, rendered[index].Scene.Name ) )];

            return prepared;
        }
        catch ( Exception error ) when ( error is ArgumentException or InvalidOperationException )
        {
            return new SvgRenderFailedNotice( error.Message );
        }
    }
}
