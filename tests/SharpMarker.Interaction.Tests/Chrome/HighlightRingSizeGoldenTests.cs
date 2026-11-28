using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class HighlightRingSizeGoldenTests
{
    private const string SliderOwner = "toolbar:highlight-ring-size";

    [Fact]
    public void NarrowAndWideToolbarsDrawTheSameCompactControl( )
    {
        var rows = new List<string>( );
        foreach ( var width in new[] { 1280, 480 } )
        {
            var s = Start( width, UiText.English );
            var node = FindSlider( s );
            var slider = Assert.IsType<SliderVisual>( Assert.IsType<WidgetVisual>( node.Payload ).Slider );
            rows.Add( FormattableString.Invariant( $"{width} | {node.Key.Owner} | {node.Bounds} | {slider.Minimum}–{slider.Maximum} {slider.Unit}" ) );
            rows.Add( FormattableString.Invariant( $"  {slider.Readout} | compact={slider.Compact} | inline={slider.Inline}" ) );
        }

        GoldenFile.AssertMatches( string.Join( "\n", rows ), nameof( HighlightRingSizeGoldenTests ) );
    }

    [Fact]
    public void RingSizeReadoutEntryAndFeedbackUseTheSelectedLanguage( )
    {
        var rows = new List<string>( );
        foreach ( var text in new[] { UiText.English, UiText.SimplifiedChinese } )
        {
            var s = Start( 1280, text ).Key( "+" );
            var notice = s.App.State.Notices.Text;
            var node = FindSlider( s );
            var entry = Slider.CompactEntry( node.Bounds ).Center;
            s.Press( entry.X, entry.Y ).Release( );
            var editor = Assert.Single( s.App.Build( ).Select( item => item.Payload ).OfType<ValueEntryVisual>( ) );

            rows.Add( $"{text.Language} | {editor.Title} | {editor.Current} | {editor.Unit} | {editor.Hint} | {notice}" );
        }

        GoldenFile.AssertMatches( string.Join( "\n", rows ), nameof( HighlightRingSizeGoldenTests ) );
    }

    private static Scenario Start( int width, UiText text ) => Scenario.Start( size: new( width, 800 ), uiText: text )
        .Move( 240, 300 )
        .Command( CommandNames.ToggleHighlightPointer );

    private static DisplayNode FindSlider( Scenario s ) => Assert.Single( s.App.Build( ), node => node.Key.Owner == SliderOwner );
}
