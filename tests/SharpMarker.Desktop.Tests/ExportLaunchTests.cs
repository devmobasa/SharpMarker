using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Interaction;

namespace SharpMarker.Desktop.Tests;

public sealed class ExportLaunchTests
{
    [Theory]
    [InlineData( "file:///tmp/file" )]
    [InlineData( "http://example.com" )]
    [InlineData( "https://user:pass@example.com" )]
    [InlineData( "javascript:alert(1)" )]
    public async Task LinkValidationRefusesUnsafeTargetsBeforeOpening( string target )
    {
        var called = false;
        var launcher = new PreviewLauncher( ( _, _ ) =>
        {
            called = true;

            return Task.CompletedTask;
        } );
        await Assert.ThrowsAsync<ArgumentException>( ( ) => launcher.OpenAsync( target, PreviewOpenKind.Page, CancellationToken.None ) );
        Assert.False( called );
    }

    [Fact]
    public async Task OpenUsesSeparateLiteralArgumentsAndRequiresExistingFiles( )
    {
        using var files = new ExportTestDirectory( );
        var path = Path.Combine( files.Path, "a 'quoted' $(name).png" );
        File.WriteAllBytes( path, TestImages.Png( ) );
        IReadOnlyList<string>? arguments = null;
        var launcher = new PreviewLauncher( ( args, _ ) =>
        {
            arguments = args;

            return Task.CompletedTask;
        } );
        await launcher.OpenAsync( path, PreviewOpenKind.RevealFile, CancellationToken.None );
        Assert.Equal( OperatingSystem.IsWindows( ) ? [files.Path] : new[] { "-R", path }, arguments );
        await launcher.OpenAsync( files.Path, PreviewOpenKind.Folder, CancellationToken.None );
        Assert.Equal( new[] { files.Path }, arguments );
        await Assert.ThrowsAsync<DirectoryNotFoundException>( ( ) =>
            launcher.OpenAsync( Path.Combine( files.Path, "missing" ), PreviewOpenKind.Folder, CancellationToken.None ) );
        await launcher.OpenAsync( "https://example.com/releases?q=a%20b", PreviewOpenKind.Page, CancellationToken.None );
        Assert.Equal( new[] { "https://example.com/releases?q=a%20b" }, arguments );
        await Assert.ThrowsAsync<FileNotFoundException>( ( ) =>
            launcher.OpenAsync( path + ".missing", PreviewOpenKind.RevealFile, CancellationToken.None ) );
    }

    /// <summary>Windows has no <c>open</c> program, so its shell opens everything but the Mac's Screen Recording settings.</summary>
    [Fact]
    public void WindowsOpensFoldersFilesAndPagesThroughItsShell( )
    {
        var kinds = Enum.GetValues<PreviewOpenKind>( );

        var windows = kinds.Where( kind => PreviewLauncher.OpensThroughWindowsShell( kind, windows: true ) );
        var elsewhere = kinds.Where( kind => PreviewLauncher.OpensThroughWindowsShell( kind, windows: false ) );

        Assert.Equal( new[] { PreviewOpenKind.Folder, PreviewOpenKind.File, PreviewOpenKind.RevealFile, PreviewOpenKind.Page }, windows );
        Assert.Empty( elsewhere );
    }

    [AvaloniaFact]
    public async Task FolderAndTrayEffectsUseNativeLauncherAndRetireBusyState( )
    {
        using var files = new ExportTestDirectory( );
        var launcher = new RecordingLauncher( );
        using var session = new PreviewSession( new PreviewSessionServices { Launcher = launcher } );
        var policy = session.Controller.State.Operations;
        var directory = Path.Combine( files.Path, "new folder" );
        var folder = policy.Admit( OperationSlot.CaptureFolder, UiText.English.Operations );
        await session.RunLaunchEffect( new OpenCaptureDirectory( folder.Id, directory ) );
        Assert.True( Directory.Exists( directory ) );
        Assert.Equal( (directory, PreviewOpenKind.Folder), launcher.Last );
        Assert.False( policy.IsBusy( OperationSlot.CaptureFolder ) );
        var tray = policy.Admit( OperationSlot.TrayLink, UiText.English.Operations );
        await session.RunLaunchEffect( new LaunchTrayLink( tray.Id, "open_release_page", "https://example.com/releases" ) );
        Assert.Equal( ("https://example.com/releases", PreviewOpenKind.Page), launcher.Last );
        Assert.False( policy.IsBusy( OperationSlot.TrayLink ) );
    }

    [AvaloniaFact]
    public async Task OpenLogFolderUsesTheCurrentProfilePath( )
    {
        using var files = new ExportTestDirectory( );
        var launcher = new RecordingLauncher( );
        using var session = new PreviewSession( new PreviewSessionServices { Launcher = launcher, LogFolder = files.Path } );
        var outcome = session.Controller.Execute( CommandNames.OpenLogFolder );
        var request = Assert.Single( outcome.Effects.OfType<LaunchTrayLink>( ) );

        await session.RunLaunchEffect( request );

        Assert.Equal( (files.Path, PreviewOpenKind.Folder), launcher.Last );
        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.TrayLink ) );
    }

    [AvaloniaFact]
    public async Task AFolderRequestedAfterTheLinksEndedOpensNothing( )
    {
        var launcher = new RecordingLauncher( );
        using var session = new PreviewSession( new PreviewSessionServices { Launcher = launcher } );
        var links = new PreviewSessionLinks( session, launcher, null, new( ) );
        links.Dispose( );

        await links.OpenSavedFolderAsync( Path.Combine( Path.GetTempPath( ), "Saved.png" ) );

        Assert.Equal( default, launcher.Last );
    }

    private sealed class RecordingLauncher : IPreviewLauncher
    {
        internal (string Target, PreviewOpenKind Kind) Last { get; private set; }

        public Task OpenAsync( string target, PreviewOpenKind kind, CancellationToken stop )
        {
            Last = (target, kind);

            return Task.CompletedTask;
        }
    }
}
