using SharpMarker.App;
using SharpMarker.Services;

namespace SharpMarker.App.Tests;

/// <summary>Wayscriber 0.9's spellings that this version also accepts: <c>--daemon-toggle</c>, <c>-V</c> and <c>--list-languages</c>.</summary>
public sealed class WayscriberCliNamesTests
{
    [Theory]
    [InlineData( "--daemon-toggle" )]
    [InlineData( "--daemon-toggle", "--frozen" )]
    public void DaemonToggleIsTheToggleControlRequest( params string[] arguments )
    {
        var options = LaunchOptions.Parse( arguments );

        Assert.Equal( LaunchOptions.Parse( ["--toggle", .. arguments.Skip( 1 )] ), options );
        Assert.Equal( arguments.Length == 1 ? DaemonControl.Toggle : DaemonControl.ToggleFrozen, options.Control );
    }

    [Theory]
    [InlineData( "--daemon-toggle", "--toggle" )]
    [InlineData( "--daemon-toggle", "--stop" )]
    [InlineData( "--daemon-toggle", "--active" )]
    [InlineData( "--daemon-toggle=yes" )]
    public void DaemonToggleIsRefusedWhereToggleIs( params string[] arguments ) =>
        Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( arguments ) );

    [Fact]
    public void UppercaseVIsTheVersionAndLowercaseVStaysVerbose( )
    {
        Assert.True( LaunchOptions.Parse( ["-V"] )
            .Version );

        var verbose = LaunchOptions.Parse( ["--daemon", "-v"] );
        Assert.True( verbose.Verbose );
        Assert.False( verbose.Version );
        Assert.StartsWith( "Duplicate argument '--version'", Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( ["-V", "--version"] ) ).Message );
        Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( ["-V=1"] ) );
    }

    [Fact]
    public void LanguageListingStandsAlone( )
    {
        Assert.True( LaunchOptions.Parse( ["--list-languages"] )
            .ListLanguages );

        foreach ( var extra in new[] { "--toggle", "--active", "--list-commands", "--check-update", "--about", "--print-config", "-v" } )
        {
            var error = Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( ["--list-languages", extra] ) );

            Assert.Contains( "cannot be combined with other actions or options", error.Message, StringComparison.Ordinal );
        }
    }

    [Fact]
    public void TheListingShowsEachInterfaceLanguageWithItsEndonymInSettingsOrder( )
    {
        using var output = new StringWriter( );

        Assert.Equal( 0, LanguageListing.Print( output ) );
        Assert.Equal( "en\tEnglish\nzh-CN\t简体中文\n", output.ToString( ).ReplaceLineEndings( "\n" ) );
    }
}
