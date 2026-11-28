using Microsoft.Extensions.Logging;
using SharpMarker.Config;
using SharpMarker.Platform.Wayland;

namespace SharpMarker.App;

internal sealed partial class SettingsCoordinator
{
    /// <summary>The system font catalogue reaches the owner once enumerated, off the owner thread.</summary>
    internal Task LoadFonts( Task<FontCatalog> enumeration ) => LoadFontsAsync( enumeration, _completions );

    private static async Task LoadFontsAsync( Task<FontCatalog> enumeration, OwnerCompletionQueue<OwnerResult> completions )
    {
        var fonts = await enumeration.ConfigureAwait( false );
        completions.Post( new FontsFound( fonts ) );
    }

    internal void ConfigureFonts( FontCatalog fonts )
    {
        _configuration.ValidateFonts( fonts );
        _controller.ConfigureFonts( fonts );
        foreach ( var issue in Loaded.Issues.Where( issue => issue.Error is SettingsError.UnknownFont or SettingsError.FontCatalogUnavailable ) )
        {
            _logger.LogWarning( "Font configuration issue: {Key}: {Error}.", issue.Key, issue.Error );
        }
    }
}
