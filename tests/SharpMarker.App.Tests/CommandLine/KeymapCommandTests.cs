using System.Runtime.Versioning;
using System.Text.Json;
using SharpMarker.Config;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Localization;

namespace SharpMarker.App.Tests;

[SupportedOSPlatform( "linux" )]
public sealed class KeymapCommandTests : IDisposable
{
    private readonly CommandLineTests _cli = new( );

    public void Dispose( ) => _cli.Dispose( );

    [Fact]
    public async Task DefaultKeymapUsesHelpOrderAndCatalogueLabelsWithoutCreatingAProfile( )
    {
        var result = await _cli.Run( "--print-keymap" );

        Assert.Equal( 0, result.ExitCode );
        Assert.Empty( result.Error );
        Assert.Contains( "Configuration used: built-in defaults", result.Output );
        Assert.Matches( @"(?s)\nTools\n.+\nStyle\n.+\nEdit\n", result.Output );
        Assert.Contains( "F1", result.Output );
        Assert.Contains( "Help (built-in default)", result.Output );
        Assert.False( Directory.Exists( _cli.Profile( "XDG_CONFIG_HOME" ) ) );
        Assert.False( Directory.Exists( _cli.Paths.StateDirectory ) );
    }

    [Fact]
    public async Task JsonUsesTheSelectedConfigurationAndReportsTheSameShortcutProblemsAsCheckConfig( )
    {
        CommandLineTests.WriteConfig( _cli.Paths.Config, """{"keybindings":{"toggle_help":["F12"]}}""" );
        var path = Path.Combine( _cli.Profile( "HOME" ), "custom.json" );
        CommandLineTests.WriteConfig( path, """
            {"drawing":{"fontSize":-1,"shapeDragModifierKeys":0},
             "keybindings":{"toggle_help":["Ctrl+F8"],"toggle_freeze":["Ctrl+F8","Ctrl+banana"],"test.unknown":["F7"],"toggle_toolbar":false}}
            """ );

        var check = await _cli.Run( "--check-config", "--config", "~/custom.json" );
        var plain = await _cli.Run( "--print-keymap", "--config", "~/custom.json" );
        var result = await _cli.Run( "--print-keymap", "--config", "~/custom.json", "--json" );

        Assert.Equal( 1, check.ExitCode );
        Assert.Equal( 0, plain.ExitCode );
        Assert.Equal( 0, result.ExitCode );
        Assert.Empty( result.Error );
        Assert.Single( result.Output.TrimEnd( ).Split( '\n' ) );

        using var parsed = JsonDocument.Parse( result.Output );
        var report = parsed.RootElement;
        Assert.Equal( 1, report.GetProperty( "version" ).GetInt32( ) );
        Assert.Equal( path, report.GetProperty( "configPath" ).GetString( ) );
        Assert.Equal( path, report.GetProperty( "readPath" ).GetString( ) );
        var help = BindingsFor( report, "present.toggle-help" );
        var binding = Assert.Single( help );
        Assert.Equal( "Ctrl+F8", binding.GetProperty( "key" ).GetString( ) );
        Assert.Equal( "configuration", binding.GetProperty( "source" ).GetString( ) );
        var conflict = Assert.Single( binding.GetProperty( "conflicts" ).EnumerateArray( ) );
        Assert.Equal( "zoom.toggle-freeze", conflict.GetProperty( "id" ).GetString( ) );
        Assert.Contains( "Ctrl+F8", plain.Output );
        Assert.Contains( "Help (from configuration)", plain.Output );
        Assert.Contains( "Conflicts with Freeze screen", plain.Output );

        var problems = report.GetProperty( "problems" ).EnumerateArray( ).ToArray( );
        Assert.Equal( 5, problems.Length );
        Assert.Contains( problems, problem => problem.GetProperty( "kind" ).GetString( ) == "invalid-value" );
        Assert.Contains( problems, problem => problem.GetProperty( "key" ).GetString( ) == "drawing.shapeDragModifierKeys" );
        Assert.DoesNotContain( problems, problem => problem.GetProperty( "key" ).GetString( ) == "drawing.fontSize" );
        Assert.Contains( problems, problem => problem.GetProperty( "kind" ).GetString( ) == "unknown-command" );
        Assert.Contains( problems, problem => problem.GetProperty( "key" ).GetString( ) == "Ctrl+banana" );
        Assert.Contains( problems, problem => problem.GetProperty( "winnerId" ).GetString( ) == "present.toggle-help" );
        foreach ( var problem in problems )
        {
            var message = problem.GetProperty( "message" ).GetString( )!;
            Assert.Contains( message, check.Output );
            Assert.Contains( message, plain.Output );
        }
    }

    [Fact]
    public void FormattingNoIssuesDoesNotSerializeTheConfiguration( )
    {
        var language = ApplicationLanguages.Shipped.Resolve( UiLanguageNames.English ).Text;
        var config = new AppConfig( ) { Drawing = new DrawingConfig( ) { FontSize = float.NaN } };
        var catalog = new CommandCatalog( config, language.Runtime.Commands, language.Runtime.Drag );

        var issues = ConfigCheck.DescribeIssues( language.Cli, language.Runtime.Configuration, config, [], catalog );

        Assert.Empty( issues );
    }

    [Theory]
    [InlineData( """{"keybindings":{"toggle_help":["Escape"]}}""" )]
    [InlineData( """{"keybindings":{"toggle_help":["Escape"],"exit":["Ctrl+Q"]}}""" )]
    public async Task EscapeStillBelongsToTheCanvasWhenConfiguredForHelp( string config )
    {
        CommandLineTests.WriteConfig( _cli.Paths.Config, config );

        var result = await _cli.Run( "--print-keymap", "--json" );

        Assert.Equal( 0, result.ExitCode );
        using var parsed = JsonDocument.Parse( result.Output );
        var report = parsed.RootElement;
        var escape = Assert.Single( AllBindings( report ), binding => binding.GetProperty( "key" ).GetString( ) == "Escape" );
        Assert.Equal( ["app.exit"], CommandIds( escape ) );
        Assert.Equal( "canvas", ScopeOf( escape, "app.exit" ) );
        Assert.Equal( "default", escape.GetProperty( "source" ).GetString( ) );
        var conflict = Assert.Single( escape.GetProperty( "conflicts" ).EnumerateArray( ) );
        Assert.Equal( "present.toggle-help", conflict.GetProperty( "id" ).GetString( ) );
        var problem = Assert.Single( report.GetProperty( "problems" ).EnumerateArray( ) );
        Assert.Equal( "app.exit", problem.GetProperty( "winnerId" ).GetString( ) );
    }

    [Fact]
    public async Task EscapeCanStillReachAForwardedShortcutBeforeTheCanvas( )
    {
        CommandLineTests.WriteConfig( _cli.Paths.Config, """{"keybindings":{"toggle_quick_help":["Escape"]}}""" );

        var result = await _cli.Run( "--print-keymap", "--json" );

        Assert.Equal( 0, result.ExitCode );
        using var parsed = JsonDocument.Parse( result.Output );
        var escape = Assert.Single( AllBindings( parsed.RootElement ), binding => binding.GetProperty( "key" ).GetString( ) == "Escape" );
        Assert.Equal( ["present.toggle-quick-help"], CommandIds( escape ) );
        Assert.Equal( "overlay", ScopeOf( escape, "present.toggle-quick-help" ) );
    }

    [Theory]
    [InlineData( "Ctrl+R", "edit.repeat-last-object-action", "style.set-color-red" )]
    [InlineData( "Ctrl+Shift++", "style.increase-font-size", "style.increase-thickness" )]
    public async Task ShapeDragUsesTheSameKeyLabelAndQualifiesTheOrdinaryCommand( string key, string ordinary, string duringDrag )
    {
        var result = await _cli.Run( "--print-keymap", "--json" );

        Assert.Equal( 0, result.ExitCode );
        using var parsed = JsonDocument.Parse( result.Output );
        var rows = AllBindings( parsed.RootElement ).Where( row => row.GetProperty( "key" ).GetString( ) == key ).ToArray( );
        Assert.Equal( 2, rows.Length );
        Assert.Contains( rows, row => CommandIds( row ).Contains( ordinary ) && ScopeOf( row, ordinary ) == "outside-shape-drag" );
        Assert.Contains( rows, row => CommandIds( row ).Contains( duringDrag ) && ScopeOf( row, duringDrag ) == "shape-drag" );
    }

    [Fact]
    public async Task NudgingRequiresSelectedObjects( )
    {
        var result = await _cli.Run( "--print-keymap", "--json" );

        Assert.Equal( 0, result.ExitCode );
        using var parsed = JsonDocument.Parse( result.Output );
        var nudge = Assert.Single( BindingsFor( parsed.RootElement, "input.nudge-selection-up-large" ) );
        Assert.Equal( "PageUp", nudge.GetProperty( "key" ).GetString( ) );
        Assert.Equal( "selection", ScopeOf( nudge, "input.nudge-selection-up-large" ) );
    }

    [Fact]
    public async Task ContextualBindingsIncludeTextAndDragWithoutTurningSharedDefaultsIntoConflicts( )
    {
        var result = await _cli.Run( "--print-keymap", "--json" );

        Assert.Equal( 0, result.ExitCode );
        using var parsed = JsonDocument.Parse( result.Output );
        var report = parsed.RootElement;
        var bold = Assert.Single( BindingsFor( report, "style.text-bold" ) );
        Assert.Equal( "Ctrl+B", bold.GetProperty( "key" ).GetString( ) );
        Assert.Equal( "text-editing", ScopeOf( bold, "style.text-bold" ) );
        Assert.Equal( "outside-shape-drag", ScopeOf( bold, "background.toggle-blackboard" ) );
        Assert.Equal( ["style.text-bold", "background.toggle-blackboard"], CommandIds( bold ) );
        Assert.Empty( bold.GetProperty( "conflicts" ).EnumerateArray( ) );
        Assert.Contains( BindingsFor( report, "style.set-color-blue" ), binding =>
            binding.GetProperty( "key" ).GetString( ) == "Ctrl+B" && ScopeOf( binding, "style.set-color-blue" ) == "shape-drag" );
        Assert.Contains( BindingsFor( report, "edit.select-all-objects" ), binding => ScopeOf( binding, "edit.select-all-objects" ) == "select-tool" );
        Assert.Empty( report.GetProperty( "problems" ).EnumerateArray( ) );
    }

    [Theory]
    [InlineData( """{"drawing":{"shapeDragModifierKeys":false}}""", false )]
    [InlineData( """{"keybindings":{"toggle_help":["Ctrl+B"],"toggle_text_bold":["F8"]}}""", true )]
    public async Task ShapeDragRowsFollowTheSettingAndExplicitChordsKeepTheirOrdinaryScope( string config, bool custom )
    {
        CommandLineTests.WriteConfig( _cli.Paths.Config, config );

        var result = await _cli.Run( "--print-keymap", "--json" );

        Assert.Equal( 0, result.ExitCode );
        using var parsed = JsonDocument.Parse( result.Output );
        var report = parsed.RootElement;
        var rows = AllBindings( report );
        Assert.DoesNotContain( rows, row => row.GetProperty( "key" ).GetString( ) == "Ctrl+B" && HasScope( row, "shape-drag" ) );
        Assert.Equal( custom, rows.Any( row => HasScope( row, "shape-drag" ) ) );
        Assert.DoesNotContain( rows, row => row.GetProperty( "key" ).GetString( ) == "Ctrl+B" && HasScope( row, "outside-shape-drag" ) );
        if ( custom )
        {
            var bold = Assert.Single( BindingsFor( report, "style.text-bold" ) );
            Assert.Equal( "F8", bold.GetProperty( "key" ).GetString( ) );
            Assert.Equal( "overlay", ScopeOf( bold, "style.text-bold" ) );
        }
    }

    [Fact]
    public async Task MissingSelectedConfigurationUsesThePrimaryFile( )
    {
        CommandLineTests.WriteConfig( _cli.Paths.Config, """{"keybindings":{"toggle_help":["Ctrl+F8"]}}""" );

        var result = await _cli.Run( "--print-keymap", "--config", "~/missing.json", "--json" );

        Assert.Equal( 0, result.ExitCode );
        using var parsed = JsonDocument.Parse( result.Output );
        var report = parsed.RootElement;
        Assert.Equal( Path.Combine( _cli.Profile( "HOME" ), "missing.json" ), report.GetProperty( "configPath" ).GetString( ) );
        Assert.Equal( _cli.Paths.Config, report.GetProperty( "readPath" ).GetString( ) );
        Assert.Equal( "Ctrl+F8", Assert.Single( BindingsFor( report, "present.toggle-help" ) ).GetProperty( "key" ).GetString( ) );
    }

    [Fact]
    public async Task FileFailureUsesTheVersionedErrorEvenWithAReadableFallback( )
    {
        CommandLineTests.WriteConfig( _cli.Paths.Config, "{}" );
        var path = Path.Combine( _cli.Profile( "HOME" ), "bad.json" );
        CommandLineTests.WriteConfig( path, "{ broken" );

        var plain = await _cli.Run( "--print-keymap", "--config", "~/bad.json" );
        var result = await _cli.Run( "--print-keymap", "--config", "~/bad.json", "--json" );

        Assert.Equal( 1, plain.ExitCode );
        Assert.Empty( plain.Output );
        Assert.Contains( path, plain.Error );
        Assert.Contains( "wayscriber --check-config", plain.Error );
        Assert.Contains( "with the same --config argument", plain.Error );
        Assert.Equal( 1, result.ExitCode );
        Assert.Empty( result.Error );
        using var parsed = JsonDocument.Parse( result.Output );
        var error = parsed.RootElement;
        Assert.Equal( 1, error.GetProperty( "version" ).GetInt32( ) );
        Assert.Equal( "refused", error.GetProperty( "code" ).GetString( ) );
        Assert.Equal( plain.Error.TrimEnd( ), error.GetProperty( "message" ).GetString( ) );
    }

    [Theory]
    [InlineData( "en", true )]
    [InlineData( "zh-CN", false )]
    public async Task KeymapUsesTheRequestedLanguageForHeadingsAndCatalogueLabels( string environment, bool explicitLanguage )
    {
        _cli.InterfaceLanguage = environment;
        var arguments = explicitLanguage ? new[] { "--print-keymap", "--language=zh-CN" } : ["--print-keymap"];
        var language = UiText.SimplifiedChinese;
        var help = new CommandCatalog( new AppConfig( ), language.Commands, language.Drag ).Get( CommandNames.ToggleHelp );

        var result = await _cli.Run( arguments );

        Assert.Equal( 0, result.ExitCode );
        Assert.Contains( "使用的配置：", result.Output );
        Assert.Contains( help.Label + "（内置默认）", result.Output );
        Assert.Contains( help.Category, result.Output );
        Assert.Contains( "编辑画布文字时", result.Output );
        Assert.Contains( "未拖动形状时", result.Output );
        Assert.Contains( "需要先选中对象", result.Output );
        Assert.Contains( "由画布处理", result.Output );
    }

    [Fact]
    public async Task KeymapRejectsOtherActionsBeforeDispatch( )
    {
        var result = await _cli.Run( "--print-keymap", "--active", "--json" );

        Assert.Equal( 2, result.ExitCode );
        Assert.Empty( result.Error );
        using var parsed = JsonDocument.Parse( result.Output );
        Assert.Equal( "usage", parsed.RootElement.GetProperty( "code" ).GetString( ) );
        Assert.Contains( "--print-keymap", parsed.RootElement.GetProperty( "message" ).GetString( ) );
        Assert.False( Directory.Exists( _cli.Paths.StateDirectory ) );
    }

    private static IEnumerable<JsonElement> AllBindings( JsonElement report ) => report
        .GetProperty( "groups" )
        .EnumerateArray( )
        .SelectMany( group => group.GetProperty( "bindings" ).EnumerateArray( ) );

    private static IEnumerable<JsonElement> BindingsFor( JsonElement report, string id ) => AllBindings( report )
        .Where( binding => CommandIds( binding ).Contains( id ) );

    private static IEnumerable<string?> CommandIds( JsonElement binding ) => binding
        .GetProperty( "commands" )
        .EnumerateArray( )
        .Select( command => command.GetProperty( "id" ).GetString( ) );

    private static string? ScopeOf( JsonElement binding, string id ) => binding
        .GetProperty( "commands" )
        .EnumerateArray( )
        .Single( command => command.GetProperty( "id" ).GetString( ) == id )
        .GetProperty( "scope" )
        .GetString( );

    private static bool HasScope( JsonElement binding, string scope ) => binding
        .GetProperty( "commands" )
        .EnumerateArray( )
        .Any( command => command.GetProperty( "scope" ).GetString( ) == scope );
}
