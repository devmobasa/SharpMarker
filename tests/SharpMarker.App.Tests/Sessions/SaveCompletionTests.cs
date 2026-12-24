using SharpMarker.App;
using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

/// <summary>
/// A save's completion ends the save before the steps that follow it. One whose session cannot be adopted, here a session at a path no
/// lease was prepared for, throws on the owner thread, but leaves no save in flight that would stop every later autosave.
/// </summary>
public sealed class SaveCompletionTests
{
    [Fact]
    public async Task ACompletionWhoseAdoptionThrowsLeavesNoSaveInFlight( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-save-completion-" );
        try
        {
            var path = Path.Combine( root.FullName, "session.json" );
            using var source = new SessionStore( path );
            using var initial = source.Save( Session.Create( ), 0 ).Value!;
            using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
            using var owner = new SessionPersistence( path, new ManualTimeProvider( ), result => queue.Post( result ) );
            owner.Restore( load: false );
            Assert.True( owner.Restore( )
                .Success );

            owner.Start( initial.Session );
            var edited = initial.Session with { Info = initial.Session.Info with { Name = "Edited" } };
            owner.Observe( edited );
            var current = owner.SaveAndReport( edited );
            var queued = owner.SaveAndReport( edited );
            owner.Wait( );

            var other = Path.Combine( root.FullName, "elsewhere.wayscriber" );
            queue.Drain( result => Accept( owner, result, other ) );

            Assert.False( owner.Saving );
            Assert.True( current.IsCompletedSuccessfully );
            Assert.True( queued.IsCompletedSuccessfully );
            Assert.NotNull( await current );
            Assert.NotNull( await queued );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task AnExplicitSaveReportsItsOwnResultAfterAnEarlierSave( bool fail )
    {
        var root = Directory.CreateTempSubdirectory( "sm-save-completion-" );
        try
        {
            var path = Path.Combine( root.FullName, "session.json" );
            using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
            using var owner = new SessionPersistence( path, TimeProvider.System, result => queue.Post( result ) );
            var session = Session.Create( );
            owner.Start( session );
            if ( fail )
            {
                Directory.CreateDirectory( path );
            }

            owner.Save( session, force: true );
            var reported = owner.SaveAndReport( session );

            var accepted = 0;
            void Accept( OwnerResult result )
            {
                using ( result )
                {
                    owner.Accept( Assert.IsType<SaveCompleted>( result ) );
                    accepted++;
                    if ( accepted == 1 )
                    {
                        Assert.False( reported.IsCompleted );
                    }
                }
            }

            owner.Wait( );
            queue.Drain( Accept );
            owner.Wait( );
            queue.Drain( Accept );

            Assert.Equal( 2, accepted );
            Assert.True( reported.IsCompletedSuccessfully );
            Assert.Equal( fail, await reported is not null );
        }
        finally
        {
            root.Delete( true );
        }
    }

    /// <summary>Hands the save's completion to <paramref name="owner"/> as a session at <paramref name="other"/>, which it cannot adopt.</summary>
    private static void Accept( SessionPersistence owner, OwnerResult result, string other )
    {
        using ( result )
        {
            var saved = Assert.IsType<SaveCompleted>( result );
            var elsewhere = saved with { Result = saved.Result with { Active = saved.Result.Active! with { Path = other } } };

            Assert.Throws<InvalidOperationException>( ( ) => owner.Accept( elsewhere ) );
        }
    }
}
