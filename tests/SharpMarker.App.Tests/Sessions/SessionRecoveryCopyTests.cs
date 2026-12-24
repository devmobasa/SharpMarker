using System.Collections.Immutable;
using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Persistence;
using static SharpMarker.App.Tests.SessionPersistenceTests;

namespace SharpMarker.App.Tests;

/// <summary>The recovery copy of a drawing that is too large for the session file.</summary>
public sealed class SessionRecoveryCopyTests
{
    internal const int OneMebibyte = 1024 * 1024;

    /// <summary>A drawing over the user's size limit cannot be saved, so the recovery copy is the only file that can keep it.</summary>
    [Fact]
    public void ADrawingOverTheUsersSizeLimitIsStillKeptInTheRecoveryCopy( )
    {
        using var directory = new TestDirectory( );
        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        using var owner = new SessionPersistence( directory.Path, TimeProvider.System, result => queue.Post( result ) )
        {
            Settings = new SessionConfig { MaxFileSizeMb = 1 }
        };

        var session = Session.Create( );
        owner.Start( session );
        var large = WithText( session, 2 * OneMebibyte );
        owner.Observe( large );

        var recovery = Finish( owner, queue, large );

        Assert.NotNull( recovery );
        Assert.False( File.Exists( directory.Path ) );
        using var reader = new SessionStore( recovery );
        using var restored = reader.Load( ).Value;
        Assert.Equal( large.Document.Active.Shapes.AsEnumerable( ), restored!.Session.Document.Active.Shapes );
    }

    /// <summary>A recovery copy that is over the limit only because of its undo history keeps the drawing and leaves the history out.</summary>
    [Fact]
    public void ARecoveryCopyThatIsTooLargeWithItsHistoryIsWrittenWithoutIt( )
    {
        using var directory = new TestDirectory( );
        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        using var owner = new SessionPersistence( directory.Path, TimeProvider.System, result => queue.Post( result ) )
        {
            Settings = new SessionConfig { MaxFileSizeMb = 1 },
            RecoveryFileBytes = OneMebibyte
        };

        var session = Session.Create( );
        owner.Start( session );
        var drawn = WithErasedText( session, 2 * OneMebibyte );
        owner.Observe( drawn );

        var recovery = Finish( owner, queue, drawn );

        Assert.NotNull( recovery );
        using var reader = new SessionStore( recovery );
        using var restored = reader.Load( ).Value;
        Assert.Equal( "kept", Assert.IsType<TextShape>( Assert.Single( restored!.Session.Document.Active.Shapes ) ).Text );
        Assert.All( restored.Session.Histories.Values, history => Assert.True( history is { Undo.IsEmpty: true, Redo.IsEmpty: true } ) );
    }

    /// <summary>The failure of a recovery copy that no limit admits names the file, the limit and the size for the log.</summary>
    [Fact]
    public void ARecoveryCopyThatCannotBeWrittenSaysWhichFileWasTooLarge( )
    {
        using var directory = new TestDirectory( );
        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        using var owner = new SessionPersistence( directory.Path, TimeProvider.System, result => queue.Post( result ) )
        {
            Settings = new SessionConfig { MaxFileSizeMb = 1 },
            RecoveryFileBytes = OneMebibyte
        };

        var session = Session.Create( );
        owner.Start( session );
        var large = WithText( session, 2 * OneMebibyte );
        owner.Observe( large );

        var error = Assert.Throws<SessionRecoveryException>( ( ) => Finish( owner, queue, large ) );

        var refused = Assert.IsType<Config.Storage.FileTooLargeException>( error.InnerException );
        Assert.Equal( 1024 * 1024, refused.Limit );
        Assert.InRange( refused.Size!.Value, 2 * OneMebibyte, 3 * OneMebibyte );
        Assert.Contains( ".recovery-", refused.FilePath, StringComparison.Ordinal );
    }

    private static string? Finish( SessionPersistence owner, OwnerCompletionQueue<OwnerResult> queue, Session latest )
    {
        return owner.Finish( latest, ( ) => queue.Drain( Accept ), TimeSpan.FromSeconds( 30 ) );

        void Accept( OwnerResult result )
        {
            using ( result )
            {
                owner.Accept( Assert.IsType<SaveCompleted>( result ) );
            }
        }
    }

    internal static Session WithText( Session session, int length )
    {
        var page = session.Document.Active;

        return WithPage( session, page with { Shapes = Texts( length ) }, SceneHistory.Empty );
    }

    /// <summary>A small text on the page, and one undo step that brings back a text of <paramref name="length"/> characters.</summary>
    private static Session WithErasedText( Session session, int length )
    {
        var kept = Text( "kept" );
        var after = session.Document.Active with { Shapes = [kept] };
        var before = after with { Shapes = [kept, .. Texts( length )] };

        return WithPage( session, after, new( [new HistoryStep( "Delete", before, after )], [] ) );
    }

    private static Session WithPage( Session session, Scene page, SceneHistory history ) => session with
    {
        Document = session.Document with { Scenes = session.Document.Scenes.Replace( session.Document.Active, page ) },
        Histories = session.Histories.SetItem( page.Id, history )
    };

    /// <summary>At least <paramref name="length"/> characters, in texts of the longest size that a text may have.</summary>
    private static ImmutableArray<Shape> Texts( int length )
    {
        var count = length / TextLimits.MaximumCharacters + 1;

        return [.. Enumerable
            .Range( 0, count )
            .Select( index => Text( index.ToString( CultureInfo.InvariantCulture ).PadRight( TextLimits.MaximumCharacters, 'a' ) ) )];
    }

    private static TextShape Text( string text ) => new( )
    {
        Id = ShapeId.New( ),
        Text = text,
        TextStyle = new( "Sans", 20 ),
        Style = ToolSettings.Create( ).StyleFor( Tool.Text ),
        Placement = new( new( 10, 10 ), 0 )
    };
}
