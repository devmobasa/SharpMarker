using System.Runtime.CompilerServices;
using System.Text;
using SharpMarker.Services.Integration;

namespace SharpMarker.Services.Tests;

public sealed partial class IntegrationSetupTests
{
    /// <summary>CLI setup results captured from unmodified main in a disposable integration prefix.</summary>
    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task SetupEnglishRemainsUnchanged( )
    {
        using var work = new SetupWorkspace( );
        var rows = new StringBuilder( );
        foreach ( var action in new[]
                 {
                     SetupAction.Status, SetupAction.InstallService, SetupAction.Status, SetupAction.RemoveService,
                     SetupAction.RemoveService, SetupAction.InstallDesktopEntry, SetupAction.Status, SetupAction.RemoveDesktopEntry
                 } )
        {
            var result = await work.Run( action );
            rows.AppendLine( action + " | " + result.Replace( work.Root, "<root>", StringComparison.Ordinal ) );
        }

        File.WriteAllText( work.Tool.Path + ".fail", "daemon-reload" );
        var failure = await Assert.ThrowsAsync<IOException>( ( ) => work.Run( SetupAction.InstallService ) );
        rows.AppendLine( "Failure | " + failure.Message.Replace( work.Root, "<root>", StringComparison.Ordinal ) );
        VerifySetup( rows.ToString( ) );
    }

    private static void VerifySetup( string actual, [CallerFilePath] string source = "" )
    {
        var path = Path.ChangeExtension( source, ".verified.txt" );
        var expected = File.Exists( path ) ? File.ReadAllText( path ) : "";
        if ( expected != actual )
        {
            File.WriteAllText( Path.ChangeExtension( source, ".received.txt" ), actual );
        }

        Assert.Equal( expected, actual );
    }
}
