using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using SharpMarker.Config;

namespace SharpMarker.DesktopPreview;

internal enum UnsavedDecision
{
    Cancel, Save, Discard
}

internal interface IPreviewDialogs
{
    Task<string?> OpenDrawingAsync( Window owner );

    Task<string?> SaveFileAsync( Window owner, string title, string extension, string suggestedPath );

    Task<UnsavedDecision> ConfirmUnsavedAsync( Window owner );
}

internal sealed partial class PreviewDialogs : IPreviewDialogs, IPreviewImagePicker, IPreviewPdfPicker
{
    public async Task<string?> OpenPdfAsync( Window owner )
    {
        var files = await owner.StorageProvider.OpenFilePickerAsync( new FilePickerOpenOptions
        {
            Title = "Choose a PDF",
            AllowMultiple = false,
            FileTypeFilter = [FilePickerFileTypes.Pdf]
        } );

        return files.Count == 0 ? null : RequireLocalPath( files[0] );
    }

    public async Task<string?> OpenImageAsync( Window owner )
    {
        var files = await owner.StorageProvider.OpenFilePickerAsync( new FilePickerOpenOptions
        {
            Title = "Choose an image",
            AllowMultiple = false,
            FileTypeFilter = [FilePickerFileTypes.ImagePng, FilePickerFileTypes.ImageJpg]
        } );

        return files.Count == 0 ? null : RequireLocalPath( files[0] );
    }

    public async Task<string?> OpenDrawingAsync( Window owner )
    {
        var files = await owner.StorageProvider.OpenFilePickerAsync( new FilePickerOpenOptions
        {
            Title = "Open drawing",
            AllowMultiple = false,
            FileTypeFilter = [DrawingType]
        } );

        return files.Count == 0 ? null : RequireLocalPath( files[0] );
    }

    public async Task<string?> SaveFileAsync( Window owner, string title, string extension, string suggestedPath )
    {
        var options = new FilePickerSaveOptions
        {
            Title = title,
            DefaultExtension = extension,
            SuggestedFileName = Path.GetFileName( suggestedPath ),
            FileTypeChoices = [SaveFileType( extension )],
            ShowOverwritePrompt = true
        };
        var directory = Path.GetDirectoryName( suggestedPath );
        if ( !string.IsNullOrEmpty( directory ) )
        {
            options.SuggestedStartLocation = await owner.StorageProvider.TryGetFolderFromPathAsync( directory );
        }

        var file = await owner.StorageProvider.SaveFilePickerAsync( options );

        return file is null ? null : RequireLocalPath( file );
    }

    public async Task<UnsavedDecision> ConfirmUnsavedAsync( Window owner )
    {
        var dialog = new Window
        {
            Title = "Save this drawing?",
            Width = ConfirmationWidth,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        var content = new StackPanel { Margin = new Thickness( DialogMargin ), Spacing = DialogSpacing };
        content.Children.Add( new TextBlock { Text = "Save your drawing before continuing? Unsaved changes will be lost.", TextWrapping = TextWrapping.Wrap } );
        var buttons = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
        AddDecision( buttons, dialog, "Discard", UnsavedDecision.Discard );
        AddDecision( buttons, dialog, "Cancel", UnsavedDecision.Cancel );
        AddDecision( buttons, dialog, "Save…", UnsavedDecision.Save );
        content.Children.Add( buttons );
        dialog.Content = content;

        return await dialog.ShowDialog<UnsavedDecision>( owner );
    }

    private static void AddDecision( Panel buttons, Window dialog, string label, UnsavedDecision decision )
    {
        var button = new Button { Content = label, Margin = new Thickness( ButtonMargin ), IsCancel = decision == UnsavedDecision.Cancel };
        button.Click += ( _, _ ) => dialog.Close( decision );
        buttons.Children.Add( button );
    }

    private static string RequireLocalPath( IStorageFile file )
    {
        var path = file.TryGetLocalPath( );
        if ( path is null )
        {
            throw new IOException( "Choose a file on a local or mounted drive." );
        }

        return path;
    }

    internal static FilePickerFileType SaveFileType( string extension ) => extension switch
    {
        PreviewDrawingFiles.PngExtension => FilePickerFileTypes.ImagePng,
        SharpMarker.Services.TokenNames.Pdf => FilePickerFileTypes.Pdf,
        SharpMarker.Services.TokenNames.Svg => SvgType,
        _ => DrawingType
    };

    private static readonly FilePickerFileType SvgType = new( "SVG image" )
    {
        Patterns = ["*." + SharpMarker.Services.TokenNames.Svg],
        AppleUniformTypeIdentifiers = ["public.svg-image"],
        MimeTypes = ["image/svg+xml"]
    };

    private static readonly FilePickerFileType DrawingType = new( $"{BuildInfo.ProductName} session" )
    {
        Patterns = ["*." + PreviewSessionFileNames.Extension]
    };

    private const int ConfirmationWidth = 440;

    private const int DialogMargin = 20;

    private const int DialogSpacing = 16;

    private const int ButtonMargin = 4;
}
