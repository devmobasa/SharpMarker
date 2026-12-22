using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using SharpMarker.Config;
using static SharpMarker.Configurator.Tests.KeybindingEditorTests;

namespace SharpMarker.Configurator.Tests;

/// <summary>The Keybindings toolbar's filters, shortcut search and reset actions, and the row's own buttons.</summary>
public sealed partial class KeybindingsPageTests
{
    private static AppConfig Modified( ) => With( (Pen, [Fresh]), (ShapePen, ["Ctrl+Shift+Alt+8"]) );

    private static string RowOf( CommandId id ) => KeybindingNames.Of( KeybindingNames.Row, id );

    [AvaloniaFact]
    public async Task TheFiltersListTheirRowsAndShowTheirCounts( )
    {
        await Run( async host =>
        {
            Assert.Equal( CommandSpecifications.All.Count( command => command.Bindable ), host.VisibleRows( ).Length );

            host.Click( KeybindingNames.Filter( KeybindingFilter.Modified ) );
            Assert.Equal( [RowOf( Pen ), RowOf( ShapePen )], host.VisibleRows( ) );
            Assert.True( host.Find<ToggleButton>( KeybindingNames.Filter( KeybindingFilter.Modified ) ).IsChecked );
            Assert.False( host.Find<ToggleButton>( KeybindingNames.Filter( KeybindingFilter.All ) ).IsChecked );
            Assert.Equal( "Modified, 2", AutomationProperties.GetName( host.Find<ToggleButton>( KeybindingNames.Filter( KeybindingFilter.Modified ) ) ) );

            host.Click( KeybindingNames.Filter( KeybindingFilter.Unbound ) );
            Assert.All( host.VisibleRows( ), name => Assert.DoesNotContain( KeybindingNames.Suffix( new CommandId( CommandIds.ToolPen ) ), name,
                StringComparison.Ordinal ) );
            Assert.Contains( RowOf( NoDefault ), host.VisibleRows( ) );

            host.Click( KeybindingNames.Filter( KeybindingFilter.Conflicts ) );
            Assert.Empty( host.VisibleRows( ) );
            Assert.Equal( "No keybinding conflicts.", host.Find<TextBlock>( KeybindingNames.SearchEmpty ).Text );

            host.Click( KeybindingNames.Filter( KeybindingFilter.All ) );
            Assert.Equal( CommandSpecifications.All.Count( command => command.Bindable ), host.VisibleRows( ).Length );
            await Task.CompletedTask;
        }, Modified( ) );
    }

    [AvaloniaFact]
    public async Task TheConflictsFilterOffersKeepItHereThatResolvesTheFileConflict( )
    {
        await Run( async host =>
        {
            host.Click( KeybindingNames.Filter( KeybindingFilter.Conflicts ) );
            Assert.Equal( [RowOf( Palette ), RowOf( Pen )], host.VisibleRows( ) );
            Assert.True( host.Shows( KeybindingNames.Of( KeybindingNames.Keep, CommandIds.ToolPen ) ) );
            Assert.True( host.Shows( KeybindingNames.Of( KeybindingNames.Conflict, CommandIds.ToolPen ) ) );
            Assert.Equal( "Conflicts, 2", AutomationProperties.GetName( host.Find<ToggleButton>( KeybindingNames.Filter( KeybindingFilter.Conflicts ) ) ) );

            host.Click( KeybindingNames.Of( KeybindingNames.Keep, CommandIds.ToolPen ) );

            Assert.Equal( ["Ctrl+K"], host.Chords( Pen ) );
            Assert.Equal( ["Ctrl+Shift+P"], host.Chords( Palette ) );
            Assert.Empty( host.VisibleRows( ) );
            Assert.Empty( BindingValidation.Diagnose( host.Config ).Where( issue => issue.Kind == BindingIssueKind.Collision ) );
            await Task.CompletedTask;
        }, With( (Pen, ["Ctrl+K"]) ) );
    }

    [AvaloniaFact]
    public async Task SearchComposesWithTheFilter( )
    {
        await Run( async host =>
        {
            host.Click( KeybindingNames.Filter( KeybindingFilter.Modified ) );
            SettingsWindowTests.Type( host.Find<TextBox>( KeybindingNames.Search ), "shape" );

            Assert.Equal( [RowOf( ShapePen )], host.VisibleRows( ) );
            Assert.Equal( "shape", host.Page.SearchText );
            await Task.CompletedTask;
        }, Modified( ) );
    }

    [AvaloniaFact]
    public async Task FindByShortcutFiltersToTheCommandsBoundToExactlyThatChordAndShowsItAsAToken( )
    {
        await Run( async host =>
        {
            host.Click( KeybindingNames.Find );
            Assert.Equal( "Press keys… Esc cancels", host.Find<TextBlock>( KeybindingNames.FindPrompt ).Text );

            host.Press( Key.K, RawInputModifiers.Control, PhysicalKey.K );

            Assert.Equal( [RowOf( Palette )], host.VisibleRows( ) );
            Assert.True( host.Shows( KeybindingNames.FindToken ) );
            Assert.False( host.Shows( KeybindingNames.FindPrompt ) );

            host.Click( KeybindingNames.FindClear );

            Assert.False( host.Shows( KeybindingNames.FindToken ) );
            Assert.Equal( CommandSpecifications.All.Count( command => command.Bindable ), host.VisibleRows( ).Length );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task FindByShortcutReportsWhenNoCommandUsesTheChordAndEscapeCancels( )
    {
        await Run( async host =>
        {
            host.Click( KeybindingNames.Find );
            host.Press( Key.D7, CtrlShiftAlt, PhysicalKey.Digit7 );

            Assert.Empty( host.VisibleRows( ) );
            Assert.Equal( "No command uses Ctrl+Shift+Alt+7.", host.Find<TextBlock>( KeybindingNames.SearchEmpty ).Text );

            host.Click( KeybindingNames.FindClear );
            host.Click( KeybindingNames.Find );
            host.Press( Key.Escape, RawInputModifiers.None, PhysicalKey.Escape );

            Assert.False( host.Shows( KeybindingNames.FindPrompt ) );
            Assert.False( host.Shows( KeybindingNames.FindToken ) );
            Assert.False( host.Document.Dirty );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task ResetShownAsksFirstThenResetsOnlyTheRowsShown( )
    {
        await Run( async host =>
        {
            host.Click( KeybindingNames.Filter( KeybindingFilter.Modified ) );
            SettingsWindowTests.Type( host.Find<TextBox>( KeybindingNames.Search ), "shape" );
            Assert.Equal( "Reset shown (1)", host.Find<Button>( KeybindingNames.ResetShown ).Content );

            host.Click( KeybindingNames.ResetShown );

            Assert.Equal( "Reset 1 shortcut?", host.Find<TextBlock>( KeybindingNames.ResetQuestion ).Text );
            Assert.False( host.Shows( KeybindingNames.ResetShown ) );
            Assert.Equal( 2, host.Config.Keybindings.Count );

            host.Click( KeybindingNames.ResetConfirm );

            Assert.Equal( [Pen], host.Config.Keybindings.Keys );
            Assert.False( host.Shows( KeybindingNames.ResetQuestion ) );
            Assert.True( host.Shows( KeybindingNames.ResetShown ) );
            await Task.CompletedTask;
        }, Modified( ) );
    }

    [AvaloniaFact]
    public async Task CancelEscapeOrAnEditWithdrawsTheResetQuestion( )
    {
        await Run( async host =>
        {
            host.Click( KeybindingNames.ResetAll );
            Assert.Equal( "Reset 2 shortcuts?", host.Find<TextBlock>( KeybindingNames.ResetQuestion ).Text );
            host.Click( KeybindingNames.ResetCancel );
            Assert.False( host.Shows( KeybindingNames.ResetQuestion ) );
            Assert.Equal( 2, host.Config.Keybindings.Count );

            host.Click( KeybindingNames.ResetAll );
            host.Press( Key.Escape, RawInputModifiers.None, PhysicalKey.Escape );
            Assert.False( host.Shows( KeybindingNames.ResetQuestion ) );
            Assert.Equal( 2, host.Config.Keybindings.Count );

            host.Click( KeybindingNames.ResetAll );
            host.Click( KeybindingNames.Of( KeybindingNames.Reset, CommandIds.ToolPen ) );
            Assert.False( host.Shows( KeybindingNames.ResetQuestion ) );
            await Task.CompletedTask;
        }, Modified( ) );
    }

    [AvaloniaFact]
    public async Task ResetAllKeybindingsAsksThenClearsEveryEntry( )
    {
        await Run( async host =>
        {
            host.Click( KeybindingNames.ResetAll );
            host.Click( KeybindingNames.ResetConfirm );

            Assert.Empty( host.Config.Keybindings );
            Assert.Empty( host.Config.KeybindingOrder );
            Assert.False( KeybindingMenuTestActions.ResetAllItem( host.Window ).IsEnabled );
            Assert.Equal( 1, host.Changes );
            await Task.CompletedTask;
        }, Modified( ) );
    }

    [AvaloniaFact]
    public async Task ARowResetsToItsDefaultAndItsButtonIsDisabledThere( )
    {
        await Run( async host =>
        {
            Assert.True( host.Find<Button>( KeybindingNames.Of( KeybindingNames.Reset, CommandIds.ToolPen ) ).IsEnabled );
            Assert.False( host.Find<Button>( KeybindingNames.Of( KeybindingNames.Reset, CommandIds.ToolShapePen ) ).IsEnabled );
            Assert.Equal( "Reset to default: F", ToolTip.GetTip( host.Find<Button>( KeybindingNames.Of( KeybindingNames.Reset, CommandIds.ToolPen ) ) ) );

            host.Click( KeybindingNames.Of( KeybindingNames.Reset, CommandIds.ToolPen ) );

            Assert.DoesNotContain( Pen, host.Config.Keybindings.Keys );
            Assert.False( host.Find<Button>( KeybindingNames.Of( KeybindingNames.Reset, CommandIds.ToolPen ) ).IsEnabled );
            Assert.False( host.Shows( KeybindingNames.Of( KeybindingNames.Modified, CommandIds.ToolPen ) ) );
            await Task.CompletedTask;
        }, With( (Pen, [Fresh]) ) );
    }

    [AvaloniaFact]
    public async Task ARowWithoutDefaultsSaysDefaultNoneWhenModified( )
    {
        await Run( async host =>
        {
            Assert.Equal( "Default: none", host.Find<TextBlock>( KeybindingNames.Of( KeybindingNames.Default,
                CommandIds.AppOpenConfiguratorKeybindings ) ).Text );
            Assert.Equal( "Default: Ctrl+K / Ctrl+Shift+P",
                host.Find<TextBlock>( KeybindingNames.Of( KeybindingNames.Default, CommandIds.InputOpenCommandPalette ) ).Text );
            await Task.CompletedTask;
        }, With( (NoDefault, [Fresh]), (Palette, ["Ctrl+Shift+Alt+6"]) ) );
    }

    [AvaloniaFact]
    public async Task RemovingTheLastChipLeavesTheCommandUnboundWithAnExplicitEmptyList( )
    {
        await Run( async host =>
        {
            host.Click( KeybindingNames.Of( KeybindingNames.RemoveChip, CommandIds.ToolPen, 0 ) );

            Assert.Empty( host.Chords( Pen ) );
            Assert.True( host.Shows( KeybindingNames.Of( KeybindingNames.Unbound, CommandIds.ToolPen ) ) );
            Assert.True( host.Shows( KeybindingNames.Of( KeybindingNames.Modified, CommandIds.ToolPen ) ) );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task DeleteOnAFocusedChipRemovesIt( )
    {
        await Run( async host =>
        {
            host.Find<Button>( KeybindingNames.Of( KeybindingNames.Chip, CommandIds.ToolPen, 1 ) ).Focus( NavigationMethod.Tab );

            host.Press( Key.Delete, RawInputModifiers.None, PhysicalKey.Delete );

            Assert.Equal( ["Ctrl+Shift+Alt+1"], host.Chords( Pen ) );
            var focused = TopLevel.GetTopLevel( host.Window )!.FocusManager!.GetFocusedElement( ) as Visual;
            Assert.True( host.Find<Border>( KeybindingNames.Of( KeybindingNames.Row, CommandIds.ToolPen ) ).IsVisualAncestorOf( focused ) );
            await Task.CompletedTask;
        }, With( (Pen, ["Ctrl+Shift+Alt+1", "Ctrl+Shift+Alt+2"]) ) );
    }

    [AvaloniaFact]
    public async Task EnterOnThePlusButtonStartsRecordingAndItsRepeatIsNotTaken( )
    {
        await Run( async host =>
        {
            host.Find<Button>( KeybindingNames.Of( KeybindingNames.Add, CommandIds.ToolPen ) ).Focus( NavigationMethod.Tab );

            host.Press( Key.Enter, RawInputModifiers.None, PhysicalKey.Enter );
            Assert.True( host.Shows( KeybindingNames.Of( KeybindingNames.Recorder, CommandIds.ToolPen ) ) );

            host.Press( Key.Enter, RawInputModifiers.None, PhysicalKey.Enter );
            Assert.True( host.Shows( KeybindingNames.Of( KeybindingNames.Recorder, CommandIds.ToolPen ) ) );
            Assert.False( host.Document.Dirty );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task ChipsAndButtonsHaveAccessibleNamesAndTabInRowOrder( )
    {
        await Run( async host =>
        {
            Assert.Equal( "Ctrl+Shift+Alt+1, shortcut for Pen tool",
                AutomationProperties.GetName( host.Find<Button>( KeybindingNames.Of( KeybindingNames.Chip, CommandIds.ToolPen, 0 ) ) ) );
            Assert.Equal( "Remove Ctrl+Shift+Alt+1, shortcut for Pen tool",
                AutomationProperties.GetName( host.Find<Button>( KeybindingNames.Of( KeybindingNames.RemoveChip,
                CommandIds.ToolPen, 0 ) ) ) );
            Assert.Equal( "Add a shortcut for Pen tool",
                AutomationProperties.GetName( host.Find<Button>( KeybindingNames.Of( KeybindingNames.Add, CommandIds.ToolPen ) ) ) );
            Assert.Equal( "Edit in Drawing · Pen tool",
                AutomationProperties.GetName( host.Find<Button>( KeybindingNames.Of( DragKeybindingNames.EditDrags, CommandIds.ToolPen ) ) ) );

            var order = host
                .Find<Border>( KeybindingNames.Of( KeybindingNames.Row, CommandIds.ToolPen ) )
                .GetVisualDescendants( )
                .OfType<Button>( )
                .Where( button => button is { IsTabStop: true, IsEffectivelyVisible: true, IsEffectivelyEnabled: true } )
                .Select( button => button.Name )
                .ToArray( );

            Assert.Equal( new string?[]
            {
                KeybindingNames.Of( KeybindingNames.Chip, CommandIds.ToolPen, 0 ),
                KeybindingNames.Of( KeybindingNames.RemoveChip, CommandIds.ToolPen, 0 ),
                KeybindingNames.Of( KeybindingNames.Chip, CommandIds.ToolPen, 1 ),
                KeybindingNames.Of( KeybindingNames.RemoveChip, CommandIds.ToolPen, 1 ),
                KeybindingNames.Of( KeybindingNames.Add, CommandIds.ToolPen ),
                KeybindingNames.Of( KeybindingNames.Reset, CommandIds.ToolPen ),
                KeybindingNames.Of( KeybindingNames.EditText, CommandIds.ToolPen ),
                KeybindingNames.Of( DragKeybindingNames.EditDrags, CommandIds.ToolPen )
            }, order );
            await Task.CompletedTask;
        }, With( (Pen, ["Ctrl+Shift+Alt+1", "Ctrl+Shift+Alt+2"]) ) );
    }

    [AvaloniaFact]
    public async Task EditAsTextAppliesCommaSeparatedChordsIncludingABareEscape( )
    {
        await Run( async host =>
        {
            host.Click( KeybindingNames.Of( KeybindingNames.EditText, CommandIds.ToolPen ) );
            Assert.Equal( "F", host.Find<TextBox>( KeybindingNames.Of( KeybindingNames.TextEditor, CommandIds.ToolPen ) ).Text );

            SettingsWindowTests.Type( host.Find<TextBox>( KeybindingNames.Of( KeybindingNames.TextEditor, CommandIds.ToolPen ) ),
                "Ctrl+Alt+Shift+5, Alt+Escape" );

            Assert.True( host.Find<Button>( KeybindingNames.Of( KeybindingNames.TextApply, CommandIds.ToolPen ) ).IsEnabled );
            host.Click( KeybindingNames.Of( KeybindingNames.TextApply, CommandIds.ToolPen ) );

            Assert.Equal( ["Ctrl+Shift+Alt+5", "Alt+Escape"], host.Chords( Pen ) );
            Assert.False( host.Shows( KeybindingNames.Of( KeybindingNames.TextEditor, CommandIds.ToolPen ) ) );

            host.Click( KeybindingNames.Of( KeybindingNames.EditText, CommandIds.AppExit ) );
            Assert.Equal( "Escape, Ctrl+Q", host.Find<TextBox>( KeybindingNames.Of( KeybindingNames.TextEditor, CommandIds.AppExit ) ).Text );

            SettingsWindowTests.Type( host.Find<TextBox>( KeybindingNames.Of( KeybindingNames.TextEditor, CommandIds.AppExit ) ), "Escape" );
            host.Click( KeybindingNames.Of( KeybindingNames.TextApply, CommandIds.AppExit ) );

            Assert.Equal( ["Escape"], host.Chords( new CommandId( CommandIds.AppExit ) ) );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task EditAsTextShowsParseErrorsLiveAndCancelLeavesTheRowAlone( )
    {
        await Run( async host =>
        {
            host.Click( KeybindingNames.Of( KeybindingNames.EditText, CommandIds.ToolPen ) );

            SettingsWindowTests.Type( host.Find<TextBox>( KeybindingNames.Of( KeybindingNames.TextEditor, CommandIds.ToolPen ) ), "F, Ctrl+Nonsense" );

            Assert.False( host.Find<Button>( KeybindingNames.Of( KeybindingNames.TextApply, CommandIds.ToolPen ) ).IsEnabled );
            Assert.StartsWith( "Ctrl+Nonsense: ", host.Find<TextBlock>( KeybindingNames.Of( KeybindingNames.TextError, CommandIds.ToolPen ) ).Text,
                StringComparison.Ordinal );
            Assert.True( host.Find<TextBlock>( KeybindingNames.Of( KeybindingNames.TextError, CommandIds.ToolPen ) ).IsEffectivelyVisible );

            host.Click( KeybindingNames.Of( KeybindingNames.TextCancel, CommandIds.ToolPen ) );

            Assert.False( host.Shows( KeybindingNames.Of( KeybindingNames.TextEditor, CommandIds.ToolPen ) ) );
            Assert.False( host.Document.Dirty );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task EditAsTextRaisesTheSameConflictPanel( )
    {
        await Run( async host =>
        {
            host.Click( KeybindingNames.Of( KeybindingNames.EditText, CommandIds.ToolPen ) );
            SettingsWindowTests.Type( host.Find<TextBox>( KeybindingNames.Of( KeybindingNames.TextEditor, CommandIds.ToolPen ) ), "Ctrl+K" );
            host.Click( KeybindingNames.Of( KeybindingNames.TextApply, CommandIds.ToolPen ) );

            Assert.True( host.Shows( KeybindingNames.Of( KeybindingNames.ConflictPanel, CommandIds.ToolPen ) ) );
            Assert.False( host.Shows( KeybindingNames.Of( KeybindingNames.ConflictSwap, CommandIds.ToolPen ) ) );
            Assert.False( host.Document.Dirty );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task ShowIssuesMarksTheRowsOfACollisionAndAnInvalidBinding( )
    {
        await Run( async host =>
        {
            foreach ( var command in new[] { CommandIds.ToolPen, CommandIds.InputOpenCommandPalette } )
            {
                Assert.True( host.Shows( KeybindingNames.Of( KeybindingNames.Conflict, command ) ) );
            }

            Assert.True( host.Shows( KeybindingNames.Of( KeybindingNames.Invalid, CommandIds.ToolShapePen ) ) );
            Assert.False( host.Shows( KeybindingNames.Of( KeybindingNames.Conflict, CommandIds.ToolShapePen ) ) );
            var warning = Assert.Single( BindingValidation.Issues( host.Config ), issue => issue.StartsWith( "Ctrl+K:", StringComparison.Ordinal ) );
            Assert.Equal( warning, ToolTip.GetTip( host.Find<Border>( KeybindingNames.Of( KeybindingNames.Conflict, CommandIds.ToolPen ) ) ) );
            await Task.CompletedTask;
        }, With( (Pen, ["Ctrl+K"]), (ShapePen, ["Ctrl+Nonsense"]) ) );
    }

    [AvaloniaFact]
    public async Task RevealClearsFiltersScrollsToTheRowFocusesAndSpotlightsIt( )
    {
        await Run( async host =>
        {
            var clock = ManualSpotlightClock.Attach( host.Window );
            var last = CommandSpecifications.All.Last( command => command.Bindable );
            host.Click( KeybindingNames.Filter( KeybindingFilter.Unbound ) );
            SettingsWindowTests.Type( host.Find<TextBox>( KeybindingNames.Search ), "zzz" );
            Assert.Empty( host.VisibleRows( ) );

            host.Page.Reveal( last.Id );
            await AboutWindowTests.Settle( );

            Assert.Equal( string.Empty, host.Page.SearchText );
            Assert.True( host.Find<ToggleButton>( KeybindingNames.Filter( KeybindingFilter.All ) ).IsChecked );
            Assert.Equal( CommandSpecifications.All.Count( command => command.Bindable ), host.VisibleRows( ).Length );
            Assert.Equal( last.Id, host.Page.Highlighted );
            var scroll = host.Window.GetVisualDescendants( ).OfType<ScrollViewer>( ).First( );
            Assert.True( scroll.Offset.Y > 0 );
            var focused = TopLevel.GetTopLevel( host.Window )!.FocusManager!.GetFocusedElement( ) as Visual;
            Assert.True( host.Find<Border>( KeybindingNames.Of( KeybindingNames.Row, last.Id ) ).IsVisualAncestorOf( focused ) );

            clock.Advance( SpotlightTimeline.Length );

            Assert.Null( host.Page.Highlighted );
        } );
    }

    [AvaloniaFact]
    public async Task CategoryChipsScrollToTheirCategory( )
    {
        await Run( async host =>
        {
            var category = CommandSpecifications.All.Last( command => command.Bindable ).CategoryId;
            var scroll = host.Window.GetVisualDescendants( ).OfType<ScrollViewer>( ).First( );

            host.Click( KeybindingNames.Category( category ) );
            await AboutWindowTests.Settle( );

            Assert.True( scroll.Offset.Y > 0 );
        } );
    }

    [AvaloniaFact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task AnEditInTheSettingsWindowReachesTheSaveBarAndAFileConflictShowsInItsSummary( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            EditorTests.SelectSection( window, ConfiguratorSections.Keybindings );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, KeybindingNames.Of( KeybindingNames.Add, CommandIds.ToolPen ) ) );
            window.KeyPress( Key.D9, CtrlShiftAlt, PhysicalKey.Digit9, null );

            Assert.Equal( ["F", Fresh], document.Config.Keybindings[Pen] );
            Assert.Equal( ConfiguratorText.English.Editor.Unsaved, AboutWindowTests.Find<TextBlock>( window, EditorNames.SaveState ).Text );

            document.Update( config => config with { Keybindings = With( (Undo, ["Ctrl+K"]) ).Keybindings } );
            window.Rebuild( );
            EditorTests.SelectSection( window, ConfiguratorSections.Keybindings );

            Assert.Contains( window.GetVisualDescendants( ).OfType<TextBlock>( ),
                text => text is { IsEffectivelyVisible: true, Text: "1 keybinding conflict · see Keybindings" } );

            await Task.CompletedTask;
        } );
    }
}
