using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator.Tests;

/// <summary>
/// The thickness limits hold the default thickness and the eraser size within them. Only the limit meant does that, never a value the box
/// holds on the way to it, whether it is typed, pasted or stepped.
/// </summary>
public sealed class ThicknessLimitTests
{
    private const string Minimum = "minThickness";

    private const string Maximum = "maxThickness";

    [AvaloniaTheory]
    [InlineData( Maximum, "40", 1, 40, 20 )]
    [InlineData( Maximum, "12.5", 1, 12.5f, 12.5f )]
    [InlineData( Minimum, "10", 10, 50, 20 )]
    public Task ALimitTypedOverTheOldOneLeavesWhatFitsIt( string key, string typed, float minimum, float maximum, float eraser ) => With(
        ( window, document ) =>
    {
        Type( window, Focus( window, key ), typed );
        AssertThickness( document, minimum, maximum, Math.Max( 6, minimum ), eraser );

        MoveFocusAway( window );
        AssertThickness( document, minimum, maximum, Math.Max( 6, minimum ), eraser );

        return Task.CompletedTask;
    } );

    [AvaloniaFact]
    public Task ALimitBelowTheOthersHoldsThemOnceTheFocusLeaves( ) => With( ( window, document ) =>
    {
        Type( window, Focus( window, Maximum ), "4" );
        AssertThickness( document, minimum: 1, maximum: 4, thickness: 4, eraser: 4 );

        MoveFocusAway( window );
        Type( window, Focus( window, Maximum ), "40" );
        AssertThickness( document, minimum: 1, maximum: 40, thickness: 4, eraser: 4 );

        return Task.CompletedTask;
    } );

    [AvaloniaFact]
    public Task APastedAndASteppedLimitDoTheSame( ) => With( async ( window, document ) =>
    {
        var box = Focus( window, Maximum );
        SettingsWindowTests.Type( box, "4" );
        SettingsWindowTests.Type( box, "40" );
        AssertThickness( document, minimum: 1, maximum: 40, thickness: 6, eraser: 20 );

        MoveFocusAway( window );
        Type( window, Focus( window, Maximum ), "20.5" );
        MoveFocusAway( window );
        Focus( window, Maximum );
        Press( window, Key.Down, PhysicalKey.ArrowDown );
        Press( window, Key.Down, PhysicalKey.ArrowDown );
        AssertThickness( document, minimum: 1, maximum: 19.5f, thickness: 6, eraser: 19.5f );

        Press( window, Key.Up, PhysicalKey.ArrowUp );
        AssertThickness( document, minimum: 1, maximum: 20, thickness: 6, eraser: 20 );

        Wheel( window, -2 );
        Assert.True( document.Config.Drawing.EraserSize < 20 );

        Wheel( window, 2 );
        Assert.Equal( 20, document.Config.Drawing.EraserSize );
    } );

    [AvaloniaFact]
    public Task ASaveWhileTypingWritesWhatTheBoxHoldsAndTypingGoesOn( ) => With( async ( window, document ) =>
    {
        var box = Focus( window, Maximum );
        Type( window, box, "4" );
        window.KeyPress( Key.S, RawInputModifiers.Control, PhysicalKey.S, "s" );
        await SettingsProfile.Until( ( ) => !document.Dirty && AboutWindowTests.Find<Button>( window, EditorNames.Reload ).IsEnabled );
        AssertThickness( document, minimum: 1, maximum: 4, thickness: 4, eraser: 4 );

        // The box takes the focus back with its text selected, so typing starts the number again.
        Assert.Same( box, window.FocusManager!.GetFocusedElement( ) );
        Type( window, box, "40" );
        AssertThickness( document, minimum: 1, maximum: 40, thickness: 6, eraser: 20 );
    } );

    private static Task With( Func<EditorWindow, ConfigurationDocument, Task> test ) => SettingsWindowTests.With( async ( window, document, _ ) =>
    {
        document.Update( config => config with { Drawing = config.Drawing with { EraserSize = 20 } } );
        window.UpdateLayout( );

        await test( window, document );
    }, section: SettingsCatalogNames.Drawing, field: new( SettingsCatalogNames.Drawing, Maximum ) );

    private static void AssertThickness( ConfigurationDocument document, float minimum, float maximum, float thickness, float eraser )
    {
        var drawing = document.Config.Drawing;

        Assert.Equal( (minimum, maximum, thickness, eraser),
            (drawing.MinThickness, drawing.MaxThickness, drawing.DefaultThickness, drawing.EraserSize) );
    }

    private static TextBox Focus( EditorWindow window, string key )
    {
        var box = AboutWindowTests.Find<NumericUpDown>( window, FieldNames.Of( SettingsCatalogNames.Drawing, key ) )
            .GetVisualDescendants( )
            .OfType<TextBox>( )
            .Single( );

        Assert.True( box.Focus( ) );
        Dispatcher.UIThread.RunJobs( );

        return box;
    }

    private static void MoveFocusAway( EditorWindow window )
    {
        Assert.True( AboutWindowTests.Find<Control>( window, EditorNames.SettingsSearch ).Focus( ) );
        Dispatcher.UIThread.RunJobs( );
    }

    /// <summary>Selects what the box holds and types over it, one character at a time.</summary>
    private static void Type( EditorWindow window, TextBox box, string text )
    {
        box.SelectAll( );
        foreach ( var character in text )
        {
            window.KeyTextInput( character.ToString( ) );
            Dispatcher.UIThread.RunJobs( );
        }
    }

    private static void Press( EditorWindow window, Key key, PhysicalKey physical )
    {
        window.KeyPress( key, RawInputModifiers.None, physical, null );
        window.KeyRelease( key, RawInputModifiers.None, physical, null );
        Dispatcher.UIThread.RunJobs( );
    }

    private static void Wheel( EditorWindow window, int steps )
    {
        var number = AboutWindowTests.Find<NumericUpDown>( window, FieldNames.Of( SettingsCatalogNames.Drawing, Maximum ) );
        var middle = number.TranslatePoint( new( number.Bounds.Width / 2, number.Bounds.Height / 2 ), window )!.Value;
        for ( var step = 0; step < Math.Abs( steps ); step++ )
        {
            window.MouseWheel( middle, new( 0, Math.Sign( steps ) ) );
            Dispatcher.UIThread.RunJobs( );
        }
    }
}
