using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class CliCommandTests
{
    [Theory]
    [InlineData( "demo", "owned-input", ToolCommand.Demo, ToolOperation.OwnedInput )]
    [InlineData( "mac-preview", "build", ToolCommand.MacPreview, ToolOperation.Build )]
    [InlineData( "mac-preview", "startup", ToolCommand.MacPreview, ToolOperation.Startup )]
    [InlineData( "daemon", "in-use", ToolCommand.Daemon, ToolOperation.InUse )]
    [InlineData( "validate", "native-cli", ToolCommand.Validate, ToolOperation.NativeCli )]
    [InlineData( "validate", "phase5", ToolCommand.Validate, ToolOperation.Phase5 )]
    [InlineData( "docs", "index", ToolCommand.Docs, ToolOperation.Index )]
    [InlineData( "package", "identity", ToolCommand.Package, ToolOperation.Identity )]
    [InlineData( "package", "aur", ToolCommand.Package, ToolOperation.Aur )]
    [InlineData( "package", "aur-check", ToolCommand.Package, ToolOperation.AurCheck )]
    [InlineData( "package", "nix", ToolCommand.Package, ToolOperation.Nix )]
    [InlineData( "package", "archive", ToolCommand.Package, ToolOperation.Archive )]
    [InlineData( "package", "deb", ToolCommand.Package, ToolOperation.Deb )]
    [InlineData( "package", "rpm", ToolCommand.Package, ToolOperation.Rpm )]
    [InlineData( "package", "install-test", ToolCommand.Package, ToolOperation.InstallTest )]
    public void ExternalNamesBecomeTypedCommandsOnceAtTheBoundary( string name, string mode, ToolCommand command, ToolOperation operation )
    {
        Assert.Equal( new ToolInvocation( command, operation ), CliCommands.Parse( name, mode ) );
        Assert.Equal( name, CliCommands.Name( command ) );
        Assert.Equal( mode, CliCommands.Name( operation ) );
    }

    [Theory]
    [InlineData( "0", "owned-input" )]
    [InlineData( "demo", "0" )]
    [InlineData( "demo", "OwnedInput" )]
    [InlineData( "release", "owned-input" )]
    [InlineData( "demo", "build" )]
    public void NumericEnumValuesAndOperationsFromAnotherCommandAreRefused( string name, string mode )
    {
        Assert.Throws<ArgumentException>( ( ) => CliCommands.Parse( name, mode ) );
    }

    [Fact]
    public void HelpAndDispatchUseTheSameCommandCatalog( )
    {
        foreach ( var invocation in CliCommands.All )
        {
            Assert.Contains( CliCommands.Name( invocation.Command ), CliCommands.Help );
            Assert.Contains( CliCommands.Name( invocation.Operation ), CliCommands.Help );
            Assert.Equal( invocation, CliCommands.Parse( CliCommands.Name( invocation.Command ), CliCommands.Name( invocation.Operation ) ) );
        }
    }
}
