using SharpMarker.Services.Persistence;

namespace SharpMarker.Services.Tests;

/// <summary>One rule names a session file, labels its catalogue entry and admits a recovered session's name.</summary>
public sealed class SessionNameTests
{
    [Theory]
    [InlineData( "Lecture 4", true )]
    [InlineData( "x", true )]
    [InlineData( null, false )]
    [InlineData( "", false )]
    [InlineData( "   ", false )]
    [InlineData( "Bad\nname", false )]
    public void ANameIsNotBlankAndHasNoControlCharacters( string? name, bool valid ) => Assert.Equal( valid, SessionNames.IsValid( name ) );

    [Fact]
    public void ANameHoldsAtMostSixtyFourCharacters( )
    {
        Assert.True( SessionNames.IsValid( new string( 'n', 64 ) ) );
        Assert.False( SessionNames.IsValid( new string( 'n', 65 ) ) );
        Assert.Equal( 20, SessionCatalogue.MaximumEntries );
    }
}
