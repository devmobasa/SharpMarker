using System.Text.Json.Nodes;

namespace SharpMarker.Proofs.Showcases;

/// <summary>Types and edits real RTL paragraphs with asserted diagnostics in the owned session.</summary>
internal sealed class RtlTextShowcase( Showcase scene, OwnedOverlay overlay, OverlayApp app )
{
    private const string Hebrew = "שלום עולם";

    private const string Arabic = "مرحبا بالعالم";

    private const string Mixed = "שלום Wayscriber 123 עולם";

    private const string EditorText = "TextInput";

    private const string ReturnKey = "Return";

    private const int TextX = 1120;

    private const int TextY = 230;

    private const int LineHoldMilliseconds = 1700;

    private const int CaretHoldMilliseconds = 1400;

    private const int SelectionHoldMilliseconds = 1800;

    private const int ReplacementHoldMilliseconds = 1600;

    private const int CaretStepMilliseconds = 500;

    private const string AssertionPrefix = "assertion-";

    private int _assertions;

    internal async Task Run( )
    {
        scene.Begin( "" );
        await overlay
            .Press( "t" )
            .ConfigureAwait( false );
        await scene
            .Move( TextX, TextY )
            .ConfigureAwait( false );
        await overlay
            .Point( "down\nup" )
            .ConfigureAwait( false );
        await Expect( "" )
            .ConfigureAwait( false );

        await Type( Hebrew, Hebrew, "Hebrew  /  The first strong letter chooses right to left" )
            .ConfigureAwait( false );
        await Continue( Hebrew + "\n" )
            .ConfigureAwait( false );
        await Type( Arabic, Hebrew + "\n" + Arabic, "Arabic  /  Letters join in their natural order" )
            .ConfigureAwait( false );
        await Continue( Hebrew + "\n" + Arabic + "\n" )
            .ConfigureAwait( false );
        var all = Hebrew + "\n" + Arabic + "\n" + Mixed;
        await Type( Mixed, all, "Mixed text  /  Latin and numbers keep their order" )
            .ConfigureAwait( false );

        await Step( "Home", all )
            .ConfigureAwait( false );
        await Step( "Right", all )
            .ConfigureAwait( false );
        await Step( "Left", all )
            .ConfigureAwait( false );
        scene.Caption( "Home, Right, Left  /  The caret follows the visible line" );
        await scene
            .Pause( CaretHoldMilliseconds )
            .ConfigureAwait( false );
        scene.Caption( "" );
        for ( var index = 0; index < "עולם".Length; index++ )
        {
            await overlay
                .Chord( "Right", "shift" )
                .ConfigureAwait( false );
            await Expect( all )
                .ConfigureAwait( false );
        }

        await scene
            .Until( snapshot => snapshot.Nodes( "text-selection" ).Any( ), "The last Hebrew word is selected" )
            .ConfigureAwait( false );
        scene.Caption( "Shift+Right  /  Select a Hebrew word visually" );
        await scene
            .Pause( SelectionHoldMilliseconds )
            .ConfigureAwait( false );
        scene.Caption( "" );
        await overlay
            .Type( "בדיקה" )
            .ConfigureAwait( false );
        var replaced = Hebrew + "\n" + Arabic + "\nשלום Wayscriber 123 בדיקה";
        await Expect( replaced )
            .ConfigureAwait( false );
        scene.Caption( "Type  /  Replace the selected word" );
        await scene
            .Pause( ReplacementHoldMilliseconds )
            .ConfigureAwait( false );
        await overlay
            .Press( ReturnKey )
            .ConfigureAwait( false );
        await scene
            .Until( snapshot => snapshot.State[EditorText] is null && snapshot.Shapes.Single( )["text"]?.GetValue<string>( ) == replaced,
            "The completed RTL text is committed" )
            .ConfigureAwait( false );
        var committed = await app
            .Snapshot( $"{AssertionPrefix}{++_assertions:00}.png" )
            .ConfigureAwait( false );
        Proof.Require( committed.Shapes.Single( )["text"]?.GetValue<string>( ) == replaced, "The retained committed text differs." );
    }

    private async Task Type( string typed, string expected, string caption )
    {
        scene.Caption( "" );
        await scene
            .TypeSlowly( typed )
            .ConfigureAwait( false );
        await Expect( expected )
            .ConfigureAwait( false );
        scene.Caption( caption );
        await scene
            .Pause( LineHoldMilliseconds )
            .ConfigureAwait( false );
        scene.Caption( "" );
    }

    private async Task Continue( string expected )
    {
        await overlay
            .Chord( ReturnKey, "shift" )
            .ConfigureAwait( false );
        await Expect( expected )
            .ConfigureAwait( false );
    }

    private async Task Step( string key, string expected )
    {
        scene.Caption( "" );
        var before = await app
            .Snapshot( )
            .ConfigureAwait( false );
        var previousX = OwnedOverlay.Center( before.Nodes( "text-caret" ).Single( ) ).X;
        await overlay
            .Press( key )
            .ConfigureAwait( false );
        var after = await Expect( expected )
            .ConfigureAwait( false );
        var nextX = OwnedOverlay.Center( after.Nodes( "text-caret" ).Single( ) ).X;
        if ( key == "Right" )
        {
            Proof.Require( nextX > previousX, "Right must move the RTL caret visually right." );
        }
        else if ( key == "Left" )
        {
            Proof.Require( nextX < previousX, "Left must move the RTL caret visually left." );
        }

        await scene
            .Pause( CaretStepMilliseconds )
            .ConfigureAwait( false );
    }

    private async Task<AppSnapshot> Expect( string expected )
    {
        await scene
            .Until( snapshot => snapshot.State[EditorText]?.GetValue<string>( ) == expected, "RTL editor text: " + expected )
            .ConfigureAwait( false );
        var snapshot = await app
            .Snapshot( $"{AssertionPrefix}{++_assertions:00}.png" )
            .ConfigureAwait( false );
        Proof.Require( snapshot.State[EditorText]?.GetValue<string>( ) == expected, "Retained RTL editor assertion failed." );

        return snapshot;
    }
}
