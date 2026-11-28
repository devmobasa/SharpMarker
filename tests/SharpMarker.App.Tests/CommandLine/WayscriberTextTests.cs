using System.Text;
using SharpMarker.App;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

public sealed class WayscriberTextTests
{
    [Fact]
    public void EveryCompatibilityCaptionHasPinnedEnglishAndChinese( )
    {
        var result = new StringBuilder( );
        foreach ( var caption in Enum.GetValues<WayscriberCaption>( ) )
        {
            result.AppendLine( caption.ToString( ) );
            result.AppendLine( new EnglishWayscriberText( ).Caption( caption ) );
            result.AppendLine( new SimplifiedChineseWayscriberText( ).Caption( caption ) );
        }

        GoldenFile.AssertMatches( result.ToString( ), nameof( WayscriberTextTests ) );
    }

}
