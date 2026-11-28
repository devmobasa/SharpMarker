using SharpMarker.App;
using SharpMarker.Config;

namespace SharpMarker.App.Tests;

public sealed class WayscriberCompatibilityTests
{
    [Theory]
    [InlineData( "--import-wayscriber" )]
    [InlineData( "--import-wayscriber --dry-run" )]
    [InlineData( "--active --language zh-CN" )]
    [InlineData( "--daemon --language=en" )]
    public void NewCompatibilityArgumentsAreAccepted( string command ) => LaunchOptions.Parse( command.Split( ' ' ) );

    [Fact]
    public void RuntimeCapabilitiesNamesTheSupportedDiagnosticEquivalent( )
    {
        var error = Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( ["--runtime-capabilities"] ) );

        Assert.Equal( "--runtime-capabilities: use --doctor --json.", error.Message );
    }

    [Fact]
    public void CapabilityRefusalUsesTheRequestedChineseCatalogue( )
    {
        var error = Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( ["--runtime-capabilities", "--language=zh-CN"] ) );

        Assert.Equal( "--runtime-capabilities：请使用 --doctor --json。", error.Message );
    }

    [Theory]
    [InlineData( "--dry-run" )]
    [InlineData( "--import-wayscriber --active" )]
    [InlineData( "--import-wayscriber --clear-session" )]
    [InlineData( "--import-wayscriber --config /tmp/other" )]
    [InlineData( "--import-wayscriber --help" )]
    public void ImportCannotAccidentallyLaunchOrChangeOtherFiles( string command )
    {
        var error = Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( command.Split( ' ' ) ) );
        var expected = command == "--dry-run" ? WayscriberCaption.DryRunOnly : WayscriberCaption.ImportOptions;

        Assert.Equal( new EnglishWayscriberText( ).Caption( expected ), error.Message );
    }

    [Fact]
    public void LanguageOverrideWinsForThisRunAndCannotLeakIntoSavedSettings( )
    {
        var options = LaunchOptions.Parse( ["--active", "--language", "zh-CN"] );
        var authored = new AppConfig { Ui = new( ) { Language = "en" } };
        var runtime = options.ForRuntime( authored );

        Assert.Equal( "zh-CN", runtime.Ui.Language );
        Assert.Equal( "en", options.ForPersistence( runtime, authored ).Ui.Language );
        Assert.Equal( "zh-CN", ApplicationLanguages.Shipped.ForLaunch( "zh-CN" ).Resolve( "en" ).Resolution.Language );
    }

    [Theory]
    [InlineData( "--daemon-toggle", "--mode", "whiteboard" )]
    [InlineData( "--session-file", "lesson.wayscriber-session" )]
    public void UnsupportedLegacyCombinationsNameTheEquivalent( params string[] arguments )
    {
        var error = Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( arguments ) );

        var equivalent = arguments[0] == "--daemon-toggle" ? "--active" : "--import-wayscriber";
        Assert.Contains( equivalent, error.Message, StringComparison.Ordinal );
        Assert.DoesNotContain( '\n', error.Message );
    }
}
