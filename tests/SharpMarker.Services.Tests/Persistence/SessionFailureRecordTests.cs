using System.Runtime.Versioning;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Services.Tests;

/// <summary>Every session operation hands on the storage failure that its store met: the same exception, the path and the cause.</summary>
public sealed class SessionFailureRecordTests : IDisposable
{
    /// <summary>Without links, as the store names its files; the temporary folder of macOS is below one.</summary>
    private readonly string _root = NativeFiles.ResolvePath( Directory.CreateTempSubdirectory( "sm-failure-record-" ).FullName );

    private readonly IOException _full = new( "No space left on device", 28 );

    public void Dispose( ) => Directory.Delete( _root, true );

    [Theory]
    [InlineData( "save" )]
    [InlineData( "create" )]
    [InlineData( "save as" )]
    [InlineData( "rename" )]
    [InlineData( "recovery" )]
    [InlineData( "switch" )]
    public void AFailedWriteCarriesTheExceptionToTheResult( string operation )
    {
        using var source = new SessionStore( PathOf( "Source" ) );
        using var state = source.Save( Session.Create( ), 0 ).Value!;
        var full = FileOperations.Durable with { WriteNewFile = ( _, _ ) => throw _full };
        using var failing = new SessionStore( PathOf( "Source" ), full );
        var operations = new SessionOperations( full );
        var changed = state with { Session = state.Session with { Info = state.Session.Info with { Name = "Changed" } } };

        var result = operation switch
        {
            "save" => operations.SaveOrConflict( failing, changed ),
            "create" => operations.Create( PathOf( "Created" ) ),
            "save as" => operations.SaveAs( failing, changed, PathOf( "Copy" ) ),
            "rename" => operations.Rename( failing, state, PathOf( "Renamed" ) ),
            "recovery" => operations.SaveRecovery( changed, PathOf( "Recovery" ) ),
            _ => operations.Switch( failing, changed, PathOf( "Other" ) )
        };

        Assert.False( result.Success );
        Assert.NotNull( result.Failure );
        Assert.Same( _full, result.Failure.Exception );
        Assert.Equal( StorageFailureCause.DiskFull, result.Failure.Cause );
        Assert.Equal( _root, Path.GetDirectoryName( result.Failure.Path ) );
    }

    [Fact]
    [Trait( "Category", "Unix" )]
    [UnsupportedOSPlatform( "windows" )]
    public void AnUnreadableSessionCarriesItsPathAndCauseWhenItIsOpened( )
    {
        var path = PathOf( "Private" );
        using ( var store = new SessionStore( path ) )
        {
            store.Save( Session.Create( ), 0 ).Value!.Dispose( );
        }

        File.SetUnixFileMode( path, UnixFileMode.None );

        var result = new SessionOperations( ).Open( path );

        Assert.Equal( LoadError.Io, result.LoadError );
        Assert.Equal( StorageFailureCause.NotPermitted, result.Failure?.Cause );
        Assert.Equal( path, result.Failure?.Path );
    }

    private string PathOf( string name ) => Path.Combine( _root, name + ".wayscriber" );
}
