using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;

namespace SharpMarker.Desktop.Tests;

/// <summary>
/// A file dialog the panel opens asks the displays host to let it come in front of the panel, and to put the panel back afterwards. A
/// windowed panel is an ordinary window, so it asks for nothing.
/// </summary>
public sealed class PanelDialogModeTests
{
    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task AFileDialogAsksTheDisplaysHostToLetItInFrontOfTheOverlayPanel( bool windowed )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var session = new PreviewSession( );
        var displays = new FakeDisplays( );
        var dialogs = new PdfDialogs( );
        using var panel = new PreviewPanel( new PreviewPanelOptions( windowed ) { SettingsPath = directory.File( "settings.json" ) }, ( ) => { }, session,
            new PreviewPanelServices { Dialogs = dialogs, Displays = displays, Composition = new ImmediateComposition( ) } );

        session.Execute( CommandNames.ImportPdf );
        await session.PdfWork;

        Assert.Equal( 1, dialogs.Calls );
        Assert.Equal( windowed ? [] : [true, false], displays.DialogModes );
    }

    /// <summary>A platform host built on the portable one receives the dialog mode through the displays interface.</summary>
    [AvaloniaFact]
    public async Task AHostBuiltOnThePortableOneReceivesTheDialogMode( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var session = new PreviewSession( );
        PreviewPanel? owner = null;
        var displays = new DialogModeDisplays( ( ) => owner );
        using var panel = new PreviewPanel( new PreviewPanelOptions( Windowed: false ) { SettingsPath = directory.File( "settings.json" ) }, ( ) => { },
            session, new PreviewPanelServices { Dialogs = new PdfDialogs( ), Displays = displays, Composition = new ImmediateComposition( ) } );

        owner = panel;
        session.Execute( CommandNames.ImportPdf );
        await session.PdfWork;

        Assert.Equal( [true, false], displays.DialogModes );
    }

    [AvaloniaFact]
    public void ThePortableDisplaysHostLeavesTheDialogModeAlone( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var panel = new PreviewPanel( new PreviewPanelOptions( Windowed: false ) { SettingsPath = directory.File( "settings.json" ) }, ( ) => { },
            services: new PreviewPanelServices { Displays = new FakeDisplays( ) } );
        IPreviewDisplays portable = new PreviewDisplays( ( ) => panel );
        panel.Topmost = true;

        portable.SetPanelDialogMode( panel, true );
        var during = panel.Topmost;
        portable.SetPanelDialogMode( panel, false );

        Assert.True( during );
        Assert.True( panel.Topmost );
        Assert.False( portable.IsValid( panel, DisplayTestHost.BuiltIn, windowed: false ) );
    }

    /// <summary>A platform host on the portable one, as the Mac host is, that records the dialog mode instead of setting a window level.</summary>
    private sealed class DialogModeDisplays( Func<TopLevel?> owner ) : PreviewDisplays( owner )
    {
        internal List<bool> DialogModes { get; } = [];

        public override void SetPanelDialogMode( Window panel, bool active ) => DialogModes.Add( active );
    }
}
