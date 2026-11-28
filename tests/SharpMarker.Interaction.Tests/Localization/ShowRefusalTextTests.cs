using System.Globalization;
using System.Text;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ShowRefusalTextTests
{
    [Fact]
    public void EveryOverlayBlockerUsesItsExistingNameInEnglishAndChinese( )
    {
        var rows = new StringBuilder( );
        foreach ( var spec in OperationSpecs.All.Where( spec => (spec.Holds & OperationHold.Overlay) != 0 ) )
        {
            var english = UiText.English;
            var chinese = UiText.SimplifiedChinese;
            rows
                .Append( spec.Slot )
                .Append( '\t' )
                .Append( english.AppNotices.OperationBlocked( english.Activity.Name( spec.Slot ) ) )
                .Append( '\t' )
                .Append( chinese.AppNotices.OperationBlocked( chinese.Activity.Name( spec.Slot ) ) )
                .Append( '\n' );
        }

        GoldenFile.AssertMatches( rows.ToString( ), nameof( ShowRefusalTextTests ) );
        Assert.Equal( string.Format( CultureInfo.InvariantCulture, PseudoLocale.Expand( "Finish the current operation first: {0}" ), "Screenshot" ),
            PseudoLocale.Text.AppNotices.OperationBlocked( "Screenshot" ) );
    }
}
