using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Thickness bounds stay configuration policy: a slot cannot bring back a width the configured range no longer allows.</summary>
public sealed class PresetSlotThicknessTests
{
    [Theory]
    [InlineData( Tool.Pen, LocalThickness.Saved, LocalThickness.ReducedMaximum )]
    [InlineData( Tool.Rectangle, LocalThickness.SelectedShape, LocalThickness.DefaultMaximum )]
    [InlineData( Tool.Eraser, LocalThickness.Saved, LocalThickness.ReducedMaximum )]
    public void ApplyingASlotClampsItsWidthToTheConfiguredRange( Tool tool, float saved, float maximum )
    {
        var s = Start( maximum );
        LoadSlot( s, Slot( s, tool, saved ) );

        s.Command( PresetSlotCommands.Apply( 1 ) );

        Assert.Equal( tool, s.Session.Tools.CurrentTool );
        Assert.Equal( maximum, s.Session.Tools.StyleFor( tool ).Width );
    }

    [Fact]
    public void TheHighlighterKeepsItsDerivedWidthAsEveryOtherWidthCommandDoes( )
    {
        var s = Start( LocalThickness.ReducedMaximum );
        LoadSlot( s, Slot( s, Tool.Highlighter, LocalThickness.Saved ) );

        s.Command( PresetSlotCommands.Apply( 1 ) );

        Assert.Equal( LocalThickness.Saved, s.Session.Tools.StyleFor( Tool.Highlighter ).Width );
    }

    [Fact]
    public void ASlotWhoseWidthWasClampedIsLitOnceItsClampedSettingsAreCurrent( )
    {
        var s = Start( LocalThickness.ReducedMaximum );
        LoadSlot( s, Slot( s, Tool.Pen, LocalThickness.Saved ) );

        Assert.False( Lit( s ) );

        s.Command( PresetSlotCommands.Apply( 1 ) );

        Assert.True( Lit( s ) );
    }

    private static Scenario Start( float maximum ) => Scenario.Start( null,
        Session.Create( ) with { Tools = ToolSettings.Create( LocalThickness.DefaultWidth, 1, maximum ) },
        new( LocalThickness.OutputWidth, LocalThickness.OutputHeight ) );

    private static PresetSlot Slot( Scenario s, Tool tool, float width ) => new( tool, s.Session.Tools.StyleFor( tool ) with { Width = width },
        s.Session.Tools.Text );

    private static void LoadSlot( Scenario s, PresetSlot slot ) =>
        s.App.ConfigureStyles( s.App.State.StyleLibrary.Presets, s.App.State.StyleLibrary.Palettes, PresetSlots.Empty.SetItem( 0, slot ) );

    private static bool Lit( Scenario s ) => Assert.IsType<WidgetVisual>( s
        .App.Build( )
        .Single( node => node.Key.Owner == "toolbar:slot:1" )
        .Payload ).Checked == true;
}

file static class LocalThickness
{
    internal const int OutputWidth = 1920;

    internal const int OutputHeight = 1080;

    internal const float DefaultWidth = 6;

    internal const float ReducedMaximum = 10;

    internal const float DefaultMaximum = 50;

    internal const float Saved = 40;

    internal const float SelectedShape = 500;
}
