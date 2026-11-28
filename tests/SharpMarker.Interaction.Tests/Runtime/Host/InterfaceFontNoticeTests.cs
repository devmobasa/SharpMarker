using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class InterfaceFontNoticeTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void OverlayProbesOnlyChineseAndReportsMissingFontsOncePerRuntime( bool coversHan )
    {
        var s = Scenario.Start( );
        var probes = new List<int>( );
        s.App.ReportInterfaceFontCoverage( scalar =>
        {
            probes.Add( scalar );

            return coversHan;
        } );
        Assert.Empty( probes );
        var chinese = ChineseChromeFixture.Text;
        s.App.ApplyConfiguration( s.App.State.Config, chinese );
        // A daemon may reload its language while hidden. Only a displayed overlay asks for the notice.
        Assert.Empty( probes );
        s.App.ReportInterfaceFontCoverage( _ => throw new InvalidOperationException( "The original manager must remain configured." ) );
        Assert.NotEmpty( probes );
        if ( coversHan )
        {
            Assert.DoesNotContain( "noto-fonts-cjk", s.App.State.Notices.Text ?? "", StringComparison.Ordinal );
        }
        else
        {
            Assert.Contains( "CJK", s.DisplayText( ), StringComparison.Ordinal );
            Assert.Contains( "Noto Sans CJK", s.DisplayText( ), StringComparison.Ordinal );
            Assert.Contains( "--doctor", s.DisplayText( ), StringComparison.Ordinal );
            Assert.Contains( "recoveries", s.Surfaces );
        }

        var count = probes.Count;
        s.App.Tell( "Other notice" );
        s.App.ApplyConfiguration( s.App.State.Config, UiText.English );
        s.App.ApplyConfiguration( s.App.State.Config, chinese );
        s.App.ReportInterfaceFontCoverage( _ => throw new InvalidOperationException( "The probe must remain cached." ) );
        Assert.Equal( count, probes.Count );
        Assert.Equal( "Other notice", s.App.State.Notices.Text );
    }
}
