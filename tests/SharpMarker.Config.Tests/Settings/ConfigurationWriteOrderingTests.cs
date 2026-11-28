#pragma warning disable CA1416
using System.Diagnostics;
using System.Text.Json;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.TestSupport;

namespace SharpMarker.Config.Tests;

public sealed class ConfigurationWriteOrderingTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sm-review-" ).FullName;

    private readonly ITestOutputHelper _out;

    public ConfigurationWriteOrderingTests( ITestOutputHelper output ) => _out = output;

    private AppPaths Paths => new( Path.Combine( _root, "state" ), Path.Combine( _root, "config" ), _root, Path.Combine( _root, "data" ) );

    [Fact]
    public void ConcurrentSaveWaitsForBriefExternalLock( )
    {
        var path = new ConfigurationStore( Paths ).WritePath;
        Directory.CreateDirectory( Path.GetDirectoryName( path )! );
        using var held = NativeFiles.TryLock( path + ".lock" );
        Assert.NotNull( held );

        var contended = false;
        var files = FileOperations.Durable with
        {
            LockRetryBudget = TimeSpan.FromSeconds( TestTimeouts.HandshakeGuardSeconds ),
            LockContended = ( ) =>
            {
                // Release only after Save has tried the held lock; no queued pool worker decides whether its budget expires.
                contended = true;
                held.Dispose( );
            }
        };

        var store = new ConfigurationStore( Paths, files: files );

        var clock = Stopwatch.StartNew( );
        var result = store.Save( new( ) { Drawing = new( ) { FontSize = 30 } } );
        _out.WriteLine( result.Error + " after " + clock.ElapsedMilliseconds + " ms" );
        Assert.True( result.Success );
        Assert.True( contended );
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );

    [Fact]
    public void AuthoredKeybindingOrderSurvivesRepeatedLoadSave( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-order-" ).FullName;

        try
        {
            var paths = new AppPaths( root + "/s", root + "/c", root, root + "/d" );
            Directory.CreateDirectory( Path.GetDirectoryName( paths.Config )! );
            File.WriteAllText( paths.Config, "{\"keybindings\":{\"tool.pen\":[\"P\"],\"history.undo\":[\"U\"],\"tool.line\":[\"L\"]}}" );
            for ( var i = 0; i < 3; i++ )
            {
                var store = new ConfigurationStore( paths );
                Assert.True( store.SaveSnapshot( store.Load( ) )
                    .Success );

                using var doc = JsonDocument.Parse( File.ReadAllBytes( paths.Config ) );
                Assert.Equal( new[] { "tool.pen", "history.undo", "tool.line" }, doc
                    .RootElement.GetProperty( "keybindings" )
                    .EnumerateObject( )
                    .Select( p => p.Name ) );
            }
        }
        finally
        {
            Directory.Delete( root, true );
        }
    }
}
