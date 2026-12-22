using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Installing a new style library mid-session leaves no choice pointing at something that is gone.</summary>
public sealed class StyleReloadTests
{
    private const int OutputWidth = 1920;

    private const int OutputHeight = 1080;

    private const string SlotOwner = "toolbar:slot:1";

    [Fact]
    public void ARemovedChosenPresetIsClearedWithTheToolsItWouldRestore( )
    {
        var s = Scenario.Start( );
        s.App.ConfigureStyles( Presets( s ), s.App.State.StyleLibrary.Palettes );
        var chosen = s.App.State.StyleLibrary.Presets[1];
        s.Command( CommandNames.ChooseStylePreset, chosen.Id );

        Assert.Equal( chosen.Id, s.App.State.StyleLibrary.ChosenPreset );

        s.App.ConfigureStyles( s.App.State.StyleLibrary.Presets.RemoveAt( 1 ), s.App.State.StyleLibrary.Palettes );

        Assert.Null( s.App.State.StyleLibrary.ChosenPreset );

        // Choosing the first preset starts from the tools in use, not from the ones saved before the removed preset.
        var first = s.App.State.StyleLibrary.Presets[0];
        var before = s.Session.Tools;
        s.Command( CommandNames.ChooseStylePreset, first.Id );
        s.Command( CommandNames.ChooseStylePreset, first.Id );

        Assert.Equal( before, s.Session.Tools );
    }

    [Fact]
    public void AChosenPresetThatSurvivesStaysChosen( )
    {
        var s = Scenario.Start( );
        s.App.ConfigureStyles( Presets( s ), s.App.State.StyleLibrary.Palettes );
        var chosen = s.App.State.StyleLibrary.Presets[1];
        s.Command( CommandNames.ChooseStylePreset, chosen.Id );

        s.App.ConfigureStyles( s.App.State.StyleLibrary.Presets.RemoveAt( 0 ), s.App.State.StyleLibrary.Palettes );

        Assert.Equal( chosen.Id, s.App.State.StyleLibrary.ChosenPreset );
    }

    [Fact]
    public void AChosenPaletteBeyondTheNewLibraryIsClamped( )
    {
        var s = Scenario.Start( );
        ImmutableArray<Rgba> colours = [new( 1, 1, 1 )];
        s.App.ConfigureStyles( s.App.State.StyleLibrary.Presets,
            [.. s.App.State.StyleLibrary.Palettes, new ColorPalette( "Second", colours ), new ColorPalette( "Third", colours )] );
        s.Command( CommandNames.ChoosePalette );
        s.Command( CommandNames.ChoosePalette );

        Assert.Equal( 2, s.App.State.StyleLibrary.ChosenPalette );

        s.App.ConfigureStyles( s.App.State.StyleLibrary.Presets, [s.App.State.StyleLibrary.Palettes[0]] );

        Assert.Equal( 0, s.App.State.StyleLibrary.ChosenPalette );
    }

    [Fact]
    public void SlotHighlightsFollowTheNewSlots( )
    {
        var s = Scenario.Start( size: new( OutputWidth, OutputHeight ) );
        s.Command( PresetSlotCommands.Save( 2 ) );
        var others = s.App.State.StyleLibrary.PresetSlots;

        s.Command( CommandNames.EnterRectangleMode );
        s.Command( PresetSlotCommands.Save( 1 ) );
        var saved = s.App.State.StyleLibrary.PresetSlots;

        Assert.True( Lit( s ) );

        s.App.ConfigureStyles( s.App.State.StyleLibrary.Presets, s.App.State.StyleLibrary.Palettes, others );

        Assert.False( Lit( s ) );

        s.App.ConfigureStyles( s.App.State.StyleLibrary.Presets, s.App.State.StyleLibrary.Palettes, saved );

        Assert.True( Lit( s ) );
    }

    private static ImmutableArray<ToolPreset> Presets( Scenario s ) =>
        [s.App.State.StyleLibrary.Presets[0], s.App.State.StyleLibrary.Presets[0] with { Id = Guid.NewGuid( ), Name = "Second" }];

    private static bool Lit( Scenario s ) => Assert.IsType<WidgetVisual>( s
        .App.Build( )
        .Single( node => node.Key.Owner == SlotOwner )
        .Payload ).Checked == true;
}
