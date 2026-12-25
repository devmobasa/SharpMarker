using System.Reflection;
using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App.Tests;

[Collection( "Native overlay" )]
public sealed class SessionDiskFullTests
{
    /// <summary>A save that a remote command asked for fails on a full disk: its reply and the card on the screen hold the same sentence.</summary>
    [Theory]
    [InlineData( UiLanguageNames.English, "Session save failed: the disk is full; free some space" )]
    [InlineData( UiLanguageNames.SimplifiedChinese, "会话保存失败：磁盘已满；请删除一些文件" )]
    public void TheRemoteReplyAndTheCardSayTheSameAboutAFullDisk( string language, string sentence )
    {
        using var app = new Daemon( language: language );

        // Without a Chinese font on the system, the card would also hold the notice about the missing font.
        app.Controller.ReportInterfaceFontCoverage( static _ => true );
        LastingFailureTests.Show( app );

        var persistence = app.Persistence;
        FillDisk( persistence );
        var text = app.Controller.UiText;

        var reply = Answer( app, app.Sessions.SaveAndReport( app.Controller.PersistenceSnapshot, text, TestContext.Current.CancellationToken ) );

        Assert.Equal( RemoteReplyCode.Refused, reply.Code );
        Assert.Equal( sentence, reply.Message );
        Assert.EndsWith( WithoutSpaces( sentence ), WithoutSpaces( CardText( app ) ), StringComparison.Ordinal );
    }

    /// <summary>The reply once the owner has taken the save's result; the test stays on the owner's thread, which must also close the application.</summary>
    private static RemoteCommandReply Answer( Daemon app, Task<RemoteCommandReply> reply )
    {
        app.DrainUntil( ( ) => reply.IsCompleted );

        return reply
            .GetAwaiter( )
            .GetResult( );
    }

    /// <summary>The lines of the card, the file name first; it breaks its text where a line is full.</summary>
    private static string CardText( Daemon app )
    {
        var lines = app.Controller
            .Build( )
            .Where( node => node.Key.Owner == "recoveries:label" )
            .Select( node => (( WidgetVisual ) node.Payload).Label );

        return string.Concat( lines );
    }

    /// <summary>A line break takes the place of a space, so the text is compared without them.</summary>
    private static string WithoutSpaces( string text ) => text.Replace( " ", "", StringComparison.Ordinal );

    /// <summary>
    /// A full disk is named in the notice, and the exception comes with the result for the log. The same failure again, with another
    /// exception, gives no new notice.
    /// </summary>
    [Fact]
    public void AFullDiskIsNamedOnceAndCarriesItsException( )
    {
        using var directory = new SessionTestDirectory( );
        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        var full = false;
        var files = FileOperations.Durable with { WriteNewFile = ( path, write ) => WriteUnlessFull( full, path, write ) };
        using var owner = new SessionPersistence( directory.Path, TimeProvider.System, result => queue.Post( result ) )
        {
            Files = files,
            SaveFailureNotice = static result => new SessionFailureText.SaveFailureNotice( SessionFailureReason.Of( result ) )
        };
        var session = Session.Create( );
        owner.Start( session );
        session = Edit( owner, session );
        owner.Save( session );
        AcceptSave( owner, queue, failed: false );
        session = Edit( owner, session );
        full = true;
        var notices = new List<string?>( );
        for ( var attempt = 0; attempt < 2; attempt++ )
        {
            owner.Save( session );
            owner.Wait( );
            queue.Drain( result =>
            {
                using var saved = Assert.IsType<SaveCompleted>( result );
                Assert.Equal( 28, saved.Result.Failure?.Exception.HResult );
                Assert.Equal( directory.Path, saved.Result.Failure?.Path );
                notices.Add( owner.Accept( saved )?.Format( UiText.English ) );
            } );
        }

        Assert.Equal( ["Session save failed: the disk is full; free some space", null], notices );
    }

    /// <summary>Lets every later save of the application's session fail as on a full disk; the application makes its persistence itself.</summary>
    private static void FillDisk( SessionPersistence persistence )
    {
        var files = FileOperations.Durable with { WriteNewFile = ( path, write ) => WriteUnlessFull( full: true, path, write ) };

        typeof( SessionPersistence )
            .GetProperty( nameof( SessionPersistence.Files ), BindingFlags.Instance | BindingFlags.Public )!
            .SetValue( persistence, files );
    }

    private static void WriteUnlessFull( bool full, string path, Action<Stream> write )
    {
        if ( full )
        {
            throw new IOException( "No space left on device", 28 );
        }

        FileOperations.Durable.WriteNewFile( path, write );
    }

    private static Session Edit( SessionPersistence owner, Session session )
    {
        var edited = session with { Info = session.Info with { Name = "Edit " + Guid.NewGuid( ) } };
        owner.Observe( edited );

        return edited;
    }

    private static void AcceptSave( SessionPersistence owner, OwnerCompletionQueue<OwnerResult> queue, bool failed )
    {
        owner.Wait( );
        queue.Drain( result =>
        {
            using ( result )
            {
                Assert.Equal( failed, owner.Accept( Assert.IsType<SaveCompleted>( result ) ) is not null );
            }
        } );

        Assert.False( owner.Saving );
    }

    internal sealed class SessionTestDirectory : IDisposable
    {
        private readonly string _root = System.IO.Path.Combine( System.IO.Path.GetTempPath( ), "next-runtime-" + Guid.NewGuid( ) );

        internal SessionTestDirectory( ) => Directory.CreateDirectory( _root );

        internal string Path => System.IO.Path.Combine( _root, "session.json" );

        public void Dispose( )
        {
            for ( var attempt = 1; ; attempt++ )
            {
                try
                {
                    Directory.Delete( _root, true );

                    return;
                }
                catch ( IOException ) when ( attempt < 50 )
                {
                    Thread.Sleep( 100 );
                }
            }
        }
    }
}
