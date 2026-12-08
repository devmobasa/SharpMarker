using Avalonia.Input;
using SharpMarker.Config;
using SharpMarker.Config.Storage;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class PreviewShortcutTests
{
    [Fact]
    public void UpdatingTheTogglePreservesAllOptionalBindings( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var path = directory.File( "settings.json" );
        var settings = PreviewSettings.Default with
        {
            HoldShortcut = ShortcutBindingTests.Hold,
            StrokeShortcut = ShortcutBindingTests.Stroke,
            PassthroughShortcut = ShortcutBindingTests.Passthrough
        };

        PreviewFileIO.SaveShortcuts( path, settings );
        var toggle = new PreviewShortcut( Key.T, KeyModifiers.Meta );
        PreviewFileIO.SaveShortcut( path, toggle );
        Assert.Equal( settings with { Shortcut = toggle }, PreviewFileIO.LoadShortcuts( path ) );
    }

    [Theory]
    [InlineData( """
        {"Version":2,"Shortcut":{"Key":"D","Modifiers":"Control"},"HoldShortcut":{"Key":"H","Modifiers":"None"}}
        """ )]
    [InlineData( """
        {"Version":2,"Shortcut":{"Key":"D","Modifiers":"Control"},"HoldShortcut":{"Key":"D","Modifiers":"Control"}}
        """ )]
    public void InvalidOrDuplicateOptionalSettingsAreLeftIntact( string contents )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var path = directory.File( "settings.json" );
        File.WriteAllText( path, contents );
        Assert.Throws<InvalidDataException>( ( ) => PreviewFileIO.LoadShortcuts( path ) );
        Assert.Equal( contents, File.ReadAllText( path ) );
    }

    [Theory]
    [InlineData( Key.D, KeyModifiers.Control | KeyModifiers.Shift, 0x02u, (1u << 12) | (1u << 9) )]
    [InlineData( Key.A, KeyModifiers.Meta | KeyModifiers.Alt, 0x00u, (1u << 8) | (1u << 11) )]
    [InlineData( Key.Z, KeyModifiers.Control, 0x06u, 1u << 12 )]
    public void ConfiguredLetterAndLogicalModifiersReachCarbon( Key key, KeyModifiers modifiers, uint nativeKey, uint nativeModifiers )
    {
        var gesture = new PreviewShortcut( key, modifiers );
        Assert.True( gesture.IsValid );
        Assert.Equal( nativeKey, gesture.NativeKeyCode );
        Assert.Equal( nativeModifiers, gesture.NativeModifiers );
    }

    [Fact]
    public void TheMacDefaultIsControlOptionWAndWindowsKeepsCtrlShiftD( )
    {
        var mac = PreviewShortcut.MacDefault;
        var windows = PreviewShortcut.WindowsDefault;

        Assert.True( mac.IsValid );
        Assert.Equal( 0x0du, mac.NativeKeyCode );
        Assert.Equal( (1u << 12) | (1u << 11), mac.NativeModifiers );
        Assert.Equal( "Ctrl+Option+W", mac.Display );
        Assert.Equal( "Ctrl+Shift+D", windows.WindowsDisplay );
        Assert.Equal( OperatingSystem.IsMacOS( ) ? mac : windows, PreviewShortcut.Default );
    }

    // The canvas's commands use logical Control on the Mac too, and a registered global hotkey reaches the toggle before the canvas.
    [Theory]
    [InlineData( "Ctrl+Alt+W", false )]
    [InlineData( "Ctrl+Alt+D", true )]
    [InlineData( "Ctrl+Shift+D", true )]
    public void OnlyTheMacDrawingToggleLeavesEveryCanvasCommandItsDefaultKeys( string chord, bool taken )
    {
        Assert.True( KeybindingSyntax.TryParse( chord, out var toggle, out _ ) );

        var commands = CommandsBoundByDefaultTo( toggle.Chord );

        Assert.Equal( taken, commands.Count > 0 );
    }

    private static List<string> CommandsBoundByDefaultTo( BindingChord chord ) => CommandSpecifications.All
        .Where( command => command.DefaultBindings.Any( binding => IsChord( binding, chord ) ) )
        .Select( command => command.Name )
        .ToList( );

    private static bool IsChord( string binding, BindingChord chord ) => KeybindingSyntax.TryParse( binding, out var parsed, out _ ) && parsed.Chord == chord;

    [Theory]
    [InlineData( Key.D, KeyModifiers.None )]
    [InlineData( Key.D, KeyModifiers.Shift | KeyModifiers.Alt )]
    [InlineData( Key.Space, KeyModifiers.Control )]
    public void TypingChordsAndUnsupportedKeysAreRefused( Key key, KeyModifiers modifiers ) =>
        Assert.False( new PreviewShortcut( key, modifiers ).IsValid );

    [Fact]
    public void SettingsRoundTripWithoutReadingOrCreatingOtherProfiles( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var path = directory.File( "settings.json" );
        Assert.Equal( PreviewShortcut.Default, PreviewFileIO.LoadShortcut( path ) );
        Assert.Empty( Directory.GetFiles( directory.Root ) );
        var gesture = new PreviewShortcut( Key.S, KeyModifiers.Meta | KeyModifiers.Alt );
        PreviewFileIO.SaveShortcut( path, gesture );
        Assert.Equal( gesture, PreviewFileIO.LoadShortcut( path ) );
        PreviewFileIO.SaveShortcut( path, PreviewShortcut.Default );
        Assert.Equal( PreviewShortcut.Default, PreviewFileIO.LoadShortcut( path ) );
        Assert.Single( Directory.GetFiles( directory.Root ) );
        Assert.EndsWith( Path.Combine( "Library", "Application Support", "Wayscriber", "settings.json" ), PreviewFileIO.SettingsPath );
    }

    [Theory]
    [InlineData( "null" )]
    [InlineData( "{\"Version\":99,\"Shortcut\":{\"Key\":\"D\",\"Modifiers\":\"Control\"}}" )]
    [InlineData( "{\"Version\":2,\"Shortcut\":{\"Key\":\"D\",\"Modifiers\":\"None\"}}" )]
    public void InvalidSettingsAreLeftIntact( string contents )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var path = directory.File( "settings.json" );
        File.WriteAllText( path, contents );
        Assert.Throws<InvalidDataException>( ( ) => PreviewFileIO.LoadShortcut( path ) );
        Assert.Equal( contents, File.ReadAllText( path ) );
    }

    [Fact]
    public void BoundedReadAndFailedPublicationPreserveExistingData( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var path = directory.File( "drawing.wayscriber" );
        byte[] original = [1, 2, 3];
        File.WriteAllBytes( path, original );
        Assert.Throws<FileTooLargeException>( ( ) => PreviewFileIO.ReadBounded( path, 2 ) );
        Assert.Throws<IOException>( ( ) => PreviewFileIO.Publish( path, [4, 5], ( _, _ ) => throw new IOException( "Injected publication failure" ) ) );
        Assert.Equal( original, File.ReadAllBytes( path ) );
        Assert.Single( Directory.GetFiles( directory.Root ) );
    }
}
