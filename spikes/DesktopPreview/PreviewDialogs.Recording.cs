using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;

namespace SharpMarker.DesktopPreview;

internal interface IPreviewRecordingPicker
{
    Task<PreviewDisplay?> ChooseRecordingDisplayAsync( Window owner, IReadOnlyList<PreviewDisplay> displays, PreviewDisplay? selected, CancellationToken stop );
}

internal sealed partial class PreviewDialogs : IPreviewRecordingPicker
{
    public async Task<PreviewDisplay?> ChooseRecordingDisplayAsync( Window owner, IReadOnlyList<PreviewDisplay> displays, PreviewDisplay? selected,
        CancellationToken stop )
    {
        var dialog = new Window
        {
            Title = "Choose a display to record",
            Width = ConfirmationWidth,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };

        // display choice
        var content = new StackPanel { Margin = new Thickness( DialogMargin ), Spacing = DialogSpacing };

        var choices = new ComboBox { ItemsSource = DisplayNames( displays ) };
        choices.SelectedIndex = SelectedDisplayIndex( displays, selected );

        content.Children.Add( choices );

        // cancel
        var buttons = new WrapPanel( );

        var cancel = new Button { Content = "Cancel", IsCancel = true, Margin = new Thickness( ButtonMargin ) };
        cancel.Click += ( _, _ ) => dialog.Close( );

        buttons.Children.Add( cancel );

        // record
        var record = new Button { Content = "Record", IsDefault = true, IsEnabled = displays.Count > 0, Margin = new Thickness( ButtonMargin ) };
        record.Click += ( _, _ ) => dialog.Close( displays[choices.SelectedIndex] );

        buttons.Children.Add( record );

        content.Children.Add( buttons );

        dialog.KeyDown += ( _, args ) =>
        {
            if ( args.Key == Key.Escape )
            {
                dialog.Close( );
            }
        };

        dialog.Content = content;

        using var cancelled = stop.Register( ( ) => Dispatcher.UIThread.Post( ( ) => dialog.Close( ) ) );
        stop.ThrowIfCancellationRequested( );

        return await dialog.ShowDialog<PreviewDisplay?>( owner );
    }

    private static string[] DisplayNames( IReadOnlyList<PreviewDisplay> displays ) => displays
        .Select( display => display.Name )
        .ToArray( );

    private static int SelectedDisplayIndex( IReadOnlyList<PreviewDisplay> displays, PreviewDisplay? selected )
    {
        for ( var index = 0; index < displays.Count; index++ )
        {
            if ( displays[index].Id == selected?.Id )
            {
                return index;
            }
        }

        return 0;
    }
}
