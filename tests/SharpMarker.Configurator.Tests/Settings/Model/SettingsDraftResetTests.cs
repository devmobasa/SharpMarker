using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>Document rebuilds close unapplied editors while retaining the base navigation contract.</summary>
public sealed class SettingsDraftResetTests
{
    private const string SavedChord = "Ctrl+Shift+Alt+8";

    private const string InvalidChord = "Nonsense";

    private const string InvalidId = "";

    private const string ResetAll = "reset-all";

    private const string ResetPage = "reset-page";

    [AvaloniaTheory]
    [InlineData( EditorNames.Discard )]
    [InlineData( EditorNames.Reload )]
    [InlineData( ResetAll )]
    [InlineData( ResetPage )]
    public async Task DocumentRebuildClosesKeybindingTextAndKeepsOnlyItsSearch( string action )
    {
        await PresetsTestHost.Run( async host =>
        {
            host.Click( KeybindingNames.Of( KeybindingNames.EditText, CommandIds.ToolPen ) );
            host.Type( KeybindingNames.Of( KeybindingNames.TextEditor, CommandIds.ToolPen ), SavedChord );
            host.Click( KeybindingNames.Of( KeybindingNames.TextApply, CommandIds.ToolPen ) );
            host.Click( EditorNames.Save );
            await host.UntilIdleAsync( ( ) => !host.Document.Dirty );
            host.Type( KeybindingNames.Search, "pen" );
            host.Click( KeybindingNames.Filter( KeybindingFilter.Modified ) );
            host.Click( KeybindingNames.Of( KeybindingNames.EditText, CommandIds.ToolPen ) );
            var name = KeybindingNames.Of( KeybindingNames.TextEditor, CommandIds.ToolPen );
            host.Type( name, InvalidChord );
            Assert.False( host.Find<Button>( KeybindingNames.Of( KeybindingNames.TextApply, CommandIds.ToolPen ) ).IsEnabled );

            await Rebuild( host, action, name );

            Assert.False( host.Exists( name ) );
            Assert.Equal( "pen", host.Find<TextBox>( KeybindingNames.Search ).Text );
            var filter = action == ResetPage ? KeybindingFilter.Modified : KeybindingFilter.All;
            Assert.True( host.Find<ToggleButton>( KeybindingNames.Filter( filter ) ).IsChecked );
            Assert.Equal( "keybindings", (( ListBoxItem ) EditorTests.Sections( host.Window ).SelectedItem!).Tag );
            if ( action is not (ResetAll or ResetPage) )
            {
                Assert.Equal( [SavedChord], host.Document.Config.Keybindings[new CommandId( CommandIds.ToolPen )] );
                Assert.False( host.Document.Dirty );
            }
        }, section: ConfiguratorSections.Keybindings );
    }

    [AvaloniaTheory]
    [InlineData( ConfiguratorSections.Boards, EditorNames.Discard )]
    [InlineData( ConfiguratorSections.Boards, EditorNames.Reload )]
    [InlineData( ConfiguratorSections.Boards, ResetAll )]
    [InlineData( "renderProfiles", EditorNames.Discard )]
    [InlineData( "renderProfiles", EditorNames.Reload )]
    [InlineData( "renderProfiles", ResetAll )]
    public async Task DocumentRebuildClosesBoardAndProfileDrafts( string section, string action )
    {
        await PresetsTestHost.Run( async host =>
        {
            var board = section == ConfiguratorSections.Boards;
            host.Click( board ? BoardsNames.AddTemplate : RenderProfileFields.Add );
            host.Click( EditorNames.Save );
            await host.UntilIdleAsync( ( ) => !host.Document.Dirty );
            var name = board ? BoardsNames.Template( 0, BoardsNames.Id ) : "profile_0_id";
            var saved = host.Find<TextBox>( name ).Text;
            host.Type( name, InvalidId );
            Assert.Equal( InvalidId, host.Find<TextBox>( name ).Text );
            Assert.False( host.Document.Dirty );

            await Rebuild( host, action, name );

            if ( action == ResetAll )
            {
                Assert.False( host.Exists( name ) );
            }
            else
            {
                Assert.Equal( saved, host.Find<TextBox>( name ).Text );
                Assert.False( host.Document.Dirty );
            }

            Assert.Equal( section, (( ListBoxItem ) EditorTests.Sections( host.Window ).SelectedItem!).Tag );
        }, section: section );
    }

    [AvaloniaFact]
    public async Task BoardPageResetKeepsTemplateDraftsAsOnTheBase( )
    {
        await PresetsTestHost.Run( async host =>
        {
            host.Click( BoardsNames.AddTemplate );
            host.Type( BoardsNames.Template( 0, BoardsNames.Id ), InvalidId );
            host.Find<NumericUpDown>( FieldNames.Of( ConfiguratorSections.Boards, BoardKeys.MaxCount ) ).Value = 30;
            var reset = EditorNames.ResetPage( ConfiguratorSections.Boards );
            host.Click( reset );
            host.Click( reset + ResetPrompt.ConfirmSuffix );

            Assert.Equal( InvalidId, host.Find<TextBox>( BoardsNames.Template( 0, BoardsNames.Id ) ).Text );
            Assert.Equal( new BoardsConfig( ).MaxCount, host.Document.Config.Boards.MaxCount );
            await Task.CompletedTask;
        }, section: ConfiguratorSections.Boards );
    }

    private static async Task Rebuild( PresetsTestHost host, string action, string field )
    {
        var previous = host.Find<Control>( field );
        if ( action == ResetPage )
        {
            host.Click( KeybindingNames.ResetShown );
            host.Click( KeybindingNames.ResetConfirm );

            return;
        }

        if ( action == ResetAll )
        {
            host.Click( EditorNames.ResetAll );
            host.Click( EditorNames.ResetAll + ResetPrompt.ConfirmSuffix );
        }
        else
        {
            if ( action == EditorNames.Discard )
            {
                host.Document.Update( config => config with { Drawing = config.Drawing with { DefaultThickness = 12 } } );
            }

            host.Click( action );

            if ( action == EditorNames.Discard && host.Showing( EditorNames.Discard + ConfirmAction.ConfirmSuffix ) )
            {
                host.Click( EditorNames.Discard + ConfirmAction.ConfirmSuffix );
            }
        }

        await host.UntilIdleAsync( ( ) => !host.Exists( field ) || !ReferenceEquals( previous, host.Find<Control>( field ) ) );
    }
}
