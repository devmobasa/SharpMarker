using Avalonia.Controls;
using Avalonia.Platform.Storage;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>Asks the user for a folder, so tests can stand in for the dialog.</summary>
internal interface IFolderPicker
{
    /// <summary>Whether the desktop has a dialog for a file to write, or for a folder; without one, asking returns at once with nothing.</summary>
    bool IsAvailable( Control owner, bool file ) => true;

    /// <param name="owner">A control in the window the dialog belongs to.</param>
    /// <param name="title">The dialog's title.</param>
    /// <param name="start">A folder, possibly written with ~, where the dialog opens; or none.</param>
    /// <returns>The folder chosen, as a local path; or null when the dialog is cancelled or the folder has no local path.</returns>
    Task<string?> PickAsync( Control owner, string title, string? start );

    /// <summary>Asks for a file to write; the dialog suggests <paramref name="suggestedName"/> when <paramref name="start"/> names no file.</summary>
    /// <returns>The file chosen, as a local path; or null when the dialog is cancelled or the file has no local path.</returns>
    Task<string?> PickFileAsync( Control owner, string title, string? start, string suggestedName );

    Task<string?> PickSessionFileAsync( Control owner, string title, string start, string suggestedName ) =>
        PickFileAsync( owner, title, start, suggestedName );
}

/// <summary>The window's storage provider: the platform's own folder dialog, through the desktop portal where there is one.</summary>
internal sealed class StorageFolderPicker : IFolderPicker
{
    public bool IsAvailable( Control owner, bool file )
    {
        var storage = TopLevel.GetTopLevel( owner )?.StorageProvider;

        return file ? storage is { CanSave: true } : storage is { CanPickFolder: true };
    }

    public async Task<string?> PickAsync( Control owner, string title, string? start )
    {
        if ( TopLevel.GetTopLevel( owner )?.StorageProvider is not { CanPickFolder: true } storage )
        {
            return null;
        }

        var options = new FolderPickerOpenOptions { Title = title, AllowMultiple = false };
        if ( StartPath( start ) is { } folder )
        {
            options.SuggestedStartLocation = await storage.TryGetFolderFromPathAsync( folder );
        }

        var folders = await storage.OpenFolderPickerAsync( options );

        return folders.Count == 0 ? null : folders[0].TryGetLocalPath( );
    }

    public Task<string?> PickFileAsync( Control owner, string title, string? start, string suggestedName ) =>
        PickFileAsync( owner, title, start, suggestedName, selectingLocation: false );

    public Task<string?> PickSessionFileAsync( Control owner, string title, string start, string suggestedName ) =>
        PickFileAsync( owner, title, start, suggestedName, selectingLocation: true );

    private static async Task<string?> PickFileAsync( Control owner, string title, string? start, string suggestedName, bool selectingLocation )
    {
        if ( TopLevel.GetTopLevel( owner )?.StorageProvider is not { CanSave: true } storage )
        {
            return null;
        }

        var options = new FilePickerSaveOptions
        {
            Title = title,
            SuggestedFileName = suggestedName,
            DefaultExtension = Path.GetExtension( suggestedName ).TrimStart( '.' ),
            ShowOverwritePrompt = !selectingLocation
        };

        var path = selectingLocation ? start : StartPath( start );
        if ( path is { Length: > 0 } )
        {
            options.SuggestedFileName = Path.GetFileName( path ) is { Length: > 0 } name ? name : suggestedName;
            options.SuggestedStartLocation = await storage.TryGetFolderFromPathAsync( Path.GetDirectoryName( path ) ?? path );
        }

        var file = await storage.SaveFilePickerAsync( options );

        return file?.TryGetLocalPath( );
    }

    /// <summary>
    /// The path a box's text names, expanded, for the dialog to open at; none when the text names no usable path, such as only spaces or a
    /// variable that is empty, so the dialog still opens.
    /// </summary>
    internal static string? StartPath( string? start )
    {
        if ( string.IsNullOrWhiteSpace( start ) )
        {
            return null;
        }

        try
        {
            return ConfigPaths.Expand( start, HomePaths.Home( ) );
        }
        catch ( ArgumentException )
        {
            return null;
        }
    }
}
