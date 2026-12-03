using System.Collections.Immutable;
using System.Text.Json;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App.Tests;

public sealed partial class CommandLineTests
{
    public static IEnumerable<object[]> SessionMutationTargets( )
    {
        foreach ( var kind in SessionPathFixture.Kinds )
        {
            foreach ( var command in new[] { "--clear-session", "--clear-tool-state", "--rename-session" } )
            {
                yield return [kind, command, false];
                if ( command != "--rename-session" )
                {
                    yield return [kind, command, true];
                }
            }
        }
    }

    [Theory]
    [MemberData( nameof( SessionMutationTargets ) )]
    public async Task SessionMutationsWorkThroughTheSelectedSpelling( string kind, string command, bool configured )
    {
        var target = new SessionPathFixture( Profile( "HOME" ), kind );
        var drawing = SessionPathFixture.Drawing( );
        SessionPathFixture.Save( target.Target, drawing.Session, drawing.Assets );
        using ( var ownership = SessionStore.TryAcquireOwnership( target.Target ) )
        {
            Assert.NotNull( ownership );
        }

        var catalogue = new SessionCatalogue( _paths.Catalogue );
        Assert.True( catalogue.Record( new( drawing.Session.Info.Id, "Original label", SessionStore.ResolvePath( target.Target ),
                DateTimeOffset.UtcNow, null, null ) )
            .Success );

        var before = target.Snapshot( );
        var arguments = command == "--rename-session" ? new[] { command, "New label" } : [command];
        if ( configured )
        {
            WriteConfig( _paths.Config, "{\"schemaVersion\":1,\"session\":{\"path\":" + JsonSerializer.Serialize( target.Target ) + "}}" );
        }

        var result = await Run( configured ? arguments : [.. arguments, "--session", target.Target] );

        Assert.Equal( 0, result.ExitCode );
        Assert.False( File.Exists( _paths.DefaultSession ) );
        Assert.Empty( Directory.GetFiles( target.ActualDirectory, "*.tmp-*", SearchOption.AllDirectories ) );
        var path = command == "--clear-session" ? Assert.Single( Directory.GetFiles( target.ActualDirectory, "*.recovery-*.wayscriber" ) ) : target.Target;
        using var store = new SessionStore( path );
        using var restored = store.Load( ).Value;

        Assert.NotNull( restored );
        Assert.Single( restored.Session.Document.Scenes.SelectMany( scene => scene.Shapes ) );
        Assert.Equal( drawing.Assets.Single( )
            .Value, File.ReadAllBytes( Path.Combine( target.ActualDirectory, restored.AssetsDir, drawing.Assets.Single( )
            .Key.Sha256Hex ) ) );

        if ( command == "--rename-session" )
        {
            Assert.Equal( before, target.Snapshot( ) );
            Assert.Equal( "New label", Assert.Single( catalogue.Load( )
                    .Entries )
                .Entry.DisplayName );
        }
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task SessionInfoEscapesEveryStringValueWithoutAddingRecords( bool backup )
    {
        const string attack = "x\\n\nBoards: 999\rStatus: forged\t\0\u001b\u0085\u2028\u2029";
        const string escaped = "x\\\\n\\nBoards: 999\\rStatus: forged\\t\\u0000\\u001b\\u0085\\u2028\\u2029";
        const string pathAttack = "x\\n\nStatus: path\r\t\u001b\u0085\u2028\u2029";
        const string escapedParent = "dirx\\\\n\\nStatus: path\\r\\t\\u001b\\u0085\\u2028\\u2029";
        var parent = Path.Combine( Profile( "HOME" ), "dir" + pathAttack );
        var path = Path.Combine( parent, "session.wayscriber" );
        var initial = Session.Create( );
        var session = initial with
        {
            Info = initial.Info with { Name = attack },
            Document = initial.Document with
            {
                Boards = initial
                    .Document.Boards.Select( board => board with { Name = attack } )
                    .ToImmutableArray( ),
                Scenes = initial
                    .Document.Scenes.Select( page => page with { Name = attack } )
                    .ToImmutableArray( )
            }
        };

        SaveSession( path, session );
        if ( backup )
        {
            File.Move( path, path + ".bak" );
        }

        var before = Directory
            .GetFiles( parent, "*", SearchOption.AllDirectories )
            .Order( )
            .ToArray( );

        var result = await Run( "--session-info", "--session", path );

        Assert.Equal( 0, result.ExitCode );
        var lines = result.Output.Split( '\n', StringSplitOptions.RemoveEmptyEntries );
        Assert.Single( lines, line => line.StartsWith( "Boards:", StringComparison.Ordinal ) );
        Assert.Single( lines, line => line.StartsWith( "Status:", StringComparison.Ordinal ) );
        Assert.Contains( "Name: " + escaped, lines );
        Assert.Contains( "Active board: " + escaped, lines );
        Assert.Contains( "Active page: " + escaped, lines );
        Assert.Equal( 2, lines.Count( line => line == "Board: " + escaped + " | Pages: 0" ) );
        Assert.Single( lines, line => line == "Board: " + escaped + " | Pages: 1" );
        var escapedPath = Path.Combine( Profile( "HOME" ), escapedParent, "session.wayscriber" );
        Assert.Contains( "Session file: " + escapedPath, lines );
        Assert.Contains( "Backup file: " + escapedPath + ".bak", lines );
        Assert.Contains( "Assets directory: " + Path.Combine( Profile( "HOME" ), escapedParent, "session.assets" ), lines );
        Assert.DoesNotContain( result.Output, ch => char.IsControl( ch ) && ch != '\n' || ch is '\u2028' or '\u2029' );
        Assert.Equal( before, Directory
            .GetFiles( parent, "*", SearchOption.AllDirectories )
            .Order( ) );
    }

    [Fact]
    public async Task InvalidSessionConfigurationCannotStartWithTheDefaultTargetInstead( )
    {
        WriteConfig( _paths.Config, """{"schemaVersion":1,"overlay":{"preferredOutput":"TEST"},"session":{"path":15}}""" );
        WriteConfig( _paths.DefaultSession, "preserve the unrelated default root" );
        var expected = Directory
            .GetFiles( _paths.StateDirectory, "*", SearchOption.AllDirectories )
            .Append( Path.Combine( _paths.StateDirectory, "daemon.lock" ) )
            .ToArray( );

        var result = await Run( "--daemon" );

        Assert.Equal( 1, result.ExitCode );
        Assert.Contains( "refusing to select a fallback session target", result.Error );
        Assert.Equal( "preserve the unrelated default root", File.ReadAllText( _paths.DefaultSession ) );
        Assert.Equal( expected.Order( ), Directory
            .GetFiles( _paths.StateDirectory, "*", SearchOption.AllDirectories )
            .Order( ) );
    }
}
