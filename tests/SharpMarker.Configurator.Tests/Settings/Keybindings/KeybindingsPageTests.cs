using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SharpMarker.Config;
using static SharpMarker.Configurator.Tests.KeybindingEditorTests;

namespace SharpMarker.Configurator.Tests;

/// <summary>Recording, re-recording and conflicts on the Keybindings page, driven by clicks and key presses in a headless window.</summary>
public sealed partial class KeybindingsPageTests
{
    private const string Fresh = "Ctrl+Shift+Alt+9";

    private static readonly RawInputModifiers CtrlShiftAlt = RawInputModifiers.Control | RawInputModifiers.Shift | RawInputModifiers.Alt;

    /// <summary>What a host test sees: the window, the page and the document, and how many times the page reported a change.</summary>
    internal sealed class Host( Window window, KeybindingsPage page, ConfigurationDocument document, Func<int> changes )
    {
        internal Window Window { get; } = window;

        internal KeybindingsPage Page { get; } = page;

        internal ConfigurationDocument Document { get; } = document;

        internal int Changes => changes( );

        internal T Find<T>( string name ) where T : Control => AboutWindowTests.Find<T>( Window, name );

        internal void Click( string name )
        {
            if ( name == KeybindingNames.ResetAll )
            {
                KeybindingMenuTestActions.ResetAll( Window );

                return;
            }

            AboutWindowTests.Click( Find<Button>( name ) );
        }

        internal void Press( Key key, RawInputModifiers modifiers, PhysicalKey physical ) => Window.KeyPress( key, modifiers, physical, null );

        internal void Release( Key key, RawInputModifiers modifiers, PhysicalKey physical ) => Window.KeyRelease( key, modifiers, physical, null );

        internal AppConfig Config => Document.Config;

        internal string[] Chords( CommandId id ) => Config.Keybindings.TryGetValue( id, out var chords ) ? [.. chords] : ["<default>"];

        internal string[] VisibleRows( ) =>
        [
            .. Window
                .GetVisualDescendants( )
                .OfType<Border>( )
                .Where( row => row.Name?.StartsWith( KeybindingNames.Row, StringComparison.Ordinal ) == true && row.IsEffectivelyVisible )
                .Select( row => row.Name! )
                .Order( )
        ];

        internal bool Shows( string name ) => Window
            .GetVisualDescendants( )
            .OfType<Control>( )
            .Any( control => control.Name == name && control.IsEffectivelyVisible );
    }

    internal static string Row( CommandId id ) => KeybindingNames.Of( KeybindingNames.Row, id );

    internal static string Suffix( CommandId id ) => KeybindingNames.Suffix( id );

    /// <summary>Shows the page alone in a 960 by 720 window, reporting changes the way the settings window does.</summary>
    internal static async Task Run( Func<Host, Task> test, AppConfig? start = null, HyprlandKeySource? hyprland = null )
    {
        var root = Directory.CreateTempSubdirectory( "sm-next-bindings-page-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var document = new ConfigurationDocument( new( paths ) );
            await document.LoadAsync( );
            if ( start is not null )
            {
                document.Update( _ => start );
            }

            var changes = 0;
            KeybindingsPage? page = null;
            page = new KeybindingsPage( document, "", ( ) =>
            {
                changes++;
                page!.ShowIssues( BindingValidation.Diagnose( document.Config ) );
            }, ( ) => { }, text: ConfiguratorText.English, hyprland );

            page.ShowIssues( BindingValidation.Diagnose( document.Config ) );
            var window = new Window { Width = 960, Height = 720, Content = new ScrollViewer { Content = page.View } };
            window.Show( );
            window.UpdateLayout( );
            await AboutWindowTests.Settle( );
            try
            {
                await test( new Host( window, page, document, ( ) => changes ) );
            }
            finally
            {
                window.Close( );
            }
        }
        finally
        {
            root.Delete( true );
        }
    }

    [AvaloniaFact]
    public async Task RecordingAnExtraChordAppendsItToTheCommandsChips( )
    {
        await Run( async host =>
        {
            host.Click( KeybindingNames.Of( KeybindingNames.Add, CommandIds.ToolPen ) );
            Assert.True( host.Shows( KeybindingNames.Of( KeybindingNames.Recorder, CommandIds.ToolPen ) ) );
            Assert.Equal( "Press keys… Esc cancels", host.Find<TextBlock>( KeybindingNames.Of( KeybindingNames.RecorderHint, CommandIds.ToolPen ) ).Text );
            Assert.True( host.Find<TextBlock>( KeybindingNames.Of( KeybindingNames.RecorderHint, CommandIds.ToolPen ) ).IsEffectivelyVisible );

            host.Press( Key.D9, CtrlShiftAlt, PhysicalKey.Digit9 );

            Assert.Equal( ["F", Fresh], host.Chords( Pen ) );
            Assert.False( host.Shows( KeybindingNames.Of( KeybindingNames.Recorder, CommandIds.ToolPen ) ) );
            Assert.True( host.Shows( KeybindingNames.Of( KeybindingNames.Chip, CommandIds.ToolPen, 1 ) ) );
            Assert.True( host.Shows( KeybindingNames.Of( KeybindingNames.Modified, CommandIds.ToolPen ) ) );
            Assert.Equal( "Default: F", host.Find<TextBlock>( KeybindingNames.Of( KeybindingNames.Default, CommandIds.ToolPen ) ).Text );
            Assert.True( host.Document.Dirty );
            Assert.Equal( 1, host.Changes );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task HeldModifiersPreviewLiveWhileRecording( )
    {
        await Run( async host =>
        {
            host.Click( KeybindingNames.Of( KeybindingNames.Add, CommandIds.ToolPen ) );
            host.Press( Key.LeftCtrl, RawInputModifiers.Control, PhysicalKey.ControlLeft );
            Assert.Equal( "Ctrl+…", host.Find<TextBlock>( KeybindingNames.Of( KeybindingNames.RecorderText, CommandIds.ToolPen ) ).Text );

            host.Press( Key.LeftShift, RawInputModifiers.Control | RawInputModifiers.Shift, PhysicalKey.ShiftLeft );
            Assert.Equal( "Ctrl+Shift+…", host.Find<TextBlock>( KeybindingNames.Of( KeybindingNames.RecorderText, CommandIds.ToolPen ) ).Text );
            Assert.True( host.Find<TextBlock>( KeybindingNames.Of( KeybindingNames.RecorderHint, CommandIds.ToolPen ) ).IsEffectivelyVisible );

            host.Release( Key.LeftShift, RawInputModifiers.Control | RawInputModifiers.Shift, PhysicalKey.ShiftLeft );
            Assert.Equal( "Ctrl+…", host.Find<TextBlock>( KeybindingNames.Of( KeybindingNames.RecorderText, CommandIds.ToolPen ) ).Text );
            Assert.False( host.Document.Dirty );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task EscapeCancelsRecordingWithoutAnEditAndLaterKeysAreNotTaken( )
    {
        await Run( async host =>
        {
            host.Click( KeybindingNames.Of( KeybindingNames.Add, CommandIds.ToolPen ) );
            host.Press( Key.Escape, RawInputModifiers.None, PhysicalKey.Escape );

            Assert.False( host.Shows( KeybindingNames.Of( KeybindingNames.Recorder, CommandIds.ToolPen ) ) );
            Assert.True( host.Shows( KeybindingNames.Of( KeybindingNames.Add, CommandIds.ToolPen ) ) );

            host.Press( Key.Q, RawInputModifiers.None, PhysicalKey.Q );
            Assert.False( host.Document.Dirty );
            Assert.Equal( 0, host.Changes );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task AChordTheOverlayCannotMatchIsRefusedWithItsReasonAndRecordingGoesOn( )
    {
        await Run( async host =>
        {
            var reason = "Shift turns ; into another character, so the shortcut would never trigger. Try another key, or press Esc to cancel.";
            host.Click( KeybindingNames.Of( KeybindingNames.Add, CommandIds.ToolPen ) );

            host.Press( Key.OemSemicolon, RawInputModifiers.Control | RawInputModifiers.Shift, PhysicalKey.Semicolon );

            Assert.True( host.Shows( KeybindingNames.Of( KeybindingNames.Recorder, CommandIds.ToolPen ) ) );
            Assert.Equal( reason, host.Find<TextBlock>( KeybindingNames.Of( KeybindingNames.RecorderError, CommandIds.ToolPen ) ).Text );
            Assert.True( host.Find<TextBlock>( KeybindingNames.Of( KeybindingNames.RecorderError, CommandIds.ToolPen ) ).IsEffectivelyVisible );
            Assert.False( host.Find<TextBlock>( KeybindingNames.Of( KeybindingNames.RecorderHint, CommandIds.ToolPen ) ).IsEffectivelyVisible );
            Assert.False( host.Document.Dirty );

            host.Press( Key.D9, CtrlShiftAlt, PhysicalKey.Digit9 );

            Assert.Equal( ["F", Fresh], host.Chords( Pen ) );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task AutoRepeatOfAHeldKeyIsIgnoredUntilItIsReleased( )
    {
        await Run( async host =>
        {
            var shiftCtrl = RawInputModifiers.Control | RawInputModifiers.Shift;
            var error = ( ) => host.Find<TextBlock>( KeybindingNames.Of( KeybindingNames.RecorderError, CommandIds.ToolPen ) ).IsEffectivelyVisible;
            host.Click( KeybindingNames.Of( KeybindingNames.Add, CommandIds.ToolPen ) );
            host.Press( Key.OemSemicolon, shiftCtrl, PhysicalKey.Semicolon );
            Assert.True( error( ) );

            host.Press( Key.LeftCtrl, RawInputModifiers.Control, PhysicalKey.ControlLeft );
            Assert.False( error( ) );

            host.Press( Key.OemSemicolon, shiftCtrl, PhysicalKey.Semicolon );
            Assert.False( error( ) );

            host.Release( Key.OemSemicolon, shiftCtrl, PhysicalKey.Semicolon );
            host.Press( Key.OemSemicolon, shiftCtrl, PhysicalKey.Semicolon );
            Assert.True( error( ) );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task ClickingAChipRecordsAReplacementForThatChipAndKeepsTheOthers( )
    {
        await Run( async host =>
        {
            host.Click( KeybindingNames.Of( KeybindingNames.Chip, CommandIds.ToolPen, 0 ) );
            host.Press( Key.D3, CtrlShiftAlt, PhysicalKey.Digit3 );

            Assert.Equal( ["Ctrl+Shift+Alt+3", "Ctrl+Shift+Alt+2"], host.Chords( Pen ) );
            await Task.CompletedTask;
        }, With( (Pen, ["Ctrl+Shift+Alt+1", "Ctrl+Shift+Alt+2"]) ) );
    }

    [AvaloniaFact]
    public async Task ARecordedChordOfAnotherCommandOpensThePanelAndChangesNothingUntilChosen( )
    {
        await Run( async host =>
        {
            host.Click( KeybindingNames.Of( KeybindingNames.Add, CommandIds.ToolPen ) );
            host.Press( Key.K, RawInputModifiers.Control, PhysicalKey.K );

            Assert.True( host.Shows( KeybindingNames.Of( KeybindingNames.ConflictPanel, CommandIds.ToolPen ) ) );
            Assert.Contains( host.Window.GetVisualDescendants( ).OfType<TextBlock>( ),
                text => text is { IsEffectivelyVisible: true, Text: "Ctrl+K is used by Open command palette…." } );

            Assert.False( host.Shows( KeybindingNames.Of( KeybindingNames.ConflictSwap, CommandIds.ToolPen ) ) );
            Assert.False( host.Document.Dirty );
            Assert.True( host.Find<Button>( KeybindingNames.Of( KeybindingNames.ConflictReplace, CommandIds.ToolPen ) ).IsFocused );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task ReplaceGivesTheChordToTheCommandAndLeavesTheOtherUnbound( )
    {
        await Run( async host =>
        {
            host.Click( KeybindingNames.Of( KeybindingNames.Add, CommandIds.ToolPen ) );
            host.Press( Key.W, RawInputModifiers.Control, PhysicalKey.W );

            host.Click( KeybindingNames.Of( KeybindingNames.ConflictReplace, CommandIds.ToolPen ) );

            Assert.Equal( ["F", "Ctrl+W"], host.Chords( Pen ) );
            Assert.Empty( host.Chords( Whiteboard ) );
            Assert.False( host.Shows( KeybindingNames.Of( KeybindingNames.ConflictPanel, CommandIds.ToolPen ) ) );
            Assert.True( host.Shows( KeybindingNames.Of( KeybindingNames.Unbound, CommandIds.BackgroundToggleWhiteboard ) ) );
            Assert.Empty( BindingValidation.Diagnose( host.Config ).Where( issue => issue.Kind == BindingIssueKind.Collision ) );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task SwapOffersItselfOnlyForARerecordedChipAndGivesTheOtherCommandTheOldChord( )
    {
        await Run( async host =>
        {
            host.Click( KeybindingNames.Of( KeybindingNames.Chip, CommandIds.ToolPen, 0 ) );
            host.Press( Key.K, RawInputModifiers.Control, PhysicalKey.K );

            Assert.True( host.Shows( KeybindingNames.Of( KeybindingNames.ConflictSwap, CommandIds.ToolPen ) ) );
            host.Click( KeybindingNames.Of( KeybindingNames.ConflictSwap, CommandIds.ToolPen ) );

            Assert.Equal( ["Ctrl+K"], host.Chords( Pen ) );
            Assert.Equal( ["F", "Ctrl+Shift+P"], host.Chords( Palette ) );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task SwapIsAbsentWhenTheOldChordWouldCollideWithAThirdCommand( )
    {
        await Run( async host =>
        {
            host.Click( KeybindingNames.Of( KeybindingNames.Chip, CommandIds.EditCopy, 0 ) );
            host.Press( Key.Z, RawInputModifiers.Control, PhysicalKey.Z );

            Assert.True( host.Shows( KeybindingNames.Of( KeybindingNames.ConflictPanel, CommandIds.EditCopy ) ) );
            Assert.False( host.Shows( KeybindingNames.Of( KeybindingNames.ConflictSwap, CommandIds.EditCopy ) ) );
            Assert.True( host.Shows( KeybindingNames.Of( KeybindingNames.ConflictReplace, CommandIds.EditCopy ) ) );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task CancelLeavesBothCommandsAsTheyWere( )
    {
        await Run( async host =>
        {
            host.Click( KeybindingNames.Of( KeybindingNames.Chip, CommandIds.ToolPen, 0 ) );
            host.Press( Key.K, RawInputModifiers.Control, PhysicalKey.K );

            host.Click( KeybindingNames.Of( KeybindingNames.ConflictCancel, CommandIds.ToolPen ) );

            Assert.False( host.Shows( KeybindingNames.Of( KeybindingNames.ConflictPanel, CommandIds.ToolPen ) ) );
            Assert.False( host.Document.Dirty );
            Assert.True( host.Shows( KeybindingNames.Of( KeybindingNames.Chip, CommandIds.ToolPen, 0 ) ) );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task EscapeInTheConflictPanelCancelsIt( )
    {
        await Run( async host =>
        {
            host.Click( KeybindingNames.Of( KeybindingNames.Add, CommandIds.ToolPen ) );
            host.Press( Key.K, RawInputModifiers.Control, PhysicalKey.K );

            host.Press( Key.Escape, RawInputModifiers.None, PhysicalKey.Escape );

            Assert.False( host.Shows( KeybindingNames.Of( KeybindingNames.ConflictPanel, CommandIds.ToolPen ) ) );
            Assert.False( host.Document.Dirty );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task SeveralOwnersAreAllNamedAndAllLoseTheChordOnReplace( )
    {
        await Run( async host =>
        {
            host.Click( KeybindingNames.Of( KeybindingNames.Add, CommandIds.EditUndo ) );
            host.Press( Key.D4, CtrlShiftAlt, PhysicalKey.Digit4 );

            Assert.Contains( host.Window.GetVisualDescendants( ).OfType<TextBlock>( ),
                text => text is { IsEffectivelyVisible: true, Text: "Ctrl+Shift+Alt+4 is used by Pen tool and Shape Pen tool." } );

            host.Click( KeybindingNames.Of( KeybindingNames.ConflictReplace, CommandIds.EditUndo ) );

            Assert.Empty( host.Chords( Pen ) );
            Assert.Empty( host.Chords( ShapePen ) );
            Assert.Equal( ["Ctrl+Z", "Ctrl+Shift+Alt+4"], host.Chords( Undo ) );
            await Task.CompletedTask;
        }, With( (Pen, ["Ctrl+Shift+Alt+4"]), (ShapePen, ["Ctrl+Shift+Alt+4"]) ) );
    }

    [AvaloniaFact]
    public async Task TheShowLinkRevealsTheOtherCommand( )
    {
        await Run( async host =>
        {
            ManualSpotlightClock.Attach( host.Window );
            host.Click( KeybindingNames.Of( KeybindingNames.Add, CommandIds.ToolPen ) );
            host.Press( Key.K, RawInputModifiers.Control, PhysicalKey.K );

            host.Click( KeybindingNames.Of( KeybindingNames.ConflictShow, CommandIds.ToolPen ) );

            Assert.Equal( Palette, host.Page.Highlighted );
            await Task.CompletedTask;
        } );
    }
}
