using Microsoft.Extensions.Logging;
using SharpMarker.Interaction.Operations;
using SharpMarker.Services.Portals;

namespace SharpMarker.Services.Images;

public sealed class ImageFileImportService( ILogger logger, FileChooserText text, string? busAddress = null )
{
    public async Task<FileChooserOutcome> ChooseAsync( HelperCommand? fallback, CancellationToken stop )
    {
        var portal = await new PortalFileChooser( logger, text, busAddress )
            .OpenPngAsync( text.ChooseImage, stop )
            .ConfigureAwait( false );

        return portal switch
        {
            FileChooserOutcome.Unavailable when fallback is not null => await new PickerHelper( )
                .PickAsync( fallback, stop )
                .ConfigureAwait( false ),
            FileChooserOutcome.Ended ended when ended.AfterRequest < TimeSpan.FromMilliseconds( 250 ) => new FileChooserOutcome.Failed(
                WorkerNoticeId.FileChooserNotOpened ),
            FileChooserOutcome.Ended => new FileChooserOutcome.Cancelled( ),
            _ => portal
        };
    }

    public static ImageAdmission Read( string path, CancellationToken stop )
    {
        try
        {
            var bytes = BoundedRegularFiles.Read( path, 32 * 1024 * 1024, stop );

            return ImageImporter.Admit( bytes, stop );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            return new( null, null, WorkerNoticeId.ImageReadFailed );
        }
    }
}
