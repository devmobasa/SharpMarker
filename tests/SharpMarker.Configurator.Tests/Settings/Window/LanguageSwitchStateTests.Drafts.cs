using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>Which raw drafts a language change keeps: a Save keeps every one, a Reload or Discard keeps none.</summary>
public sealed partial class LanguageSwitchStateTests
{
    private const string Thickness = "drawing_defaultThickness";

    private const string UndoLimit = "drawing_undoLimit";

    /// <summary>The draft survives whether or not the colour box still has the focus from typing when Save is pressed.</summary>
    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task ASwitchKeepsInvalidNumberAndCompositeFieldDrafts( bool focused )
    {
        await Run( "drawing", async host =>
        {
            // The page's own refresh runs first, as it would before anyone types.
            await AboutWindowTests.Settle( );
            host.Find<NumericUpDown>( Thickness ).Text = "invalid";
            SettingsWindowTests.Type( host.Find<ColorField>( "drawing_dragTools.left.dragColor" ).HexBox, "not a colour" );
            if ( focused )
            {
                var field = host.Find<ColorField>( "drawing_dragTools.left.dragColor" );
                field.Popup.ShowAt( field );
                Assert.True( field.HexBox.Focus( ) );
            }

            Assert.True( DataValidationErrors.GetHasErrors( host.Find<ColorField>( "drawing_dragTools.left.dragColor" ).HexBox ) );
            var thickness = host.Document.Config.Drawing.DefaultThickness;

            await Switch( host );

            Assert.Equal( "invalid", host.Find<NumericUpDown>( Thickness ).Text );
            var color = host.Find<ColorField>( "drawing_dragTools.left.dragColor" ).HexBox;
            Assert.Equal( "not a colour", color.Text );
            Assert.True( DataValidationErrors.GetHasErrors( color ) );
            Assert.Equal( thickness, host.Document.Config.Drawing.DefaultThickness );
            Assert.False( host.Document.Dirty );
        } );
    }

    /// <summary>A whole-number box refuses these texts, so each is a raw draft although a box with fractions would read it as a number.</summary>
    [AvaloniaTheory]
    [InlineData( "30.6" )]
    [InlineData( "1,000" )]
    public async Task ASwitchKeepsATextThatAWholeNumberBoxRefuses( string typed )
    {
        await Run( SettingsCatalogNames.Drawing, async host =>
        {
            await AboutWindowTests.Settle( );
            host.Find<NumericUpDown>( UndoLimit ).Text = typed;

            await Switch( host );

            Assert.Equal( (typed, 200), (host.Find<NumericUpDown>( UndoLimit ).Text, host.Document.Config.Drawing.UndoLimit) );
            Assert.False( host.Document.Dirty );
        } );
    }

    [AvaloniaTheory]
    [InlineData( ConfiguratorSections.Session, false )]
    [InlineData( ConfiguratorSections.Session, true )]
    [InlineData( UiLanguageNames.Section, false )]
    public async Task AReloadOrDiscardThatChangesTheLanguageShowsTheDocumentsWithoutReplayingDrafts( string section, bool discard )
    {
        await Run( section, async host =>
        {
            await AboutWindowTests.Settle( );
            var external = host.Document.Config with
            {
                Ui = new UiConfig { Language = UiLanguageNames.SimplifiedChinese },
                Session = host.Document.Config.Session with { Path = "/tmp/reloaded-sessions" }
            };

            if ( discard )
            {
                host.Type( "session_path", "/tmp/typed-sessions" );
                Assert.True( host.Document.Dirty );
            }

            Assert.True( new ConfigurationStore( host.Paths ).Save( external ).Success );
            var action = host.Find<Button>( discard ? EditorNames.Discard : EditorNames.Reload );
            Assert.True( action.Focus( ) );

            AboutWindowTests.Click( action );
            await host.UntilIdleAsync( ( ) => host.Window.Title == "[!! Wayscriber · Settings !!]" );

            if ( !discard )
            {
                Assert.Equal( action.Name, SettingsSearchWindowTests.Focused( host.Window ) );
            }

            if ( section != ConfiguratorSections.Session )
            {
                EditorTests.SelectSection( host.Window, ConfiguratorSections.Session );
            }

            Assert.Equal( "/tmp/reloaded-sessions", host.Find<TextBox>( "session_path" ).Text );
            Assert.Equal( "/tmp/reloaded-sessions", host.Document.Config.Session.Path );
            Assert.False( host.Document.Dirty );
        } );
    }
}
