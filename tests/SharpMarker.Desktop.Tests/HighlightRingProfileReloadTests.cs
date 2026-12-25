using SharpMarker.Config;
using SharpMarker.Interaction.Input;
using SharpMarker.TestSupport;

namespace SharpMarker.Desktop.Tests;

public sealed class HighlightRingProfileReloadTests
{
    [Fact]
    public void ReloadingTheProfilePreservesThePendingRingSave( )
    {
        var time = new ManualTimeProvider( );
        using var session = new PreviewSession( new PreviewSessionServices { Time = time } );
        var changes = new List<PreviewSettingsChange>( );
        session.SettingsChanged += changes.Add;

        session.Execute( CommandNames.ToggleHighlightPointer );
        session.Execute( CommandNames.IncreaseThickness );
        var preferences = session.Preferences;
        var authored = preferences.Authored;
        session.ApplyPreferences( preferences with { Authored = authored with { Drawing = authored.Drawing with { FontSize = 30 } } } );

        Assert.Empty( changes.OfType<PreviewConfigChange>( ) );
        time.Advance( TimeSpan.FromMilliseconds( 500 ) );
        session.Handle( new Tick( session.Now ) );

        var saved = Assert.Single( changes.OfType<PreviewConfigChange>( ) ).Authored;
        Assert.Equal( 56, saved.ClickHighlight.Radius );
        Assert.Equal( 30, saved.Drawing.FontSize );
    }
}
