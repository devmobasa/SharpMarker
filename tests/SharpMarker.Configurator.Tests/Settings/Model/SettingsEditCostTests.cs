using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>What one edit costs the Settings window: a keystroke in a text row and a step of a slider, each settled on the dispatcher.</summary>
public sealed class SettingsEditCostTests( ITestOutputHelper output )
{
    [AvaloniaFact]
    [Trait( "Category", "Measurement" )]
    public async Task KeystrokesAndSliderStepsReportTheirCostPerEdit( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            EditorTests.OpenSetting( window, SettingsCatalogNames.Capture, LocalNames.FilenameTemplate );
            var box = AboutWindowTests.Find<TextBox>( window, FieldNames.Of( SettingsCatalogNames.Capture, LocalNames.FilenameTemplate ) );
            Report( "keystroke", LocalNames.Keystrokes, _ => SettingsWindowTests.Type( box, box.Text + LocalNames.Typed ) );

            EditorTests.OpenSetting( window, SettingsCatalogNames.Toolbar, LocalNames.PositionX );
            var slider = AboutWindowTests.Find<Slider>( window, FieldNames.Of( SettingsCatalogNames.Toolbar, LocalNames.PositionX ) );
            Report( "slider step", LocalNames.SliderSteps, step =>
            {
                slider.Value = step;
                Dispatcher.UIThread.RunJobs( );
            } );

            await Task.CompletedTask;
        } );
    }

    /// <summary>
    /// A keystroke changes its own section and leaves every other section the same instance, so the next revision's snapshot keeps their
    /// JSON and turns only the edited section into JSON again.
    /// </summary>
    [AvaloniaFact]
    public async Task AKeystrokeKeepsEveryOtherSectionAndItsJson( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            EditorTests.OpenSetting( window, SettingsCatalogNames.Capture, LocalNames.FilenameTemplate );
            var box = AboutWindowTests.Find<TextBox>( window, FieldNames.Of( SettingsCatalogNames.Capture, LocalNames.FilenameTemplate ) );
            SettingsWindowTests.Type( box, box.Text + LocalNames.Typed );
            var before = window.Snapshot;
            var json = SettingsJson.Sections.ToDictionary( section => section, before.Section );

            SettingsWindowTests.Type( box, box.Text + LocalNames.Typed );

            var after = window.Snapshot;
            var kept = SettingsJson.Sections.Where( section =>
                ReferenceEquals( SettingsJson.Value( before.Config, section ), SettingsJson.Value( after.Config, section ) ) &&
                ReferenceEquals( json[section], after.Section( section ) ) );

            Assert.Equal( SettingsJson.Sections.Remove( SettingsCatalogNames.Capture ), kept );
            Assert.Equal( box.Text, after.Value( SettingsCatalogNames.Capture, LocalNames.FilenameTemplate )!.GetValue<string>( ) );
            await Task.CompletedTask;
        } );
    }

    /// <summary>
    /// A keystroke writes the plain controls of its own section and no other section's. A choice cleared on the screen edits nothing, so
    /// only a refresh that writes its control shows the setting in it again: the one in the edited section comes back, the other stays empty.
    /// </summary>
    [AvaloniaFact]
    public async Task AKeystrokeWritesOnlyThePlainControlsOfItsOwnSection( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            EditorTests.OpenSetting( window, SettingsCatalogNames.Daemon, LocalNames.ActivationSignal );
            var elsewhere = AboutWindowTests.Find<ComboBox>( window, FieldNames.Of( SettingsCatalogNames.Daemon, LocalNames.ActivationSignal ) );
            EditorTests.OpenSetting( window, SettingsCatalogNames.Capture, LocalNames.FilenameTemplate );
            var own = AboutWindowTests.Find<ComboBox>( window, FieldNames.Of( SettingsCatalogNames.Capture, LocalNames.Format ) );
            var box = AboutWindowTests.Find<TextBox>( window, FieldNames.Of( SettingsCatalogNames.Capture, LocalNames.FilenameTemplate ) );
            SettingsWindowTests.Type( box, box.Text + LocalNames.Typed );
            elsewhere.SelectedItem = null;
            own.SelectedItem = null;

            SettingsWindowTests.Type( box, box.Text + LocalNames.Typed );

            Assert.Equal( new AppConfig( ).Capture.Format, own.SelectedItem );
            Assert.Null( elsewhere.SelectedItem );
            await Task.CompletedTask;
        } );
    }

    /// <summary>
    /// The first edit of a frame refreshes the status at once, and the edits after it in the same frame share one refresh when the dispatcher
    /// next runs: the marker of the setting the later edits changed shows only then.
    /// </summary>
    [AvaloniaFact]
    public async Task EditsWithinOneFrameShareOneDeferredStatusRefresh( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            EditorTests.OpenSetting( window, SettingsCatalogNames.Toolbar, LocalNames.PositionX );
            var x = AboutWindowTests.Find<Slider>( window, FieldNames.Of( SettingsCatalogNames.Toolbar, LocalNames.PositionX ) );
            var y = AboutWindowTests.Find<Slider>( window, FieldNames.Of( SettingsCatalogNames.Toolbar, LocalNames.PositionY ) );
            var xMarker = AboutWindowTests.Find<Control>( window, FieldNames.Modified( FieldNames.Of( SettingsCatalogNames.Toolbar, LocalNames.PositionX ) ) );
            var yMarker = AboutWindowTests.Find<Control>( window, FieldNames.Modified( FieldNames.Of( SettingsCatalogNames.Toolbar, LocalNames.PositionY ) ) );

            x.Value = 1;

            Assert.True( xMarker.IsVisible );

            for ( var step = 1; step <= LocalNames.FrameSteps; step++ )
            {
                y.Value = step;
            }

            Assert.Equal( LocalNames.FrameSteps / 100f, document.Config.Toolbar.PositionY );
            Assert.False( yMarker.IsVisible );

            Dispatcher.UIThread.RunJobs( );

            Assert.True( yMarker.IsVisible );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task AFieldThatDrawsAnotherSectionFollowsAnEditThere( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            EditorTests.OpenSetting( window, SettingNames.Session, SessionLimitNames.MaxPersistedUndoDepth );
            var depth = AboutWindowTests.Find<NumericUpDown>( window, FieldNames.Of( SettingNames.Session, SessionLimitNames.MaxPersistedUndoDepth ) );
            EditorTests.OpenSetting( window, SettingsCatalogNames.Drawing, LocalNames.UndoLimit );
            var limit = AboutWindowTests.Find<NumericUpDown>( window, FieldNames.Of( SettingsCatalogNames.Drawing, LocalNames.UndoLimit ) );

            limit.Value = LocalNames.EditedUndoLimit;

            Assert.Equal( LocalNames.EditedUndoLimit, depth.Value );
            await Task.CompletedTask;
        } );
    }

    /// <summary>Runs one warming edit, then <paramref name="count"/> measured ones, and reports the time and the bytes allocated per edit.</summary>
    private void Report( string edit, int count, Action<int> step )
    {
        step( 0 );

        var start = Stopwatch.GetTimestamp( );
        var before = GC.GetAllocatedBytesForCurrentThread( );
        for ( var index = 1; index <= count; index++ )
        {
            step( index );
        }

        var bytes = GC.GetAllocatedBytesForCurrentThread( ) - before;
        var milliseconds = Stopwatch.GetElapsedTime( start ).TotalMilliseconds;
        output.WriteLine( $"{edit}: {milliseconds / count:F3} ms and {bytes / count} bytes per edit over {count} edits" );
    }
}

file static class LocalNames
{
    internal const string FilenameTemplate = "filenameTemplate";

    internal const string PositionX = "positionX";

    internal const string PositionY = "positionY";

    internal const string ActivationSignal = "activationSignal";

    internal const string Format = "format";

    internal const string Typed = "x";

    internal const string UndoLimit = "undoLimit";

    internal const int EditedUndoLimit = 300;

    internal const int FrameSteps = 10;

    internal const int Keystrokes = 20;

    internal const int SliderSteps = 50;
}
