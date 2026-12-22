using System.Text.Json;
using SharpMarker.Config;

namespace SharpMarker.App.Tests;

public sealed partial class WayscriberImportCommandTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task ReportAbbreviatesOnlyPathsInsideHomeUnlessVerbose( bool verbose )
    {
        using var fixture = new ReportFixture( );
        var home = Profile( fixture.Root, "HOME" );
        var inside = Path.Combine( home, "lessons", "inside.wayscriber-session" );
        var boundary = Path.Combine( home + "2", "outside.wayscriber-session" );
        foreach ( var path in new[] { inside, boundary } )
        {
            Directory.CreateDirectory( Path.GetDirectoryName( path )! );
            File.WriteAllText( path, "{\"version\":8,\"boards\":[{\"id\":\"whiteboard\",\"pages\":[{\"shapes\":[]}]}]}" );
        }

        File.WriteAllText( Path.Combine( fixture.Data, "sessions.json" ),
            JsonSerializer.Serialize( new { sessions = new[] { new { path = inside }, new { path = boundary } } } ) );
        var arguments = new List<string> { "--import-wayscriber", "--dry-run" };
        if ( verbose )
        {
            arguments.Add( "--verbose" );
        }

        var result = await Run( fixture.Root, [.. arguments] );
        Assert.Equal( 0, result.ExitCode );
        Assert.Contains( boundary, result.Output );
        Assert.Contains( verbose ? inside : "~/lessons/inside.wayscriber-session", result.Output );
        if ( !verbose )
        {
            Assert.DoesNotContain( inside, result.Output );
        }
    }

    [Fact]
    public async Task MissingCatalogueEntriesHaveOneSummaryAndAreListedOnlyWhenVerbose( )
    {
        using var fixture = new ReportFixture( );
        var missing = Enumerable.Range( 0, 1040 )
            .Select( index => new { path = Path.Combine( fixture.Root.FullName, "gone", $"lecture-{index % 520}.wayscriber-session" ) } );
        File.WriteAllText( Path.Combine( fixture.Data, "sessions.json" ), JsonSerializer.Serialize( new { sessions = missing } ) );

        var compact = await Run( fixture.Root, "--import-wayscriber", "--dry-run" );

        Assert.Equal( 0, compact.ExitCode );
        Assert.Contains( "Missing: 1040 catalogue entries point at files that no longer exist.", compact.Output );
        Assert.DoesNotContain( "Invalid\t", compact.Output );
        Assert.DoesNotContain( "lecture-", compact.Output );
        Assert.Single( compact.Output.Split( '\n' ), line => line.StartsWith( "Missing:", StringComparison.Ordinal ) );

        var verbose = await Run( fixture.Root, "--import-wayscriber", "--dry-run", "--verbose", "--language=zh-CN" );

        Assert.Equal( 0, verbose.ExitCode );
        Assert.Contains( "缺失：1040 个目录条目指向已不存在的文件。", verbose.Output );
        var missingLines = verbose.Output
            .Split( '\n' )
            .Count( line => line.StartsWith( "缺失\t", StringComparison.Ordinal ) );

        Assert.Equal( 1040, missingLines );
    }

    [Fact]
    public async Task ValuesAreReadableAndTranslatedColoursExplainTheirMapping( )
    {
        using var fixture = new ReportFixture( """
                                                [drawing]
                                                default_color='红色'
                                                font_family='字体'
                                                [keybindings]
                                                undo=['Ctrl+Z','Ctrl+Y']
                                                """ );
        var result = await Run( fixture.Root, "--import-wayscriber", "--dry-run", "--verbose" );

        Assert.Equal( 0, result.ExitCode );
        Assert.Contains( "Mapped\tdrawing.default_color\tdrawing.defaultColor\tred\tTranslated colour name: 红色", result.Output );
        Assert.Contains( "drawing.fontFamily\t字体", result.Output );
        Assert.Contains( "keybindings.undo\tkeybindings.edit.undo\tCtrl+Z, Ctrl+Y", result.Output );
        Assert.DoesNotContain( "\\u", result.Output );
        Assert.DoesNotContain( "[\"", result.Output );
    }

    [Theory]
    [InlineData( "字体, 另一字体", "\"字体, 另一字体\"" )]
    [InlineData( "字体 \"引用\"", "\"字体 \\\"引用\\\"\"" )]
    public async Task ValuesWithCommasOrQuotesRemainUnambiguous( string value, string expected )
    {
        using var fixture = new ReportFixture( "[drawing]\nfont_family='" + value + "'" );

        var result = await Run( fixture.Root, "--import-wayscriber", "--dry-run", "--verbose" );

        Assert.Equal( 0, result.ExitCode );
        Assert.Contains( "Mapped\tdrawing.font_family\tdrawing.fontFamily\t" + expected + "\n", result.Output );
    }

    [Theory]
    [InlineData( "en", "Mapped", "Translated colour name: 红色" )]
    [InlineData( "zh-CN", "已映射", "已读取本地化颜色名称：红色" )]
    public async Task CompactReportKeepsTheTranslatedColourNote( string language, string mapped, string note )
    {
        using var fixture = new ReportFixture( "[drawing]\ndefault_color='红色'" );

        var result = await Run( fixture.Root, "--import-wayscriber", "--dry-run", "--language=" + language );

        Assert.Equal( 0, result.ExitCode );
        Assert.Contains( mapped + "\tdrawing.default_color\tdrawing.defaultColor\tred\t" + note, result.Output );
    }

    [Fact]
    public async Task CompactReportGroupsSkippedSettingsByImmediateParentAndKeepsOtherEntries( )
    {
        using var fixture = new ReportFixture( """
                                                config_revision=1
                                                [ui.toolbar]
                                                backend='auto'
                                                top_offset=4
                                                future_one=true
                                                future_two=true
                                                scale='invalid'
                                                [ui.toolbar.items]
                                                hidden=['pen']
                                                shown=['eraser']
                                                [ui.input_hud]
                                                mode='all'
                                                [presets.slot_1]
                                                name='First'
                                                tool='pen'
                                                [presets.slot_2]
                                                name='Second'
                                                [export.pdf.labels]
                                                font_family='Sans'
                                                padding_x=4
                                                [drawing]
                                                default_color='红色'
                                                default_thickness='invalid'
                                                """ );

        var compact = await Run( fixture.Root, "--import-wayscriber", "--dry-run" );

        Assert.Equal( 1, compact.ExitCode );
        Assert.Contains( "Settings: Mapped 1, Skipped 11, Unknown 2, Invalid 2", compact.Output );
        Assert.Contains( "Skipped\tconfig_revision\n", compact.Output );
        Assert.Contains( "Skipped\tui.toolbar.* ×2\n", compact.Output );
        Assert.Contains( "Skipped\tui.toolbar.items.* ×2\n", compact.Output );
        Assert.Contains( "Skipped\tui.input_hud.mode\n", compact.Output );
        Assert.Contains( "Skipped\tpresets.slot_1.* ×2\n", compact.Output );
        Assert.Contains( "Skipped\tpresets.slot_2.name\n", compact.Output );
        Assert.Contains( "Skipped\texport.pdf.labels.* ×2\n", compact.Output );
        Assert.Contains( "Unknown\tui.toolbar.future_one\n", compact.Output );
        Assert.Contains( "Unknown\tui.toolbar.future_two\n", compact.Output );
        Assert.Contains( "Invalid\tui.toolbar.scale\t", compact.Output );
        Assert.Contains( "Invalid\tdrawing.default_thickness\t", compact.Output );
        Assert.Contains( "Translated colour name: 红色", compact.Output );
        Assert.DoesNotContain( "Skipped\tui.toolbar.backend", compact.Output );

        var verbose = await Run( fixture.Root, "--import-wayscriber", "--dry-run", "--verbose" );

        Assert.Equal( 1, verbose.ExitCode );
        Assert.DoesNotContain( " ×", verbose.Output );
        Assert.Contains( "Skipped\tui.toolbar.backend\n", verbose.Output );
        Assert.Contains( "Skipped\tui.toolbar.top_offset\n", verbose.Output );
        Assert.Contains( "Skipped\tui.toolbar.items.hidden\n", verbose.Output );
        Assert.Contains( "Skipped\tui.toolbar.items.shown\n", verbose.Output );
        Assert.Contains( "Skipped\tpresets.slot_1.name\n", verbose.Output );
        Assert.Contains( "Skipped\tpresets.slot_1.tool\n", verbose.Output );
        Assert.Contains( "Skipped\texport.pdf.labels.font_family\n", verbose.Output );
        Assert.Contains( "Skipped\texport.pdf.labels.padding_x\n", verbose.Output );
    }

    [Fact]
    public async Task DefaultReportSummarizesAreasListsSessionsAndGroupsRepeatedSkipsPerSession( )
    {
        using var fixture = new ReportFixture( """
                                                [drawing]
                                                default_thickness=7.5
                                                default_color='red'
                                                [ui]
                                                xdg_fullscreen=true
                                                future_option=true
                                                [keybindings]
                                                undo=['Ctrl+Z']
                                                """ );
        const string page = """{"shapes":[],"undo_stack":[{}]}""";
        var pages = string.Join( ',', Enumerable.Repeat( page, 4 ) );
        foreach ( var name in new[] { "lesson", "other" } )
        {
            File.WriteAllText( Path.Combine( fixture.Data, name + ".wayscriber-session" ),
                "{\"version\":8,\"boards\":[{\"id\":\"whiteboard\",\"pages\":[" + pages + "]}]}" );
        }

        var compact = await Run( fixture.Root, "--import-wayscriber", "--dry-run" );

        Assert.Equal( 0, compact.ExitCode );
        Assert.Contains( "Settings: Mapped 2, Skipped 1, Unknown 1, Invalid 0", compact.Output );
        Assert.Contains( "Keybindings: Mapped 1", compact.Output );
        Assert.Contains( "Sessions: Mapped 2, Skipped 8", compact.Output );
        Assert.Contains( "Skipped\tui.xdg_fullscreen", compact.Output );
        Assert.Contains( "Unknown\tui.future_option", compact.Output );
        Assert.Contains( "lesson.wayscriber-session:history ×4", compact.Output );
        Assert.Contains( "other.wayscriber-session:history ×4", compact.Output );
        Assert.Contains( "lesson.wayscriber-session\t0 shapes", compact.Output );
        Assert.DoesNotContain( "drawing.default_thickness", compact.Output );
        Assert.DoesNotContain( "keybindings.undo\t", compact.Output );

        var verbose = await Run( fixture.Root, "--import-wayscriber", "--dry-run", "--verbose" );

        Assert.Equal( 0, verbose.ExitCode );
        Assert.Contains( "drawing.default_thickness\tdrawing.defaultThickness\t7.5", verbose.Output );
        Assert.Contains( "drawing.default_color\tdrawing.defaultColor\tred", verbose.Output );
        Assert.Contains( "keybindings.undo\tkeybindings.edit.undo\tCtrl+Z", verbose.Output );
        var historyLines = verbose.Output
            .Split( '\n' )
            .Count( line => line.EndsWith( ":history", StringComparison.Ordinal ) );

        Assert.Equal( 8, historyLines );
    }

    [Theory]
    [InlineData( "en", "Cannot access this file or directory. Check permissions and file type." )]
    [InlineData( "zh-CN", "无法读写此文件或目录。请检查权限和文件类型。" )]
    public async Task ExistingUnreadableSourcesRemainErrorsWithTranslatedReasons( string language, string reason )
    {
        using var fixture = new ReportFixture( );
        // A directory has attributes but cannot be opened as a regular session file, even when tests run as root.
        var unreadable = Path.Combine( fixture.Root.FullName, "unreadable.wayscriber-session" );
        Directory.CreateDirectory( unreadable );
        File.WriteAllText( Path.Combine( fixture.Data, "sessions.json" ),
            JsonSerializer.Serialize( new { sessions = new[] { new { path = unreadable } } } ) );

        var result = await Run( fixture.Root, "--import-wayscriber", "--dry-run", "--language=" + language );

        Assert.Equal( 1, result.ExitCode );
        Assert.Contains( reason, result.Output );
        Assert.DoesNotContain( "Exception", result.Output );
        Assert.DoesNotContain( "Missing:", result.Output );
    }

    [Fact]
    public async Task ADamagedConfigurationOfThisVersionIsNamedAndTheSourceIsNotBlamed( )
    {
        using var fixture = new ReportFixture( "[drawing]\ndefault_thickness=7.5" );
        var paths = new AppPaths( Profile( fixture.Root, "XDG_STATE_HOME" ), Profile( fixture.Root, "XDG_CONFIG_HOME" ), Profile( fixture.Root, "HOME" ),
            Profile( fixture.Root, "XDG_DATA_HOME" ) );
        File.WriteAllText( paths.Config, "{ damaged" );

        var result = await Run( fixture.Root, "--import-wayscriber" );

        Assert.Equal( 1, result.ExitCode );
        Assert.Contains( paths.Config, result.Output );
        Assert.Contains( "Cannot read or write the second path, this version's own file.", result.Output );
        Assert.DoesNotContain( "out-of-range source data", result.Output );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task ARefusedDestinationNamesTheLinkAndWhereItLeads( bool verbose )
    {
        using var fixture = new ReportFixture( );
        var target = Path.Combine( Profile( fixture.Root, "HOME" ), "elsewhere" );
        Directory.CreateDirectory( target );
        var paths = new AppPaths( Profile( fixture.Root, "XDG_STATE_HOME" ), Profile( fixture.Root, "XDG_CONFIG_HOME" ), Profile( fixture.Root, "HOME" ),
            Profile( fixture.Root, "XDG_DATA_HOME" ) );
        Directory.CreateSymbolicLink( paths.SessionsDirectory, target );
        string[] arguments = verbose ? ["--import-wayscriber", "--verbose"] : ["--import-wayscriber"];

        var result = await Run( fixture.Root, arguments );

        Assert.Equal( 1, result.ExitCode );
        var shown = verbose ? target : "~/elsewhere";
        Assert.Contains( $"Nothing was imported. {paths.SessionsDirectory} is reached through a symbolic link and leads to {shown}.", result.Output );
        Assert.DoesNotContain( "Review the invalid entries", result.Output );
    }

    private sealed class ReportFixture : IDisposable
    {
        internal DirectoryInfo Root { get; } = Directory.CreateTempSubdirectory( "sm-import-report-" );

        internal string Data { get; }

        internal ReportFixture( string config = "" )
        {
            var source = Path.Combine( Profile( Root, "XDG_CONFIG_HOME" ), "wayscriber" );
            Directory.CreateDirectory( source );
            File.WriteAllText( Path.Combine( source, "config.toml" ), config );
            Data = Path.Combine( Profile( Root, "XDG_DATA_HOME" ), "wayscriber" );
            Directory.CreateDirectory( Data );
        }

        public void Dispose( ) => Root.Delete( recursive: true );
    }
}
