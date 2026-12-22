using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class PresetSlotTests
{
    [Theory]
    [InlineData( 1, '!' )]
    [InlineData( 2, '@' )]
    [InlineData( 3, '#' )]
    [InlineData( 4, '$' )]
    [InlineData( 5, '%' )]
    public void RealShiftedDigitsSaveAndBareDigitsApplyWhileControlClears( int number, char symbol )
    {
        var s = Scenario
            .Start( )
            .Key( number.ToString( ) );
        Assert.Contains( $"Preset {number} is empty — Shift+{number}", s.App.State.Notices.Text );
        s
            .Command( CommandNames.EnterRectangleMode )
            .Command( CommandNames.SetColorBlue )
            .Command( CommandNames.SetDrawingFill, new Rgba( 30, 100, 160 ) )
            .Command( CommandNames.SetDrawingOpacity, 0.4f )
            .Command( CommandNames.SetDrawingThickness, 3f );

        var expected = s.Session.Tools.StyleFor( Tool.Rectangle );
        var chord = KeyChord.ResolveKeysym( symbol, Modifiers.Shift, true, ( uint ) ('0' + number) );
        s.Send( new KeyEvent( 0, chord.Key, symbol.ToString( ), true, false, chord.Modifiers ) );

        var slot = s.App.State.StyleLibrary.PresetSlots[number - 1];
        Assert.NotNull( slot );
        Assert.Equal( Tool.Rectangle, slot.Tool );
        Assert.Equal( expected, slot.Style );
        Assert.Contains( $"Saved preset {number}: Rectangle", s.App.State.Notices.Text );
        Assert.Equal( slot, Assert.Single( s.Effects.OfType<SaveStyleLibrary>( ) ).Slots[number - 1] );

        s
            .Command( CommandNames.EnterPenMode )
            .Command( CommandNames.SetColorRed )
            .Key( number.ToString( ) );

        Assert.Equal( Tool.Rectangle, s.Session.Tools.CurrentTool );
        Assert.Equal( expected, s.Session.Tools.StyleFor( Tool.Rectangle ) );
        Assert.Contains( $"Preset {number}: Rectangle", s.App.State.Notices.Text );

        s.Key( "Ctrl+" + number );
        Assert.Null( s.App.State.StyleLibrary.PresetSlots[number - 1] );
        Assert.Equal( $"Cleared preset {number}", ResultButtonTests.Message( s ) );
        Assert.Null( s.Effects
            .OfType<SaveStyleLibrary>( )
            .Last( )
            .Slots[number - 1] );

        s.Key( "Ctrl+" + number );
        Assert.Equal( $"Preset {number} is already empty", s.App.State.Notices.Text );
        Assert.Equal( 2, s.Effects
            .OfType<SaveStyleLibrary>( )
            .Count( ) );
    }

    [Fact]
    public void SavingWithASelectionCapturesThePrimaryShapeAndApplyingRestylesAsOneUndoStep( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterRectangleMode )
            .Command( CommandNames.SetColorBlue )
            .Press( 200, 200 )
            .Move( 260, 260 )
            .Release( )
            .Command( CommandNames.EnterTextMode )
            .Command( CommandNames.SetColorRed )
            .Press( 400, 300 )
            .Release( )
            .Text( "keep my font" )
            .Key( TestKeys.Enter )
            .Command( CommandNames.EnterSelectMode )
            .Press( 200, 220 )
            .Release( )
            .Command( PresetSlotCommands.Save( 2 ) );

        var slot = Assert.IsType<PresetSlot>( s.App.State.StyleLibrary.PresetSlots[1] );
        Assert.Equal( Tool.Rectangle, slot.Tool );
        Assert.Equal( s.Scene.Shapes[0].Style, slot.Style );
        s.Command( CommandNames.SelectAllObjects );
        var before = s.Scene.Shapes;
        var undo = s.UndoCount;
        s.Command( PresetSlotCommands.Apply( 2 ) );

        Assert.Equal( undo + 1, s.UndoCount );
        Assert.Equal( Tool.Select, s.Session.Tools.CurrentTool );
        Assert.All( s.Scene.Shapes, shape => Assert.Equal( slot.Style, shape.Style ) );
        Assert.Equal( Assert.IsType<TextShape>( before[1] ).TextStyle, Assert.IsType<TextShape>( s.Scene.Shapes[1] ).TextStyle );
        s.Command( CommandNames.Undo );
        Assert.Equal( before, s.Scene.Shapes );
    }

    [Fact]
    public void SavingOverwritesAndNamedPresetAndPaletteSavesKeepAllSlots( )
    {
        var s = Scenario
            .Start( )
            .Command( PresetSlotCommands.Save( 3 ) );
        var named = s.App.State.StyleLibrary.Presets;
        s
            .Command( CommandNames.EnterHighlighterMode )
            .Command( PresetSlotCommands.Save( 3 ) );

        Assert.Equal( Tool.Highlighter, s.App.State.StyleLibrary.PresetSlots[2]!.Tool );
        Assert.Equal( named, s.App.State.StyleLibrary.Presets );
        s
            .Command( CommandNames.SaveStylePreset )
            .Text( "Named pen" )
            .Key( TestKeys.Enter );

        Assert.Equal( s.App.State.StyleLibrary.PresetSlots, s.Effects
            .OfType<SaveStyleLibrary>( )
            .Last( )
            .Slots );
        Assert.Equal( "Named pen", s.App.State.StyleLibrary.Presets[^1].Name );
    }

    [Fact]
    public void ASaveWithoutPersistenceKeepsTheSnapshotAndReportsTheFailure( )
    {
        var s = Scenario.Start( );
        s.App.ConfigureStyleLibrary( false );
        s.Command( PresetSlotCommands.Save( 1 ) );
        Assert.NotNull( s.App.State.StyleLibrary.PresetSlots[0] );
        Assert.Contains( "persistence is not available", s.App.State.Notices.Text );
        Assert.DoesNotContain( s.Effects, effect => effect is SaveStyleLibrary );
    }
}
