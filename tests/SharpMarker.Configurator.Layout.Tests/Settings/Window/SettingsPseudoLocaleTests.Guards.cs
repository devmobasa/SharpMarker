using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;

namespace SharpMarker.Configurator.Tests;

public partial class SettingsPseudoLocaleTests
{
    [AvaloniaTheory]
    [InlineData( "Title" )]
    [InlineData( "Text" )]
    [InlineData( "Content" )]
    [InlineData( "Placeholder" )]
    [InlineData( "Tooltip" )]
    [InlineData( "Name" )]
    [InlineData( "Help" )]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task ProbeRejectsAnEnglishLeakInEveryCapturedChannel( string channel )
    {
        await WithWindow( async host =>
        {
            // Finish the window's queued status refresh before injecting text that must survive the capture.
            await AboutWindowTests.Settle( );
            InjectLeak( host, channel );
            Probe( host, "Negative control" );
            Assert.Contains( "Negative control | " + channel + " | " + LeakedCaption, _leaks );
        } );
    }

    [Theory]
    [InlineData( "English prose" )]
    [InlineData( "123 settings" )]
    [InlineData( "Save %" )]
    [InlineData( "#invalid" )]
    [InlineData( "Ctrl+English prose" )]
    [InlineData( "Wayscriber settings" )]
    [InlineData( "Regular" )]
    [InlineData( "[!! Selected !!] and leaked English" )]
    public void ExceptionsDoNotAdmitOrdinaryProseOrUnrenderedChoiceNames( string value )
    {
        Assert.False( IsException( "Text", value ) );
        Assert.False( IsSelected( value ) );
    }

    [Theory]
    [InlineData( "Black，Classroom，#000000", true )]
    [InlineData( "Black，#000000", true )]
    [InlineData( "Colour，Classroom，#000000", false )]
    [InlineData( "Black，Delete palette，#000000", false )]
    [InlineData( "Black，Classroom", false )]
    public void AColoursNameMayHoldOnlySavedNamesAndItsValue( string value, bool isAllowed )
    {
        _savedNames.UnionWith( ["Black", "Classroom"] );

        Assert.Equal( isAllowed, IsException( "Name", value ) );
        Assert.False( IsException( "Text", value ) );
    }

    private const string LeakedCaption = "Untranslated probe caption";

    private static void InjectLeak( PresetsTestHost host, string channel )
    {
        var search = host.Find<TextBox>( EditorNames.SettingsSearch );
        switch ( channel )
        {
            case "Title":
                host.Window.Title = LeakedCaption;
                break;
            case "Text":
                host.Find<TextBlock>( EditorNames.SaveState ).Text = LeakedCaption;
                break;
            case "Content":
                host.Find<Button>( EditorNames.Reload ).Content = LeakedCaption;
                break;
            case "Placeholder":
                search.PlaceholderText = LeakedCaption;
                break;
            case "Tooltip":
                ToolTip.SetTip( search, LeakedCaption );
                break;
            case "Name":
                AutomationProperties.SetName( search, LeakedCaption );
                break;
            case "Help":
                AutomationProperties.SetHelpText( search, LeakedCaption );
                break;
            default:
                throw new ArgumentOutOfRangeException( nameof( channel ) );
        }
    }
}
