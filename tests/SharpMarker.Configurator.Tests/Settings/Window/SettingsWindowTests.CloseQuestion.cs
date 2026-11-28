using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed partial class SettingsWindowTests
{
    /// <summary>
    /// The close question asks whether to save what is unsaved. Discarding the edits from a save's conflict notice while it shows leaves
    /// nothing unsaved, so the question goes, rather than asking to save nothing.
    /// </summary>
    [AvaloniaFact]
    public async Task DiscardingFromAConflictWhileTheCloseQuestionShowsTakesTheQuestionBack( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-next-close-question-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var document = new ConfigurationDocument( new( paths ) );
            await document.LoadAsync( );
            document.Update( config => config with { Drawing = config.Drawing with { DefaultThickness = 18 } } );
            Assert.True( new ConfigurationStore( paths ).Save( new AppConfig( ) with { Drawing = new DrawingConfig( ) with { DefaultThickness = 12 } } )
                .Success );

            Assert.False( await document.SaveAsync( ) );

            var window = new EditorWindow( document, text: ConfiguratorText.English );
            window.Show( );
            window.Close( );
            Assert.Contains( NoticeAndSaveBarButtons( window ), button => Equals( button.Content, "Save and close" ) );

            // The discard reads the file off the UI thread, and the save bar's actions wait until that read has finished.
            var reload = AboutWindowTests.Find<Button>( window, EditorNames.Reload );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, EditorNames.Conflict + EditorNames.DiscardSuffix ) );
            Assert.False( reload.IsEnabled );
            await Until( ( ) => reload.IsEnabled );

            Assert.False( document.Dirty );
            Assert.DoesNotContain( NoticeAndSaveBarButtons( window ), button => Equals( button.Content, "Save and close" ) );
            Assert.DoesNotContain( NoticeAndSaveBarButtons( window ), button => Equals( button.Content, "Discard and close" ) );

            window.Close( );
            Assert.False( window.IsVisible );
        }
        finally
        {
            root.Delete( true );
        }
    }
}
