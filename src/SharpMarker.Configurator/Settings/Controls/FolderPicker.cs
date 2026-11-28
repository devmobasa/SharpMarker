using Avalonia.Controls;
using Avalonia.Platform.Storage;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>Asks the user for a folder, so tests can stand in for the dialog.</summary>
internal interface IFolderPicker
{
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
    public async Task<string?> PickAsync( Control owner, string title, string? start )
    {
        if ( TopLevel.GetTopLevel( owner )?.StorageProvider is not { CanPickFolder: true } storage )
        {
            return null;
        }

        var options = new FolderPickerOpenOptions { Title = title, AllowMultiple = false };
        if ( start is { Length: > 0 } )
        {
            options.SuggestedStartLocation = await storage.TryGetFolderFromPathAsync( ConfigPaths.Expand( start, HomePaths.Home( ) ) );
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

        if ( start is { Length: > 0 } )
        {
            var path = selectingLocation ? start : ConfigPaths.Expand( start, HomePaths.Home( ) );
            options.SuggestedFileName = Path.GetFileName( path ) is { Length: > 0 } name ? name : suggestedName;
            options.SuggestedStartLocation = await storage.TryGetFolderFromPathAsync( Path.GetDirectoryName( path ) ?? path );
        }

        var file = await storage.SaveFilePickerAsync( options );

        return file?.TryGetLocalPath( );
    }
}
