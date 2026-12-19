using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Names;
using SharpMarker.TestSupport;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Tests;

public sealed class PresetNoticeTests
{
    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void SuccessfulSlotsAndNamedPresetsRespectTheNoticeSwitch( bool enabled )
    {
        var s = Scenario.Start( new( ) { Toolbar = new( ) { ShowPresetToasts = enabled } } );
        s.Command( PresetSlotCommands.Save( 1 ) );
        Assert.Equal( enabled, s.App.State.Notices.Text is not null );
        Assert.NotNull( s.App.State.StyleLibrary.PresetSlots[0] );
        Assert.Single( s.Effects.OfType<SaveStyleLibrary>( ) );
        s.Advance( 7000 ).Command( CommandNames.EnterRectangleMode ).Command( PresetSlotCommands.Apply( 1 ) );
        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
        Assert.Equal( enabled, s.App.State.Notices.Text is not null );
        s.Advance( 7000 ).Command( PresetSlotCommands.Clear( 1 ) );
        Assert.Null( s.App.State.StyleLibrary.PresetSlots[0] );
        Assert.Equal( enabled, s.App.State.Notices.Text is not null );
        s.Advance( 7000 ).Command( CommandNames.ChooseStylePreset );
        Assert.NotNull( s.App.State.StyleLibrary.ChosenPreset );
        Assert.Equal( enabled, s.App.State.Notices.Text is not null );
        s.Advance( 7000 ).Command( CommandNames.SaveStylePreset );
        Assert.Equal( enabled, s.App.State.Notices.Text is not null );
        s.Text( "Quiet pen" ).Key( TestKeys.Enter );
        Assert.Contains( s.App.State.StyleLibrary.Presets, preset => preset.Name == "Quiet pen" );
        Assert.Equal( enabled, s.App.State.Notices.Text is not null );
        Assert.Equal( enabled, s.Effects.OfType<SaveStyleLibrary>( ).Last( ).AnnounceSuccess );
    }

    [Fact]
    public void QuietSuccessPreservesExistingErrorsAndRefusalsStillExplainThemselves( )
    {
        var s = Scenario.Start( new( ) { Toolbar = new( ) { ShowPresetToasts = false } } );
        s.Command( PresetSlotCommands.Apply( 1 ) );
        Assert.Contains( "Preset 1 is empty", s.App.State.Notices.Text );
        s.Command( PresetSlotCommands.Save( 1 ) );
        Assert.Contains( "Preset 1 is empty", s.App.State.Notices.Text );
        s.Command( PresetSlotCommands.Clear( 1 ) ).Command( PresetSlotCommands.Clear( 1 ) );
        Assert.Equal( "Preset 1 is already empty", s.App.State.Notices.Text );
        s.App.ConfigureStyleLibrary( false );
        s.Command( PresetSlotCommands.Save( 1 ) );
        Assert.Contains( "persistence is not available", s.App.State.Notices.Text );
    }

    [Theory]
    [InlineData( TestKeys.Enter )]
    [InlineData( TestKeys.Space )]
    public void ToolbarToggleWorksWithKeyboardAndReloadsWithoutChangingAuthoredToolbar( string key )
    {
        var s = ToolbarGridSupport.Open( TokenNames.Settings );
        ToolbarGridSupport.FocusByTab( s, "preset-toasts" );
        s.Key( TestKeys.ShiftTab );
        Assert.Equal( "remember", ToolbarGridSupport.Focused( s ) );
        s.Key( TestKeys.Tab ).Key( key );
        Assert.False( s.App.State.StyleLibrary.PresetToasts );
        Assert.True( s.App.State.Config.Toolbar.ShowPresetToasts );
        Assert.False( ToolbarGridSupport.Visual( s, "preset-toasts" ).Checked );
        Assert.Single( s.Effects.OfType<SaveOverlayPreferences>( ) );
        s.App.ApplyConfiguration( s.App.State.Config with { Drawing = new( ) { FontSize = 24 } } );
        Assert.False( s.App.State.StyleLibrary.PresetToasts );
        Assert.False( ToolbarGridSupport.Visual( s, "preset-toasts" ).Checked );
        var config = s.App.State.Config;
        s.App.ApplyConfiguration( config with { Toolbar = config.Toolbar with { ShowPresetToasts = false } } );
        s.App.ApplyConfiguration( config );
        Assert.True( s.App.State.StyleLibrary.PresetToasts );
        Assert.True( ToolbarGridSupport.Visual( s, "preset-toasts" ).Checked );
    }
}
