using System.Reflection;
using SharpMarker.Interaction.Localization;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// The status bar and the toolbar's style row spell colour as the overlay's headings, the board editor and Settings do. The status bar's
/// colour offers another in the words its tool segment uses: "choose", since "pick" names taking a colour from the screen.
/// </summary>
public sealed class ChromeColourWordsTests
{
    [Fact]
    public void TheStatusBarAndTheStyleRowSpellColourTheBritishWay( )
    {
        var english = UiText.English;
        var texts = Captions( english.Status )
            .Concat( Captions( english.ToolbarStyles ) )
            .Append( english.ToolbarStyles.ColorHardToSeeOn( "Whiteboard" ) )
            .ToArray( );

        Assert.Contains( "Colour", texts );
        Assert.DoesNotContain( texts, text => text.Contains( LocalNames.AmericanSpelling, StringComparison.OrdinalIgnoreCase ) );
    }

    [Fact]
    public void TheStatusBarsColourOffersToChooseAnotherAsItsToolDoes( )
    {
        var status = UiText.English.Status;

        Assert.Equal( "Colour: click to choose another", status.ColorClickToPickAnother );
        Assert.Equal( "Tool: click to choose another", status.ToolClickToChooseAnother );
    }

    private static IEnumerable<string> Captions( object area ) => area
        .GetType( )
        .GetProperties( BindingFlags.Public | BindingFlags.Instance )
        .Where( property => property.PropertyType == typeof( string ) )
        .Select( property => ( string ) property.GetValue( area )! );
}

file static class LocalNames
{
    internal const string AmericanSpelling = "color";
}
