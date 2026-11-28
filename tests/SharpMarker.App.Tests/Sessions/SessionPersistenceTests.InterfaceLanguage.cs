using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

public sealed partial class SessionPersistenceTests
{
    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void AutosaveFailuresCaptionTheirErrorIdentityInTheCompletionLanguage( bool saveError )
    {
        using var directory = new TestDirectory( );
        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        using var owner = new SessionPersistence( directory.Path, TimeProvider.System, queue );
        owner.Start( Session.Create( ) );
        var result = new SessionOperationResult( null, SessionOperationError.SaveFailed );
        if ( saveError )
        {
            result = result with { SaveError = SaveError.Conflict };
        }

        using var completion = new SaveCompleted( 0, result );
        var notice = owner.Accept( completion );
        Assert.NotNull( notice );
        var code = saveError ? "Conflict" : "SaveFailed";
        Assert.Contains( PseudoLocale.Expand( code ), notice.Format( PseudoLocale.Text ), StringComparison.Ordinal );
        Assert.Equal( "Session save failed: " + code, notice.Format( UiText.English ) );
    }
}
