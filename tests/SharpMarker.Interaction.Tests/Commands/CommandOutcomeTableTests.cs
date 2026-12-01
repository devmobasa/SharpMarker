using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// What every command does when it runs once, in six situations: on a canvas of three rectangles with the Pen; with the three selected;
/// while text is typed; during a style preview of the Pen's width; with the command palette open; and with the three selected again, run by
/// name as the daemon and global shortcuts run it, which toggles a tool as its key does. The first five run it as the palette, menus and
/// tray do. Each command runs in a situation of its own, so no row depends on another. A row says whether the command was handled, the
/// effects it asked for, the notice it told, the tool and chrome mode after it, the surfaces it opened (+) or closed (-), what of the session
/// it changed, the selection it left, whether the style preview lasted and the other values it changed, as <see cref="Values"/> lists them.
/// The tables were captured before the command chain became ordered steps and before the handlers looked commands up by id.
/// </summary>
[Trait( "Category", "WindowsKnownFailure" )]
public sealed partial class CommandOutcomeTableTests
{
    private const string Header = "command\thandled\teffects\tnotice\ttool\tchrome\tsurfaces\tsession\tselection\tpreview\tstate";

    /// <summary>Where a command that acts at a point acts: an empty part of the canvas, away from the toolbar and the drawings.</summary>
    private static readonly Point2 Anchor = new( 650, 420 );

    [Theory]
    [InlineData( Situations.Canvas )]
    [InlineData( Situations.Selection )]
    [InlineData( Situations.Typing )]
    [InlineData( Situations.StylePreview )]
    [InlineData( Situations.Palette )]
    [InlineData( Situations.Shortcut )]
    public void EveryCommandEndsAsItDidBeforeTheChainWasSplit( string situation )
    {
        var names = Scenario
            .Start( )
            .App.Commands.All.Select( command => command.Name )
            .ToArray( );

        var timer = TimerOf( Arrange( situation, out _ ) );
        var rows = new StringBuilder( );
        rows.AppendLine( Baseline( situation, timer ) );
        rows.AppendLine( Header );
        foreach ( var name in names )
        {
            rows.AppendLine( name + '\t' + Run( situation, name, timer ) );
        }

        Verify( rows.ToString( ), situation );
    }

    /// <summary>The situation as each command finds it, so that a row's changes read against it.</summary>
    private static string Baseline( string situation, string timer )
    {
        var s = Arrange( situation, out var edit );
        var state = s.App.State;
        var surfaces = string.Join( ',', s.Surfaces );
        var preview = edit is null ? "-" : "on";
        var values = string.Join( "; ", Values( s ) ) + "; " + timer;
        var shown = $"tool={ToolOf( state )} chrome={state.ChromeMode} selection={state.Selection.Length} preview={preview} surfaces={surfaces}";

        return $"# {situation}: {shown}\n# {values}";
    }

    private static string Run( string situation, string name, string timer )
    {
        var s = Arrange( situation, out var edit );
        var before = new Before( s.Session, s.App.State.Notices.Revision, s.Surfaces, s.App.State.Selection.Length, Values( s ) );
        Outcome outcome;
        try
        {
            outcome = situation == Situations.Shortcut ? s.App.ExecuteShortcut( name ) : s.App.Execute( name, anchor: Anchor );
        }
        catch ( Exception error )
        {
            return "throws " + error.GetType( ).Name;
        }

        return Describe( s, before, outcome, edit, timer );
    }

    /// <summary>Three rectangles drawn with the Pen chosen again, then what the situation adds; a style preview is returned to be watched.</summary>
    private static Scenario Arrange( string situation, out StyleEditSession? edit )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterRectangleMode );

        Draw( s, 100 );
        Draw( s, 250 );
        Draw( s, 400 );
        s.Command( CommandNames.EnterPenMode );

        edit = null;
        if ( situation is Situations.Selection or Situations.Shortcut )
        {
            s
                .Command( CommandNames.EnterSelectMode )
                .Command( CommandNames.SelectAllObjects );
        }

        if ( situation == Situations.Typing )
        {
            s
                .Command( CommandNames.EnterTextMode )
                .Press( 200, 450 )
                .Release( )
                .Text( "Note" );
        }

        if ( situation == Situations.StylePreview )
        {
            edit = s.App.BeginStyleEdit( );
            Assert.NotNull( edit );
            Assert.True( edit.Preview( "width", new PropertyValue.Number( 12 ) ) );
        }

        if ( situation == Situations.Palette )
        {
            s.Key( "Ctrl+K" );
        }

        return s;
    }

    private static void Draw( Scenario s, float left )
    {
        s
            .Press( left, 250 )
            .Move( left + 60, 300 )
            .Release( );
    }

    private static string Describe( Scenario s, Before before, Outcome outcome, StyleEditSession? edit, string timer )
    {
        var state = s.App.State;
        var handled = outcome.Handled ? "handled" : "ignored";
        var effects = outcome.Effects.IsEmpty ? "-" : string.Join( '+', outcome.Effects.Select( effect => effect.GetType( ).Name ) );
        var notice = state.Notices.Revision == before.NoticeRevision ? "-" : Flat( state.Notices.Text ?? "(cleared)" );
        var surfaces = SurfaceChanges( before.Surfaces, s.Surfaces );
        var session = SessionChanges( before.Session, s.Session );
        var selection = state.Selection.Length == before.Selection ? "-" : state.Selection.Length.ToString( CultureInfo.InvariantCulture );
        var preview = PreviewState( edit );
        var values = ValueChanges( before.Values, Values( s ), timer, TimerOf( s ) );

        return string.Join( '\t', handled, effects, notice, ToolOf( state ), state.ChromeMode, surfaces, session, selection, preview, values );
    }

    private static string ToolOf( AppState state ) => state.StickyNoteArmed ? "StickyNote" : state.Session.Tools.CurrentTool.ToString( );

    private static string PreviewState( StyleEditSession? edit )
    {
        if ( edit is null )
        {
            return "-";
        }

        return edit.IsActive ? "kept" : "ended";
    }

    /// <summary>The surfaces opened, as +id in stack order, then those closed, as -id; a dash when the stack holds the same surfaces.</summary>
    private static string SurfaceChanges( string[] before, string[] after )
    {
        var opened = after
            .Where( id => !before.Contains( id ) )
            .Select( id => "+" + id );

        var closed = before
            .Where( id => !after.Contains( id ) )
            .Select( id => "-" + id );

        var changes = opened
            .Concat( closed )
            .ToArray( );

        return changes.Length == 0 ? "-" : string.Join( ',', changes );
    }

    /// <summary>
    /// The parts of the session a command replaced: "page" when another page is shown, "document" for any other change to the boards and
    /// pages, then history, tools, recent colours, page offsets, the canvas anchor and view pages; "same" for a session published unchanged.
    /// </summary>
    private static string SessionChanges( Session before, Session after )
    {
        if ( ReferenceEquals( before, after ) )
        {
            return "-";
        }

        var parts = new List<string>( );
        if ( before.Document.ActiveScene != after.Document.ActiveScene )
        {
            parts.Add( "page" );
        }
        else if ( !Equals( before.Document, after.Document ) )
        {
            parts.Add( "document" );
        }

        AddIfChanged( parts, "history", before.Histories, after.Histories );
        AddIfChanged( parts, "tools", before.Tools, after.Tools );
        AddIfChanged( parts, "recent", before.RecentColors, after.RecentColors );
        AddIfChanged( parts, "info", before.Info, after.Info );
        AddIfChanged( parts, "offsets", before.PageOffsets, after.PageOffsets );
        AddIfChanged( parts, "anchor", before.CanvasAnchor, after.CanvasAnchor );
        AddIfChanged( parts, "views", before.ViewPages, after.ViewPages );

        return parts.Count == 0 ? "same" : string.Join( ',', parts );
    }

    private static void AddIfChanged<T>( List<string> parts, string part, T before, T after )
    {
        if ( !EqualityComparer<T>.Default.Equals( before, after ) )
        {
            parts.Add( part );
        }
    }

    /// <summary>A notice on one line of the table.</summary>
    private static string Flat( string text ) => text
        .Replace( "\t", " " )
        .Replace( "\n", " / " );

    private static void Verify( string actual, string situation, [CallerFilePath] string source = "" )
    {
        var directory = Path.GetDirectoryName( source )!;
        var stem = Path.GetFileNameWithoutExtension( source ) + "." + situation;
        var path = Path.Combine( directory, stem + ".verified.txt" );
        var expected = File.Exists( path ) ? File.ReadAllText( path ) : "";
        if ( expected != actual )
        {
            File.WriteAllText( Path.Combine( directory, stem + ".received.txt" ), actual );
        }

        Assert.Equal( expected, actual );
    }

    private readonly record struct Before( Session Session, long NoticeRevision, string[] Surfaces, int Selection, string[] Values );

    public static class Situations
    {
        public const string Canvas = "canvas";

        public const string Selection = "selection";

        public const string Typing = "typing";

        public const string StylePreview = "style-preview";

        public const string Palette = "palette";

        public const string Shortcut = "shortcut";
    }
}
