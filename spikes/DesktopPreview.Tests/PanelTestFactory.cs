using Avalonia.Controls;

namespace SharpMarker.DesktopPreview.Tests;

/// <summary>Headless windows have no CGDirectDisplayID or native compositor. Other panel tests use immediate framework acknowledgements.</summary>
internal static class PanelTestFactory
{
    internal static PreviewPanel Create( bool windowed, Action quit, PreviewSession? session = null, IPreviewDialogs? dialogs = null,
        string? settingsPath = null, IPreviewLifecycleSource? lifecycleSource = null, IPreviewComposition? composition = null,
        bool windowedSample = true )
    {
        var temporary = settingsPath is null ? new PreviewTemporaryDirectory( ) : null;
        var path = settingsPath ?? temporary!.File( "settings.json" );
        var panel = new PreviewPanel( windowed, quit, session, dialogs, path, lifecycleSource, new WindowedDisplays( ),
            composition ?? new ImmediateComposition( ), windowedSample: windowedSample );
        panel.Closed += ( _, _ ) => temporary?.Dispose( );

        return panel;
    }

    private sealed class WindowedDisplays : IPreviewDisplays
    {
        public IReadOnlyList<PreviewDisplay> Read( ) => [DisplayTestHost.BuiltIn with { BackingScale = 1 }];

        public void Place( Window window, PreviewDisplay display, bool windowed )
        {
        }

        public bool IsValid( Window window, PreviewDisplay display, bool windowed ) => window.ClientSize.Width > 0 && window.ClientSize.Height > 0;

        public void SetInput( Window window, bool drawing, bool windowed )
        {
        }

        public void ConfigurePanel( Window window )
        {
        }
    }
}
