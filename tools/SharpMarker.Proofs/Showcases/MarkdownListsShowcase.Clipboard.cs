using System.Text.Json.Nodes;

namespace SharpMarker.Proofs.Showcases;

internal sealed partial class MarkdownListsShowcase
{
    private const string PaletteRow = "palette:row";

    private const string SelectTool = "toolbar:tool.select";

    private const string Label = "Label";

    private const string PasteInput = "- [ ] Send the invoice\n- [x] Pay the rent\n- Update the docs";

    private const string ClipboardEvidence = "copied-markdown.md";

    private const string TextStyle = "textStyle";

    private const string Background = "background";

    private const string WrapWidth = "wrapWidth";

    private const int MarkdownRowPixels = 600;

    private string ClipboardPath => overlay.Private( "TMPDIR", ShowcaseClipboard.TextFile );

    private async Task PasteNotes( )
    {
        await NewPage( )
            .ConfigureAwait( false );

        await File
            .WriteAllTextAsync( ClipboardPath, PasteInput )
            .ConfigureAwait( false );

        await scene
            .Move( TextX, TextY )
            .ConfigureAwait( false );

        await Palette( "Paste as notes" )
            .ConfigureAwait( false );

        await ExpectDocument( "☐ Send the invoice", "☑ Pay the rent", "Update the docs" )
            .ConfigureAwait( false );

        await Expect( snapshot => snapshot.Shapes.Count == 3 && snapshot.Shapes.All( IsNote ), "All three pasted objects are sticky notes" )
            .ConfigureAwait( false );

        await Chapter( "Paste as notes  /  Clipboard tasks keep their boxes" )
            .ConfigureAwait( false );
    }

    private async Task CopyMarkdown( )
    {
        scene.Caption( "" );
        await Palette( "Previous page" )
            .ConfigureAwait( false );

        await ExpectDocument( TickedChecklist )
            .ConfigureAwait( false );

        await SelectChecklist( TickedChecklist )
            .ConfigureAwait( false );

        await Palette( "Copy as Markdown" )
            .ConfigureAwait( false );

        await Expect( ReadClipboardAndMatchDocument, "Copy as Markdown writes the two ticked tasks to the fake clipboard" )
            .ConfigureAwait( false );

        File.Copy( ClipboardPath, Path.Combine( overlay.Output, ClipboardEvidence ) );
        await scene
            .Move( TextX, MarkdownRowPixels )
            .ConfigureAwait( false );

        await overlay
            .Chord( "v", "ctrl" )
            .ConfigureAwait( false );

        await ExpectDocument( TickedChecklist, Markdown.TrimEnd( '\n' ) )
            .ConfigureAwait( false );

        await Chapter( "Copy as Markdown, Ctrl+V  /  Task Markdown, pasted as text" )
            .ConfigureAwait( false );
    }

    private bool ReadClipboardAndMatchDocument( AppSnapshot snapshot ) =>
        HasDocument( snapshot, [TickedChecklist] ) && File.Exists( ClipboardPath ) && File.ReadAllText( ClipboardPath ) == Markdown;

    private static bool IsNote( JsonObject shape ) =>
        shape[TextStyle]?[Background] is not null && shape[WrapWidth]?.GetValue<float>( ) > 0;

    private async Task SelectChecklist( string expected )
    {
        var snapshot = await scene
            .Until( snapshot => snapshot.Nodes( SelectTool ).Any( ), "The Select tool button" )
            .ConfigureAwait( false );

        var button = snapshot
            .Nodes( SelectTool )
            .Single( );

        await scene
            .ClickAt( button )
            .ConfigureAwait( false );

        await overlay
            .Chord( "a", "ctrl" )
            .ConfigureAwait( false );

        await Expect( snapshot => HasSelectedChecklist( snapshot, expected ), "Only the checklist note is selected" )
            .ConfigureAwait( false );
    }

    private static bool HasSelectedChecklist( AppSnapshot snapshot, string expected ) =>
        HasDocument( snapshot, [expected] ) && snapshot.Shapes.All( IsNote ) && snapshot.State[Selection]?.AsArray( ).Count == 1;

    private async Task Toggle( string expected )
    {
        await overlay
            .Chord( "x", "ctrl", "alt" )
            .ConfigureAwait( false );

        await ExpectDocument( expected )
            .ConfigureAwait( false );
    }

    private async Task Palette( string command )
    {
        await overlay
            .Chord( "k", "ctrl" )
            .ConfigureAwait( false );

        await Expect( snapshot => snapshot.Nodes( PaletteRow ).Any( ), "The command palette is open" )
            .ConfigureAwait( false );

        await scene
            .TypeSlowly( command )
            .ConfigureAwait( false );

        await Expect( snapshot => snapshot.Nodes( PaletteRow ).Any( node => node[Label]?.GetValue<string>( ) == command ),
            "The command palette offers " + command )
            .ConfigureAwait( false );

        await overlay
            .Press( ReturnKey )
            .ConfigureAwait( false );

        await Expect( snapshot => !snapshot.Nodes( PaletteRow ).Any( ), "The command palette closes after " + command )
            .ConfigureAwait( false );
    }
}
