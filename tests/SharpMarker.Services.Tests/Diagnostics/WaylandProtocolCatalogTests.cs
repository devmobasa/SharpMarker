using SharpMarker.Services.Diagnostics;

namespace SharpMarker.Services.Tests;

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
}
