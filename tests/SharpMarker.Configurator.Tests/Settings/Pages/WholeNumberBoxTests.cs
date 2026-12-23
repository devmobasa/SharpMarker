using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>
/// The number boxes of the generated pages take what their setting can hold: a fraction typed into a whole-number setting is refused on
/// leaving the field, which shows what is saved, and a setting with fractions takes it.
/// </summary>
public sealed class WholeNumberBoxTests
{
    private const string UndoLimit = "undoLimit";

    private const string HitTolerance = "hitTolerance";

    [AvaloniaFact]
    public async Task AWholeNumberSettingRefusesAFraction( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            var limit = Open( window, SettingsCatalogNames.Drawing, UndoLimit );

            Enter( window, limit, "30.6" );

            Assert.Equal( 200, document.Config.Drawing.UndoLimit );
            Assert.Equal( (200m, "200"), (limit.Value, limit.Text) );

            Enter( window, limit, "30" );

            Assert.Equal( 30, document.Config.Drawing.UndoLimit );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task AFractionalSettingTakesAFraction( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            var tolerance = Open( window, SettingsCatalogNames.Drawing, HitTolerance );

            Enter( window, tolerance, "2.5" );

            Assert.Equal( 2.5f, document.Config.Drawing.HitTolerance );
            Assert.Equal( 2.5m, tolerance.Value );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task AnExplicitSavedUndoDepthRefusesAFraction( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            var depth = Open( window, SettingNames.Session, SessionLimitNames.MaxPersistedUndoDepth );
            AboutWindowTests.Find<CheckBox>( window, depth.Name + "_runtime" ).IsChecked = false;
            Assert.True( depth.IsEnabled );

            Enter( window, depth, "30.6" );

            Assert.Equal( 200, document.Config.Session.MaxPersistedUndoDepth );
            Assert.Equal( (200m, "200"), (depth.Value, depth.Text) );

            Enter( window, depth, "30" );

            Assert.Equal( 30, document.Config.Session.MaxPersistedUndoDepth );
            await Task.CompletedTask;
        } );
    }

    /// <summary>The box never holds the fraction, not even while it is typed, so no edit of it starts.</summary>
    [AvaloniaFact]
    public async Task AFractionNeverBecomesTheValueOfAWholeNumberBox( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            var limit = Open( window, SettingsCatalogNames.Drawing, UndoLimit );
            TypeOver( window, limit, "30.6" );
            var typedLimit = limit.Value;

            var depth = Open( window, SettingNames.Session, SessionLimitNames.MaxPersistedUndoDepth );
            AboutWindowTests.Find<CheckBox>( window, depth.Name + "_runtime" ).IsChecked = false;
            TypeOver( window, depth, "30.6" );

            Assert.Equal( (200m, 200m), (typedLimit, depth.Value) );
            await Task.CompletedTask;
        } );
    }

    /// <summary>Enter lets the box step again, and the step starts from the saved number, not from the fraction.</summary>
    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task AStepAfterAFractionAndEnterStartsFromTheSavedNumber( bool wheel )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            var limit = Open( window, SettingsCatalogNames.Drawing, UndoLimit );
            limit.BringIntoView( );
            window.UpdateLayout( );
            TypeOver( window, limit, "30.6" );

            Press( window, Key.Enter, PhysicalKey.Enter );
            if ( wheel )
            {
                var middle = limit.TranslatePoint( new( limit.Bounds.Width / 2, limit.Bounds.Height / 2 ), window )!.Value;
                window.MouseWheel( middle, new( 0, 1 ) );
                Dispatcher.UIThread.RunJobs( );
            }
            else
            {
                Press( window, Key.Up, PhysicalKey.ArrowUp );
            }

            var stepped = 200 + limit.Increment;
            Assert.Equal( stepped, document.Config.Drawing.UndoLimit );
            Assert.Equal( stepped, limit.Value );
            await Task.CompletedTask;
        } );
    }

    private static NumericUpDown Open( EditorWindow window, string section, string key )
    {
        EditorTests.OpenSetting( window, section, key );

        return AboutWindowTests.Find<NumericUpDown>( window, FieldNames.Of( section, key ) );
    }

    /// <summary>Types <paramref name="text"/> over what a number's box holds, then moves the focus away, as leaving the field does.</summary>
    private static void Enter( EditorWindow window, NumericUpDown number, string text )
    {
        TypeOver( window, number, text );
        Assert.True( AboutWindowTests.Find<Control>( window, EditorNames.SettingsSearch ).Focus( ) );

        Dispatcher.UIThread.RunJobs( );
    }

    private static void TypeOver( EditorWindow window, NumericUpDown number, string text )
    {
        var box = number
            .GetVisualDescendants( )
            .OfType<TextBox>( )
            .First( );

        Assert.True( box.Focus( ) );
        box.SelectAll( );
        window.KeyTextInput( text );
        Dispatcher.UIThread.RunJobs( );
    }

    private static void Press( EditorWindow window, Key key, PhysicalKey physical )
    {
        window.KeyPress( key, RawInputModifiers.None, physical, null );
        window.KeyRelease( key, RawInputModifiers.None, physical, null );
        Dispatcher.UIThread.RunJobs( );
    }
}
