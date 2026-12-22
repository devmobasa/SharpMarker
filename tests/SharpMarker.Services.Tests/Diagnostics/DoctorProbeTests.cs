using SharpMarker.Config;
using SharpMarker.Services.Diagnostics;
using SharpMarker.Services.Processes;

namespace SharpMarker.Services.Tests;

[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
public sealed class DoctorProbeTests : IDisposable
{
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds( 10 );

    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory( "sm-doctor-" );

    public void Dispose( ) => _root.Delete( true );

    [Theory]
    [InlineData( "notify-send", "--version", DoctorFeature.DesktopNotifications )]
    [InlineData( "pdfinfo", "-v", DoctorFeature.PdfImport )]
    public async Task TheSetupCheckProbesEveryProgramTheResultNames( string program, string versionArgument, DoctorFeature feature )
    {
        var paths = new AppPaths( _root.FullName, _root.FullName, _root.FullName, _root.FullName );
        var system = new DoctorSystem( paths, new( ), _ => null, _root.FullName, _root.FullName,
            _ => throw new InvalidOperationException( "Only the chosen tool should be probed." ) )
        {
            Runner = new AnsweringRunner( arguments =>
            {
                Assert.Equal( [versionArgument], arguments );

                return new( -1, [], "missing", ProcessFailure.Start ) { ExecutableMissing = true };
            } )
        };
        var probe = Assert.Single( system.Probes( ).Tools, item => item.Name == program );
        var result = await probe.Read( TestContext.Current.CancellationToken );
        Assert.Equal( program, result.Name );
        Assert.Equal( DoctorToolState.Missing, result.State );
        Assert.Contains( feature, result.Features );
    }

    [Fact]
    public async Task TesseractReportsItsVersionWithoutItsNameItsLanguagesAndTheConfiguredOnesItLacks( )
    {
        var tesseract = new AnsweringRunner( arguments => arguments[0] switch
        {
            "--version" => Printed( "tesseract 5.5.3\n leptonica-1.87.0\n" ),
            _ => Printed( "List of available languages in \"/usr/share/tessdata/\" (3):\nosd\neng\n" )
        } );

        var tool = await ToolProbe.TesseractAsync( tesseract, "tesseract", "eng+deu", Deadline, TestContext.Current.CancellationToken );

        Assert.Equal( DoctorToolState.Found, tool.State );
        Assert.Equal( "5.5.3", tool.Version );
        Assert.Equal( ["eng", "osd"], tool.Languages );
        Assert.Equal( ["deu"], tool.MissingLanguages );
    }

    [Fact]
    public async Task TesseractThatAnswersItsVersionButNotItsLanguagesSaysWhyTheLanguagesAreUnknown( )
    {
        var tesseract = new AnsweringRunner( arguments => arguments[0] switch
        {
            "--version" => Printed( "tesseract 5.5.3\n" ),
            _ => new( 1, [], "error opening tessdata\n" )
        } );

        var tool = await ToolProbe.TesseractAsync( tesseract, "tesseract", "eng", Deadline, TestContext.Current.CancellationToken );

        Assert.Equal( (DoctorToolState.Found, "5.5.3", "error opening tessdata"), (tool.State, tool.Version, tool.Detail) );
        Assert.Empty( tool.Languages );
        Assert.Empty( tool.MissingLanguages );
    }

    [Theory]
    [InlineData( " V....D libx264              libx264 H.264 / AVC (codec h264)\n", "" )]
    [InlineData( " V....D libopenh264          OpenH264 H.264 / AVC (codec h264)\n", "" )]
    [InlineData( " V....D h264_vaapi           H.264/AVC (VAAPI), unlike libx264 (codec h264)\n V.S..D mpeg4  MPEG-4 part 2\n", "libx264 libopenh264" )]
    [InlineData( null, "" )]
    public async Task FfmpegReportsTheH264EncodersItLacksWhenItHasNone( string? encoders, string missing )
    {
        var ffmpeg = new AnsweringRunner( arguments => arguments[^1] switch
        {
            "-version" => Printed( "ffmpeg version 8.0 Copyright (c)\n" ),
            "-encoders" when encoders is not null => Printed( "Encoders:\n V..... = Video\n ------\n" + encoders ),
            _ => new( 1, [], "Unrecognized option\n" )
        } );

        var tool = await ToolProbe.FfmpegAsync( ffmpeg, "ffmpeg", Deadline, TestContext.Current.CancellationToken );

        Assert.Equal( DoctorToolState.Found, tool.State );
        Assert.Equal( missing.Split( ' ', StringSplitOptions.RemoveEmptyEntries ), tool.MissingEncoders );
        Assert.Equal( [DoctorFeature.ReplayExport, DoctorFeature.ScreenRecording], tool.Features );
        Assert.Null( tool.Detail );
    }

    [Fact]
    public async Task AnAbsentToolIsMissingAndOneThatFailsSaysHow( )
    {
        var missing = new AnsweringRunner( _ => new( -1, [], "No such file or directory", ProcessFailure.Start ) { ExecutableMissing = true } );
        var failing = new AnsweringRunner( _ => new( 3, [], "broken pipe\n" ) );

        var absent = await ToolProbe.ClipboardAsync( missing, "wl-copy", Deadline, TestContext.Current.CancellationToken );
        var failed = await ToolProbe.ClipboardAsync( failing, "wl-copy", Deadline, TestContext.Current.CancellationToken );

        Assert.Equal( (DoctorToolState.Missing, ( string? ) null), (absent.State, absent.Version) );
        Assert.Equal( (DoctorToolState.Failed, "broken pipe"), (failed.State, failed.Detail) );
        Assert.Equal( [DoctorFeature.Clipboard], absent.Features );
    }

    [Fact]
    public async Task AToolPastItsDeadlineIsReportedAsTimedOut( )
    {
        var slow = new AnsweringRunner( _ => new( -1, [], "", ProcessFailure.Timeout ) );

        var tool = await ToolProbe.ClipboardAsync( slow, "wl-copy", TimeSpan.FromMilliseconds( 200 ), TestContext.Current.CancellationToken );

        Assert.Equal( (DoctorToolState.Failed, nameof( ProcessFailure.Timeout )), (tool.State, tool.Detail) );
    }


    [Theory]
    [InlineData( "/home/ada/.config/x.json", "~/.config/x.json" )]
    [InlineData( "/home/ada", "~" )]
    [InlineData( "/home/adam/x", "/home/adam/x" )]
    [InlineData( "/etc/x", "/etc/x" )]
    [Trait( "Category", "WindowsKnownFailure" )]
    public void PathsUnderHomeAreShownFromTilde( string path, string shown )
    {
        Assert.Equal( shown, PathProbe.Shown( path, "/home/ada/" ) );
    }

    [Fact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public void EveryOwnedPathIsListedWithItsSizeAndNothingIsCreated( )
    {
        var paths = new AppPaths( Folder( "state" ), Folder( "config" ), _root.FullName, Folder( "data" ) );
        Directory.CreateDirectory( Path.GetDirectoryName( paths.Config )! );
        File.WriteAllText( paths.Config, "{}" );

        var listed = PathProbe.Read( paths, new AppConfig( ), _root.FullName );

        Assert.Equal( Enum.GetValues<DoctorPathId>( ), listed.Select( path => path.Id ) );
        var config = listed[0];
        Assert.Equal( ("~/config/wayscriber/config.json", true, false, 2L), (config.Path, config.Exists, config.Folder, config.Bytes) );
        Assert.All( listed.Skip( 1 ), path => Assert.False( path.Exists ) );
        Assert.False( Directory.Exists( paths.StateDirectory ) );
    }

    [Fact]
    public void TheDaemonIsFoundThroughTheProcessThatHoldsItsLock( )
    {
        var processes = Directory.CreateDirectory( Folder( "proc" ) ).FullName;
        var target = Path.Combine( _root.FullName, "daemon.lock" );
        Descriptor( processes, "self", "3", target );
        Descriptor( processes, "41", "3", Path.Combine( _root.FullName, "other" ) );
        Descriptor( processes, "42", "7", target );

        Assert.Equal( 42, DaemonProbe.Holder( processes, target ) );
        Assert.Null( DaemonProbe.Holder( processes, Path.Combine( _root.FullName, "none" ) ) );
    }

    [Fact]
    public void AProfileWithoutALockHasNoDaemon( )
    {
        Assert.Equal( new DoctorDaemon( false, null, null ), DaemonProbe.Read( Folder( "state" ), TimeProvider.System ) );
    }

    [Fact]
    public void TheLanguageReportsItsSourceAndTheFontThatDrawsChinese( )
    {
        var environment = new UiLanguageEnvironment( Override: UiLanguageNames.SimplifiedChinese );

        var covered = LanguageProbe.Read( UiLanguageNames.English, environment, _ => true, _ => "Noto Sans CJK SC" );
        var uncovered = LanguageProbe.Read( "auto", new UiLanguageEnvironment( ), _ => false, _ => "Fallback" );

        Assert.Equal( new DoctorLanguage( "zh-CN", "en", "zh-CN", "Noto Sans CJK SC" ), covered );
        Assert.Equal( new DoctorLanguage( "en", "auto", null, null ), uncovered );
    }

    [Theory]
    [InlineData( """{"version":"0.56.2","tag":"v0.56.2"}""", "0.56.2" )]
    [InlineData( """{"tag":"v0.41.0"}""", "v0.41.0" )]
    [InlineData( "not json", null )]
    public void HyprlandNamesItsReleaseInVersionOrTag( string json, string? version )
    {
        Assert.Equal( version, DesktopProbe.HyprlandVersion( json ) );
    }

    [Fact]
    public void ProtocolRowsFollowTheBoundOrderWithTheAdvertisedVersions( )
    {
        var wayland = WaylandProtocolCatalog.Reached( ["wl_shm", "wp_presentation", "made_up_v1"], new Dictionary<string, uint> { ["wl_shm"] = 2 } );

        Assert.Equal( DoctorReach.Reached, wayland.Reach );
        (string, uint?, DoctorNeed)[] expected =
            [("wl_shm", 2u, DoctorNeed.Required), ("wp_presentation", null, DoctorNeed.Optional), ("made_up_v1", null, DoctorNeed.Optional)];

        Assert.Equal( expected, wayland.Protocols.Select( protocol => (protocol.Interface, protocol.Version, protocol.Need) ) );

        Assert.Empty( wayland.Protocols[2].Features );
    }

    private string Folder( string name ) => Path.Combine( _root.FullName, name );

    private static void Descriptor( string processes, string process, string descriptor, string target )
    {
        var folder = Directory.CreateDirectory( Path.Combine( processes, process, "fd" ) ).FullName;
        File.CreateSymbolicLink( Path.Combine( folder, descriptor ), target );
    }

    private static ProcessResult Printed( string output ) => new( 0, System.Text.Encoding.UTF8.GetBytes( output ), "" );

    /// <summary>Answers for a helper program by its arguments, as the probes read it, without starting a process.</summary>
    private sealed class AnsweringRunner( Func<IReadOnlyList<string>, ProcessResult> answer ) : IProcessRunner
    {
        public Task<ProcessResult> RunAsync( string executable, IReadOnlyList<string> arguments, ProcessLimits limits, ReadOnlyMemory<byte>? input = null,
            CancellationToken cancellationToken = default, Func<ReadOnlyMemory<byte>, bool>? ready = null,
            IReadOnlyDictionary<string, string?>? environment = null, Func<Stream, CancellationToken, Task>? feed = null ) =>
            Task.FromResult( answer( arguments ) );
    }
}
