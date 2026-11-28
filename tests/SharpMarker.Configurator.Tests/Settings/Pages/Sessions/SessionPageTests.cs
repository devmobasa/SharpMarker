using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>The Session page in three cards, saving, restoring and files, with the autosave note below saving.</summary>
public sealed class SessionPageTests
{
    private static string Card( string group ) => StructureNames.CardPrefix + SettingNames.Session + NameParts.Separator + group;

    [AvaloniaFact]
    public async Task SavingRestoringAndFilesAreCardsOfTheirOwn( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            EditorTests.SelectSection( window, SettingNames.Session );

            var saving = AboutWindowTests.Find<Control>( window, Card( StructureNames.Saving ) );
            Assert.True( saving.IsVisualAncestorOf( AboutWindowTests.Find<Control>( window, FieldNames.Of( SettingNames.Session, "autosaveIdleMs" ) ) ) );
            Assert.True( AboutWindowTests
                .Find<Control>( window, Card( StructureNames.Restoring ) )
                .IsVisualAncestorOf( AboutWindowTests.Find<Control>( window, FieldNames.Of( SettingNames.Session, "restoreToolState" ) ) ) );

            Assert.True( AboutWindowTests
                .Find<Control>( window, Card( StructureNames.SessionFiles ) )
                .IsVisualAncestorOf( AboutWindowTests.Find<Control>( window, FieldNames.Of( SettingNames.Session, "compress" ) ) ) );

            var note = window
                .GetVisualDescendants( )
                .OfType<TextBlock>( )
                .Single( block => block.Text == ConfiguratorText.English.Editor.AutosaveNote );

            Assert.True( note.IsEffectivelyVisible );
            Assert.Same( saving.GetVisualParent( ), note.GetVisualParent( ) );

            await Task.CompletedTask;
        } );
    }

    /// <summary>
    /// Autosave's timings do nothing while drawings are not saved, so their rows dim with Save off. Save undo history does not: Save As and
    /// copying or moving a saved session write history by it either way.
    /// </summary>
    [AvaloniaFact]
    public async Task AutosavesRowsDimWhileSaveIsOff( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            EditorTests.SelectSection( window, SettingNames.Session );
            var idle = Row( window, "autosaveIdleMs" );
            var retry = Row( window, "autosaveFailureBackoffMs" );
            Assert.Equal( (1.0, 1.0), (idle.Opacity, retry.Opacity) );

            AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( SettingNames.Session, "save" ) ).IsChecked = false;

            Assert.Equal( (StructureNames.InactiveOpacity, StructureNames.InactiveOpacity), (idle.Opacity, retry.Opacity) );
            Assert.Null( SettingsCatalog.Structure( SettingNames.Session, "persistHistory" ).Requires );

            await Task.CompletedTask;
        } );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task SessionLimitsSaveExplicitValuesAndCanReturnToFollowingTheRuntimeUndoLimit( bool chinese )
    {
        var text = chinese ? SimplifiedChineseEditorTests.Text( ) : ConfiguratorText.English;
        await SettingsWindowTests.WithText( text, async ( window, document, paths ) =>
        {
            EditorTests.SelectSection( window, SettingNames.Session );
            var shapes = AboutWindowTests.Find<NumericUpDown>( window, FieldNames.Of( SettingNames.Session, "maxShapesPerPage" ) );
            var name = FieldNames.Of( SettingNames.Session, "maxPersistedUndoDepth" );
            var depth = AboutWindowTests.Find<NumericUpDown>( window, name );
            var follow = AboutWindowTests.Find<CheckBox>( window, name + "_runtime" );
            Assert.Equal( 10000, shapes.Value );
            Assert.True( follow.IsChecked );
            Assert.False( depth.IsEnabled );
            Assert.Equal( chinese ? "使用运行时撤销上限" : "Use runtime undo limit", follow.Content );

            shapes.Value = 12;
            follow.IsChecked = false;
            depth.Value = 20;
            Assert.Equal( 20, document.Config.Session.MaxPersistedUndoDepth );
            Assert.True( await document.SaveAsync( ) );
            var saved = new ConfigurationStore( paths ).Load( ).Config;
            Assert.Equal( 12, saved.Session.MaxShapesPerPage );
            Assert.Equal( 20, saved.Session.MaxPersistedUndoDepth );

            follow.IsChecked = true;
            Assert.True( await document.SaveAsync( ) );
            Assert.Null( new ConfigurationStore( paths ).Load( ).Config.Session.MaxPersistedUndoDepth );
        } );
    }

    /// <summary>The row of a dependent setting: the border around its control and its prerequisite note.</summary>
    private static Border Row( Window window, string key ) => AboutWindowTests
        .Find<Control>( window, FieldNames.Of( SettingNames.Session, key ) )
        .GetVisualAncestors( )
        .OfType<Border>( )
        .First( row => row
            .GetVisualDescendants( )
            .OfType<TextBlock>( )
            .Any( block => block.Name == FieldNames.Of( SettingNames.Session, key ) + StructureNames.NoteSuffix ) );
}
