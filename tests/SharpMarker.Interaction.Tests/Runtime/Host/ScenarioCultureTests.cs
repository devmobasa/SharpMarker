using System.Collections.Immutable;
using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ScenarioCultureTests
{

    [Fact]
    public void ScenarioSnapshotsAreCultureIndependent( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterHighlighterMode )
            .Press( 300, 300 )
            .Move( 380, 320 )
            .Release( );

        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo( "en-US" );
            var expected = s.DisplayText( );
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo( "de-DE" );
            Assert.Equal( expected, s.DisplayText( ) );
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }
}
