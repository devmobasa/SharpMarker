using Wayscriber.Services.Diagnostics;

namespace Wayscriber.Services.Tests;

public sealed class WaylandProtocolCatalogTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void PinchIsOptionalAndExplainedInBothLanguagesWithOrWithoutTheGlobal( bool advertised )
    {
        const string name = "zwp_pointer_gestures_v1";
        var globals = new Dictionary<string, uint>( );
        if ( advertised )
        {
            globals.Add( name, 3 );
        }

        var snapshot = WaylandProtocolCatalog.Reached( [name], globals );
        var protocol = Assert.Single( snapshot.Protocols );
        Assert.Equal( name, protocol.Interface );
        Assert.Equal( advertised ? 3u : ( uint? ) null, protocol.Version );
        Assert.Equal( DoctorNeed.Optional, protocol.Need );
        var feature = Assert.Single( protocol.Features );
        Assert.Equal( "touchpad pinch zoom", new EnglishDoctorText( ).Features[feature] );
        Assert.Equal( "触控板捏合缩放", new SimplifiedChineseDoctorText( ).Features[feature] );
    }

    [Theory]
    [InlineData( "zwlr_virtual_pointer_manager_v1", 2u, false )]
    [InlineData( "zwlr_virtual_pointer_manager_v1", 2u, true )]
    [InlineData( "org_kde_kwin_fake_input", 6u, false )]
    [InlineData( "org_kde_kwin_fake_input", 6u, true )]
    public void ScrollPassthroughProtocolsAreOptionalAndExplainedInBothLanguages( string name, uint version, bool advertised )
    {
        var globals = new Dictionary<string, uint>( );
        if ( advertised )
        {
            globals.Add( name, version );
        }

        var snapshot = WaylandProtocolCatalog.Reached( [name], globals );
        var protocol = Assert.Single( snapshot.Protocols );
        Assert.Equal( name, protocol.Interface );
        Assert.Equal( advertised ? version : ( uint? ) null, protocol.Version );
        Assert.Equal( DoctorNeed.Optional, protocol.Need );
        var feature = Assert.Single( protocol.Features );
        Assert.Equal( "scrolling the window below the overlay", new EnglishDoctorText( ).Features[feature] );
        Assert.Equal( "滚动叠层下方的窗口", new SimplifiedChineseDoctorText( ).Features[feature] );
    }
}
