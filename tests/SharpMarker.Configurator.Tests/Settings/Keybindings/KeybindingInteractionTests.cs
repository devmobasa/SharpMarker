using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using static SharpMarker.Configurator.Tests.KeybindingEditorTests;

namespace SharpMarker.Configurator.Tests;

/// <summary>Where each event leads what the Keybindings page asks about, from each of its states; nothing else changes it.</summary>
public sealed class KeybindingInteractionTests
{
    [AvaloniaFact]
    public void EachEventLeadsFromEachStateWhereTheTableSays( )
    {
        var window = new Window( );
        var listening = Recorder( window );
        listening.Start( null );
        try
        {
            var row = Row( Pen );
            var other = Row( Palette );
            var stopped = Recorder( window );
            var next = Recorder( window );
            var editor = Editor( other );
            KeybindingInteraction idle = new KeybindingInteraction.Idle( );
            KeybindingInteraction recording = new KeybindingInteraction.RecordingRow( row, listening );
            KeybindingInteraction finding = new KeybindingInteraction.FindingChord( listening );
            KeybindingInteraction findStopped = new KeybindingInteraction.FindingChord( stopped );
            KeybindingInteraction editing = new KeybindingInteraction.EditingText( row, Editor( row ) );
            KeybindingInteraction resolving = new KeybindingInteraction.ResolvingConflict( row );
            KeybindingInteraction warning = new KeybindingInteraction.WarningHyprland( row );
            var source = new AppConfig( );
            var later = source with { Drawing = source.Drawing with { DefaultThickness = source.Drawing.DefaultThickness + 1 } };
            KeybindingInteraction askingReset = new KeybindingInteraction.AskingReset( All: true );
            KeybindingInteraction suggesting = new KeybindingInteraction.SuggestingShapeKeys( source );
            KeybindingInteractionEvent[] events =
            [
                new KeybindingInteractionEvent.RecordingStarted( other, next ),
                new KeybindingInteractionEvent.FindPressed( next ),
                new KeybindingInteractionEvent.TextOpened( other, editor ),
                new KeybindingInteractionEvent.ConflictShown( other ),
                new KeybindingInteractionEvent.HyprlandWarned( other ),
                new KeybindingInteractionEvent.Ended( ),
                new KeybindingInteractionEvent.ResetAsked( All: false ),
                new KeybindingInteractionEvent.ShapeKeysSuggested( later )
            ];

            // what each event opens
            KeybindingInteraction records = new KeybindingInteraction.RecordingRow( other, next );
            KeybindingInteraction finds = new KeybindingInteraction.FindingChord( next );
            KeybindingInteraction edits = new KeybindingInteraction.EditingText( other, editor );
            KeybindingInteraction resolves = new KeybindingInteraction.ResolvingConflict( other );
            KeybindingInteraction warns = new KeybindingInteraction.WarningHyprland( other );
            KeybindingInteraction asks = new KeybindingInteraction.AskingReset( All: false );
            KeybindingInteraction suggests = new KeybindingInteraction.SuggestingShapeKeys( later );

            // Each row lists the state each event above leads to, in the same order: every event opens its own state from every state, since
            // what was open ends first, except Find pressed while a find still listens, which stops it. A find whose recorder stopped starts again.
            (KeybindingInteraction From, KeybindingInteraction[] To)[] table =
            [
                (idle, [records, finds, edits, resolves, warns, idle, asks, suggests]),
                (recording, [records, finds, edits, resolves, warns, idle, asks, suggests]),
                (finding, [records, idle, edits, resolves, warns, idle, asks, suggests]),
                (findStopped, [records, finds, edits, resolves, warns, idle, asks, suggests]),
                (editing, [records, finds, edits, resolves, warns, idle, asks, suggests]),
                (resolving, [records, finds, edits, resolves, warns, idle, asks, suggests]),
                (warning, [records, finds, edits, resolves, warns, idle, asks, suggests]),
                (askingReset, [records, finds, edits, resolves, warns, idle, asks, suggests]),
                (suggesting, [records, finds, edits, resolves, warns, idle, asks, suggests])
            ];

            foreach ( var (from, expected) in table )
            {
                Assert.Equal( events.Length, expected.Length );
                for ( var index = 0; index < events.Length; index++ )
                {
                    var after = from.After( events[index] );
                    Assert.True( Equals( expected[index], after ), $"{from} after {events[index]}: expected {expected[index]}, got {after}" );
                }
            }
        }
        finally
        {
            listening.Stop( );
            window.Close( );
        }
    }

    /// <summary>What the page takes down when a state ends: the row it shows under and the recorder it started, and whether that one listens.</summary>
    [AvaloniaFact]
    public void EachStateNamesItsRowAndItsRecorder( )
    {
        var window = new Window( );
        var listening = Recorder( window );
        listening.Start( null );
        try
        {
            var row = Row( Pen );
            var stopped = Recorder( window );
            KeybindingInteraction idle = new KeybindingInteraction.Idle( );
            KeybindingInteraction recording = new KeybindingInteraction.RecordingRow( row, listening );
            KeybindingInteraction finding = new KeybindingInteraction.FindingChord( listening );
            KeybindingInteraction findStopped = new KeybindingInteraction.FindingChord( stopped );
            KeybindingInteraction editing = new KeybindingInteraction.EditingText( row, Editor( row ) );
            KeybindingInteraction resolving = new KeybindingInteraction.ResolvingConflict( row );
            KeybindingInteraction warning = new KeybindingInteraction.WarningHyprland( row );
            KeybindingInteraction[] states = [idle, recording, finding, findStopped, editing, resolving, warning];

            Assert.Equal( [null, row, null, null, row, row, row], states.Select( state => state.ActiveRow ) );
            Assert.Equal( [null, listening, listening, stopped, null, null, null], states.Select( state => state.ActiveRecorder ) );
            Assert.Equal( [false, true, true, false, false, false, false], states.Select( state => state.IsRecording ) );
        }
        finally
        {
            listening.Stop( );
            window.Close( );
        }
    }

    private static KeybindingRow Row( CommandId id ) => new( CommandSpecifications.ById[id], ConfiguratorText.English );

    private static KeybindingRecorder Recorder( TopLevel top ) =>
        new( top, new Border( ), new RecorderCallbacks( _ => { }, _ => { }, _ => { }, ( ) => { } ), ConfiguratorText.English.Keybindings );

    private static KeybindingTextEditor Editor( KeybindingRow row ) => new( row.Suffix, [], _ => { }, ( ) => { }, ConfiguratorText.English.Keybindings );
}
