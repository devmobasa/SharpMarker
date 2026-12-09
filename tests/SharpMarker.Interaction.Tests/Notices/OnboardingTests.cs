using System.Reflection;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// The first-run tour goes on by doing what each step asks, however it is done, passes over steps already done, and ends by finishing,
/// skipping or Shift+Escape, saving where it stands. Its card takes clicks on itself only and hides under modal panels and chrome modes.
/// Tips suggest the key for a command run three times in a row the long way, within their limits.
/// </summary>
public sealed partial class OnboardingTests
{
    private static readonly Size2 Screen = new( 1280, 800 );

    /// <summary>
    /// A tour replayed before the saved state arrives keeps its own progress and takes every other field from the file, adding the palette
    /// opens counted since. The document's fields are listed, so a field it gains has to say whose it is.
    /// </summary>
    [Fact]
    public void AStateArrivingAfterAReplayGivesEveryFieldButTheToursProgress( )
    {
        var s = Scenario.Start( size: Screen );
        s.Command( CommandNames.ReplayTour );
        s.Key( TestKeys.ShiftEscape );

        var file = new OnboardingDocument
        {
            Step = 3,
            Goals = ["Draw"],
            TipsShown = 2,
            PaletteOpens = 1,
            TipsAcknowledged = true,
            Discovery = new( ) { Sessions = 4 },
            BackgroundAnswered = true,
            BackgroundEnabled = true
        };

        var arrived = s.App.ConfigureOnboarding( file, showing: false );

        var saved = Assert.Single( arrived.Effects.OfType<SaveOnboarding>( ) ).Document;
        Assert.Equal( file with { Tour = TourProgress.Skipped, Step = 0, Goals = saved.Goals }, saved );
        Assert.Empty( saved.Goals );
        Assert.Equal( TourFields.Concat( FileFields ).Order( StringComparer.Ordinal ), DocumentFields( ) );
    }

    /// <summary>What a tour replayed before the state arrived keeps of its own; the palette opens are added together.</summary>
    private static readonly string[] TourFields =
    [
        nameof( OnboardingDocument.SchemaVersion ), nameof( OnboardingDocument.Tour ), nameof( OnboardingDocument.Step ),
        nameof( OnboardingDocument.Goals ), nameof( OnboardingDocument.PaletteOpens )
    ];

    private static readonly string[] FileFields =
    [
        nameof( OnboardingDocument.TipsShown ), nameof( OnboardingDocument.TipsAcknowledged ), nameof( OnboardingDocument.Discovery ),
        nameof( OnboardingDocument.ImportAnswered ),
        nameof( OnboardingDocument.BackgroundAnswered ), nameof( OnboardingDocument.BackgroundEnabled ), nameof( OnboardingDocument.Unavailable )
    ];

    private static IEnumerable<string> DocumentFields( ) => typeof( OnboardingDocument )
        .GetProperties( BindingFlags.Public | BindingFlags.Instance )
        .Select( property => property.Name )
        .Order( StringComparer.Ordinal );
}
