using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using SharpMarker.Config;
using static SharpMarker.Configurator.Tests.KeybindingEditorTests;

namespace SharpMarker.Configurator.Tests;

/// <summary>The side buttons of the mouse as shortcuts on the Keybindings page: recording, chips, conflicts and find by shortcut.</summary>
public sealed partial class KeybindingsPageTests
{
    private static readonly Point Elsewhere = new( 5, 5 );

    /// <summary>Shows only the Pen tool row, so that the recorder is inside the window: the page is taller than it.</summary>
    private static void ShowOnlyPen( Host host ) => SettingsWindowTests.Type( host.Find<TextBox>( KeybindingNames.Search ), CommandIds.ToolPen );

    private static Point Centre( Window window, string name )
    {
        var control = window
            .GetVisualDescendants( )
            .OfType<Control>( )
            .First( candidate => candidate.Name == name && candidate.IsEffectivelyVisible );

        return control.TranslatePoint( new Point( control.Bounds.Width / 2, control.Bounds.Height / 2 ), window )!.Value;
    }

    [AvaloniaTheory]
    [InlineData( MouseButton.XButton1, RawInputModifiers.None, "MouseBack" )]
    [InlineData( MouseButton.XButton2, RawInputModifiers.None, "MouseForward" )]
    [InlineData( MouseButton.XButton1, RawInputModifiers.Control, "Ctrl+MouseBack" )]
    [InlineData( MouseButton.XButton2, RawInputModifiers.Control | RawInputModifiers.Shift | RawInputModifiers.Alt, "Ctrl+Shift+Alt+MouseForward" )]
    public async Task TheBackAndForwardButtonsRecordAsMouseChordsWithTheHeldModifiers( MouseButton button, RawInputModifiers modifiers, string chord )
    {
        await Run( async host =>
        {
            ShowOnlyPen( host );
            host.Click( KeybindingNames.Of( KeybindingNames.Add, CommandIds.ToolPen ) );
            host.Window.MouseDown( Centre( host.Window, KeybindingNames.Of( KeybindingNames.Recorder, CommandIds.ToolPen ) ), button, modifiers );

            Assert.Equal( ["F", chord], host.Chords( Pen ) );
            Assert.False( host.Shows( KeybindingNames.Of( KeybindingNames.Recorder, CommandIds.ToolPen ) ) );
            Assert.True( host.Document.Dirty );
            await Task.CompletedTask;
        } );
    }

    /// <summary>A side button records wherever it is pressed in the window, not only on the recorder.</summary>
    [AvaloniaFact]
    public async Task ASideButtonRecordsWhereverItIsPressed( )
    {
        await Run( async host =>
        {
            host.Click( KeybindingNames.Of( KeybindingNames.Add, CommandIds.ToolPen ) );
            host.Window.MouseDown( Elsewhere, MouseButton.XButton1 );

            Assert.Equal( ["F", "MouseBack"], host.Chords( Pen ) );
            await Task.CompletedTask;
        } );
    }

    /// <summary>The other buttons still record nothing; what else they do is as it was.</summary>
    [AvaloniaTheory]
    [InlineData( MouseButton.Left )]
    [InlineData( MouseButton.Right )]
    [InlineData( MouseButton.Middle )]
    public async Task LeftRightAndMiddleOnTheRecorderRecordNothing( MouseButton button )
    {
        await Run( async host =>
        {
            ShowOnlyPen( host );
            host.Click( KeybindingNames.Of( KeybindingNames.Add, CommandIds.ToolPen ) );
            var pill = Centre( host.Window, KeybindingNames.Of( KeybindingNames.Recorder, CommandIds.ToolPen ) );
            host.Window.MouseDown( pill, button );
            host.Window.MouseUp( pill, button );

            Assert.False( host.Document.Dirty );
            Assert.Equal( ["<default>"], host.Chords( Pen ) );
            await Task.CompletedTask;
        } );
    }

    /// <summary>A click elsewhere still cancels, with the middle button as with the left.</summary>
    [AvaloniaFact]
    public async Task AMiddleClickElsewhereStillCancels( )
    {
        await Run( async host =>
        {
            host.Click( KeybindingNames.Of( KeybindingNames.Add, CommandIds.ToolPen ) );
            host.Window.MouseDown( Elsewhere, MouseButton.Middle );

            Assert.False( host.Shows( KeybindingNames.Of( KeybindingNames.Recorder, CommandIds.ToolPen ) ) );
            Assert.False( host.Document.Dirty );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task AChipShowsTheMouseChordWithItsLabel( )
    {
        await Run( async host =>
        {
            var chip = host.Find<Button>( KeybindingNames.Of( KeybindingNames.Chip, CommandIds.ToolPen, 0 ) );

            Assert.Equal( "Ctrl+Mouse Extra 2, shortcut for Pen tool", Avalonia.Automation.AutomationProperties.GetName( chip ) );
            await Task.CompletedTask;
        }, With( (Pen, ["ctrl+mouseextra2"]) ) );
    }

    [AvaloniaFact]
    public async Task AMouseChordAnotherCommandHasOpensTheConflictPanelAndReplaceMovesIt( )
    {
        await Run( async host =>
        {
            host.Click( KeybindingNames.Of( KeybindingNames.Add, CommandIds.EditUndo ) );
            host.Window.MouseDown( Elsewhere, MouseButton.XButton1 );

            Assert.True( host.Shows( KeybindingNames.Of( KeybindingNames.ConflictPanel, CommandIds.EditUndo ) ) );
            Assert.Contains( host.Window.GetVisualDescendants( ).OfType<TextBlock>( ),
                text => text is { IsEffectivelyVisible: true, Text: "Mouse Back is used by Pen tool." } );

            host.Click( KeybindingNames.Of( KeybindingNames.ConflictReplace, CommandIds.EditUndo ) );

            Assert.Empty( host.Chords( Pen ) );
            Assert.Equal( ["Ctrl+Z", "MouseBack"], host.Chords( Undo ) );
            await Task.CompletedTask;
        }, With( (Pen, ["MouseBack"]) ) );
    }

    [AvaloniaFact]
    public async Task SwapGivesTheOtherCommandTheOldChord( )
    {
        await Run( async host =>
        {
            host.Click( KeybindingNames.Of( KeybindingNames.Chip, CommandIds.EditUndo, 0 ) );
            host.Window.MouseDown( Elsewhere, MouseButton.XButton2 );

            host.Click( KeybindingNames.Of( KeybindingNames.ConflictSwap, CommandIds.EditUndo ) );

            Assert.Equal( ["MouseForward"], host.Chords( Undo ) );
            Assert.Equal( ["Ctrl+Z"], host.Chords( Pen ) );
            await Task.CompletedTask;
        }, With( (Undo, ["Ctrl+Z"]), (Pen, ["MouseForward"]) ) );
    }

    [AvaloniaFact]
    public async Task FindByShortcutTakesASideButton( )
    {
        await Run( async host =>
        {
            host.Click( KeybindingNames.Find );
            host.Window.MouseDown( Elsewhere, MouseButton.XButton1, RawInputModifiers.Control );

            Assert.Equal( [Row( Pen )], host.VisibleRows( ) );
            Assert.True( host.Shows( KeybindingNames.FindToken ) );
            await Task.CompletedTask;
        }, With( (Pen, ["Ctrl+MouseBack"]) ) );
    }

    /// <summary>The validation names a mouse chord two commands share, and "Edit as text" takes the buttons the recorder cannot.</summary>
    [AvaloniaFact]
    public async Task ATypedExtraButtonIsValidAndSharedOnesCollide( )
    {
        await Run( async host =>
        {
            var issues = BindingValidation.Diagnose( host.Config );

            Assert.Single( issues, issue => issue.Kind == BindingIssueKind.Collision );
            Assert.Empty( issues.Where( issue => issue.Kind == BindingIssueKind.UnsupportedBinding ) );
            await Task.CompletedTask;
        }, With( (Pen, ["MouseExtra4"]), (ShapePen, ["mouseextra4"]), (Undo, ["Ctrl+MouseExtra1"]) ) );
    }
}
