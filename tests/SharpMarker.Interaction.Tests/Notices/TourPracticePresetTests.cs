using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>The practice board gives back the style preset that was chosen before it, with the tools from before that preset.</summary>
public sealed class TourPracticePresetTests
{
    /// <summary>The first choice of the preset after the tour turns it on, and the second gives back the user's own pen.</summary>
    [Fact]
    public void APresetChosenOnThePracticeBoardIsNotChosenAfterTheTour( )
    {
        var s = Scenario
            .Start( size: new( 1000, 700 ) )
            .Command( CommandNames.SetColorBlue );

        var own = Pen( s );
        var preset = s.App.State.StyleLibrary.Presets[0];
        s.App.ConfigureOnboarding( new( ) );
        s
            .Command( CommandNames.SetColorGreen )
            .Command( CommandNames.ChooseStylePreset, preset.Id );

        EndPractice( s );
        var chosen = s.App.State.StyleLibrary.ChosenPreset;

        Assert.Equal( own, Pen( s ) );

        s.Command( CommandNames.ChooseStylePreset, preset.Id );
        Assert.Equal( preset.Style.Stroke, Pen( s ).Stroke );

        s.Command( CommandNames.ChooseStylePreset, preset.Id );
        Assert.Equal( own, Pen( s ) );
        Assert.Null( chosen );
    }

    [Theory]
    [InlineData( CommandNames.SetColorGreen )]
    [InlineData( CommandNames.IncreaseThickness )]
    [InlineData( CommandNames.ClearSavedToolState )]
    public void AStyleChangedOnThePracticeBoardKeepsThePresetFromBeforeTheTour( string change )
    {
        var s = WithPreset( out var own, out var preset );
        s.App.ConfigureOnboarding( new( ) );
        s.Command( change );

        Assert.Null( s.App.State.StyleLibrary.ChosenPreset );

        EndPractice( s );

        AssertPresetGivesBack( s, preset, own );
    }

    [Fact]
    public void APresetTurnedOffOnThePracticeBoardIsChosenAgainAfterTheTour( )
    {
        var s = WithPreset( out var own, out var preset );
        s.App.ConfigureOnboarding( new( ) );
        s.Command( CommandNames.ChooseStylePreset, preset );

        Assert.Null( s.App.State.StyleLibrary.ChosenPreset );
        Assert.Equal( own, Pen( s ) );

        EndPractice( s );

        AssertPresetGivesBack( s, preset, own );
    }

    /// <summary>The practice board starts with the preset's tools, so the preset shows as chosen there too.</summary>
    [Fact]
    public void APresetLeftAloneIsChosenDuringAndAfterTheTour( )
    {
        var s = WithPreset( out var own, out var preset );
        var pen = Pen( s );

        s.App.ConfigureOnboarding( new( ) );

        Assert.NotNull( s.App.DrawingBeforeTour );
        Assert.Equal( preset, s.App.State.StyleLibrary.ChosenPreset );
        Assert.Equal( pen, Pen( s ) );

        EndPractice( s );

        AssertPresetGivesBack( s, preset, own );
    }

    [Fact]
    public void APresetDeletedDuringPracticeIsNotChosenAfterTheTour( )
    {
        var s = WithPreset( out _, out var preset );
        var pen = Pen( s );
        var library = s.App.State.StyleLibrary;
        var other = library.Presets[0] with { Id = Guid.NewGuid( ), Name = "Other" };
        s.App.ConfigureOnboarding( new( ) );

        s.App.ConfigureStyles( [other], library.Palettes );
        EndPractice( s );

        Assert.DoesNotContain( library.Presets, item => item.Id == preset );
        Assert.Null( library.ChosenPreset );
        Assert.Equal( pen, Pen( s ) );

        // Another preset starts from the tools in use, not from the ones before the deleted preset.
        s.Command( CommandNames.ChooseStylePreset, other.Id );
        s.Command( CommandNames.ChooseStylePreset, other.Id );

        Assert.Equal( pen, Pen( s ) );
    }

    /// <summary>A reload changes the tools in use and leaves the ones from before the preset alone, with the practice board open or not.</summary>
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AReloadLeavesTheToolsFromBeforeThePresetAsTheyWere( bool practice )
    {
        var s = WithPreset( out _, out var preset );
        var before = s.App.State.StyleLibrary.BeforePreset;
        var config = s.App.State.Config;
        if ( practice )
        {
            s.App.ConfigureOnboarding( new( ) );
        }

        s.App.ApplyConfiguration( config with { Drawing = config.Drawing with { FontSize = 30, SmoothingPasses = 5 } } );
        if ( practice )
        {
            EndPractice( s );
        }

        Assert.Equal( 30, s.Session.Tools.Text.Size );
        Assert.Equal( 5, s.Session.Tools.SmoothingPasses );

        s.Command( CommandNames.ChooseStylePreset, preset );

        Assert.NotNull( before );
        Assert.Equal( before, s.Session.Tools );
    }

    /// <summary>A drawing with a pen of the user's own, <paramref name="own"/>, and then a preset chosen over it.</summary>
    private static Scenario WithPreset( out Style own, out Guid preset )
    {
        var s = Scenario
            .Start( size: new( 1000, 700 ) )
            .Command( CommandNames.SetColorBlue );

        own = Pen( s );
        preset = s.App.State.StyleLibrary.Presets[0].Id;
        s.Command( CommandNames.ChooseStylePreset, preset );

        Assert.NotEqual( own, Pen( s ) );

        return s;
    }

    private static void EndPractice( Scenario s )
    {
        Assert.NotNull( s.App.DrawingBeforeTour );
        s.Key( TestKeys.ShiftEscape );
        Assert.Null( s.App.DrawingBeforeTour );
    }

    /// <summary>The preset is chosen, and choosing it again gives the user the pen from before it.</summary>
    private static void AssertPresetGivesBack( Scenario s, Guid preset, Style own )
    {
        var chosen = s.App.State.StyleLibrary.ChosenPreset;
        s.Command( CommandNames.ChooseStylePreset, preset );

        Assert.Equal( own, Pen( s ) );
        Assert.Equal( preset, chosen );
        Assert.Null( s.App.State.StyleLibrary.ChosenPreset );
    }

    private static Style Pen( Scenario s ) => s.Session.Tools.StyleFor( Tool.Pen );
}
