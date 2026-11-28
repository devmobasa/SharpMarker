using System.Text.Json.Nodes;

namespace SharpMarker.Proofs.Showcases;

/// <summary>Real typing, document history and clipboard round trips, with a retained snapshot at each assertion.</summary>
internal sealed partial class MarkdownListsShowcase( Showcase scene, OwnedOverlay overlay, OverlayApp app )
{
    internal const int MaximumGifBytes = 4_000_000;

    internal const int FontSize = 28;

    internal const int GifFramesPerSecond = 12;

    private const string AssertionPrefix = "assertion-";

    private const string EditorText = "TextInput";

    private const string Text = "text";

    private const string Selection = "Selection";

    private const string ReturnKey = "Return";

    private const string Checklist = "☐ buy milk\n☐ call mom";

    private const string TickedChecklist = "☑ buy milk\n☑ call mom";

    private const string Markdown = "- [x] buy milk\n- [x] call mom\n";

    private const int TextX = 180;

    private const int TextY = 300;

    private int _assertion;

    internal async Task Run( )
    {
        scene.Begin( "" );
        await Bullets( )
            .ConfigureAwait( false );

        await UndoConversion( )
            .ConfigureAwait( false );

        await Numbers( )
            .ConfigureAwait( false );

        await ChecklistNote( )
            .ConfigureAwait( false );

        await ToggleCheckboxes( )
            .ConfigureAwait( false );

        await PasteNotes( )
            .ConfigureAwait( false );

        await CopyMarkdown( )
            .ConfigureAwait( false );
    }

    private async Task Bullets( )
    {
        await StartText( )
            .ConfigureAwait( false );

        await Type( "- milk", "• milk" )
            .ConfigureAwait( false );

        await Continue( "• milk\n• " )
            .ConfigureAwait( false );

        await Type( "eggs", "• milk\n• eggs" )
            .ConfigureAwait( false );

        await Continue( "• milk\n• eggs\n• " )
            .ConfigureAwait( false );

        await Continue( "• milk\n• eggs\n" )
            .ConfigureAwait( false );

        await Type( "done", "• milk\n• eggs\ndone" )
            .ConfigureAwait( false );

        await Commit( "• milk\n• eggs\ndone" )
            .ConfigureAwait( false );

        await Chapter( "- + Space, Shift+Enter  /  Bullets while typing" )
            .ConfigureAwait( false );
    }

    private async Task UndoConversion( )
    {
        await NewPage( )
            .ConfigureAwait( false );

        await StartText( )
            .ConfigureAwait( false );

        await Type( "- ", "• " )
            .ConfigureAwait( false );

        await scene
            .Pause( )
            .ConfigureAwait( false );

        await overlay
            .Chord( "z", "ctrl" )
            .ConfigureAwait( false );

        await ExpectEditor( "- " )
            .ConfigureAwait( false );

        await Commit( "- " )
            .ConfigureAwait( false );

        await Chapter( "Ctrl+Z  /  Undo the conversion" )
            .ConfigureAwait( false );
    }

    private async Task Numbers( )
    {
        await NewPage( )
            .ConfigureAwait( false );

        await StartText( )
            .ConfigureAwait( false );

        await Type( "1. first", "1. first" )
            .ConfigureAwait( false );

        await Continue( "1. first\n2. " )
            .ConfigureAwait( false );

        await Type( "second", "1. first\n2. second" )
            .ConfigureAwait( false );

        await Commit( "1. first\n2. second" )
            .ConfigureAwait( false );

        await Chapter( "Shift+Enter  /  Numbers continue" )
            .ConfigureAwait( false );
    }

    private async Task ChecklistNote( )
    {
        await NewPage( )
            .ConfigureAwait( false );

        await StartText( note: true )
            .ConfigureAwait( false );

        await Type( "[ ] buy milk", "☐ buy milk" )
            .ConfigureAwait( false );

        await Continue( "☐ buy milk\n☐ " )
            .ConfigureAwait( false );

        await Type( "call mom", Checklist )
            .ConfigureAwait( false );

        await Commit( Checklist )
            .ConfigureAwait( false );

        await Chapter( "[ ] + Space  /  Checklist note" )
            .ConfigureAwait( false );
    }

    private async Task ToggleCheckboxes( )
    {
        scene.Caption( "" );
        await SelectChecklist( Checklist )
            .ConfigureAwait( false );

        await Toggle( TickedChecklist )
            .ConfigureAwait( false );

        await scene
            .Pause( )
            .ConfigureAwait( false );

        await Toggle( Checklist )
            .ConfigureAwait( false );

        await scene
            .Pause( )
            .ConfigureAwait( false );

        await overlay
            .Chord( "z", "ctrl" )
            .ConfigureAwait( false );

        await ExpectDocument( TickedChecklist )
            .ConfigureAwait( false );

        await Chapter( "Ctrl+Alt+X, Ctrl+Z  /  Toggle both; undo in one step" ).ConfigureAwait( false );
    }

    private async Task NewPage( )
    {
        scene.Caption( "" );
        await overlay
            .Chord( "n", "ctrl", "alt" )
            .ConfigureAwait( false );

        await Expect( snapshot => snapshot.Shapes.Count == 0 && snapshot.State[EditorText] is null, "A fresh empty page" )
            .ConfigureAwait( false );
    }

    private async Task StartText( bool note = false )
    {
        scene.Caption( "" );
        if ( note )
        {
            await Palette( "Sticky note" )
                .ConfigureAwait( false );
        }
        else
        {
            await overlay
                .Press( "t" )
                .ConfigureAwait( false );
        }

        await scene
            .Move( TextX, TextY )
            .ConfigureAwait( false );

        await overlay
            .Point( "down\nup" )
            .ConfigureAwait( false );

        await ExpectEditor( "" )
            .ConfigureAwait( false );
    }

    private async Task Type( string typed, string expected )
    {
        await scene
            .TypeSlowly( typed )
            .ConfigureAwait( false );

        await ExpectEditor( expected )
            .ConfigureAwait( false );
    }

    private async Task Continue( string expected )
    {
        await overlay
            .Chord( ReturnKey, "shift" )
            .ConfigureAwait( false );

        await ExpectEditor( expected )
            .ConfigureAwait( false );
    }

    private async Task Commit( string expected )
    {
        await overlay
            .Press( ReturnKey )
            .ConfigureAwait( false );

        await ExpectDocument( expected )
            .ConfigureAwait( false );
    }

    private Task ExpectEditor( string expected ) => Expect( snapshot => snapshot.State[EditorText]?.GetValue<string>( ) == expected,
        "Editor text must equal " + JsonValue.Create( expected ) );

    private Task ExpectDocument( params string[] expected ) => Expect( snapshot => HasDocument( snapshot, expected ),
        "Committed text must equal " + string.Join( " | ", expected ) );

    private static bool HasDocument( AppSnapshot snapshot, string[] expected )
    {
        if ( snapshot.State[EditorText] is not null )
        {
            return false;
        }

        return snapshot
            .Shapes.Select( shape => shape[Text]?.GetValue<string>( ) )
            .SequenceEqual( expected );
    }

    private async Task Expect( Func<AppSnapshot, bool> condition, string message )
    {
        await scene
            .Until( condition, message )
            .ConfigureAwait( false );

        var name = $"{AssertionPrefix}{++_assertion:00}.png";
        var saved = await app
            .Snapshot( name )
            .ConfigureAwait( false );
        Proof.Require( condition( saved ), message + "; retained snapshot: " + name );
    }

    private async Task Chapter( string caption )
    {
        await scene
            .Move( 1120, 650, 200 )
            .ConfigureAwait( false );

        scene.Caption( caption );
        await scene
            .Pause( 1100 )
            .ConfigureAwait( false );
    }
}
