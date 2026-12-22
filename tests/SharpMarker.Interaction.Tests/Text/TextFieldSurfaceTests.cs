using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Operations;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Every surface with a single-line field shows what an input method composes and takes the clipboard's text.</summary>
public sealed class TextFieldSurfaceTests
{
    private const string Prompt = "prompt";

    private const string Palette = "palette";

    private const string Help = "help";

    private const string Boards = "boards";

    private const string Fonts = "fonts";

    private const string Find = "find";

    public static TheoryData<string> Surfaces => [Prompt, Palette, Help, Boards, Fonts, Find];

    [Theory]
    [MemberData( nameof( Surfaces ) )]
    public void ACompositionShowsAndEscapeDropsOnlyTheComposition( string name )
    {
        var s = Open( name );
        var before = s.App.Router.TextInput!.Text;
        Assert.DoesNotContain( "zhong", Shown( s ), StringComparison.Ordinal );

        s.Send( new TextPreedit( 0, "zhong", 5, 5 ) );

        Assert.Contains( "zhong", Shown( s ), StringComparison.Ordinal );
        Assert.Equal( before, s.App.Router.TextInput!.Text );

        s.Key( TestKeys.Enter );
        Assert.Contains( "zhong", Shown( s ), StringComparison.Ordinal );

        s.Key( TestKeys.Escape );
        Assert.DoesNotContain( "zhong", Shown( s ), StringComparison.Ordinal );
        Assert.Equal( before, s.App.Router.TextInput!.Text );

        s
            .Send( new TextPreedit( 0, "zhong", 5, 5 ) )
            .Text( "中" );

        Assert.Equal( "中", s.App.Router.TextInput!.Text );
        Assert.Contains( "中", Shown( s ), StringComparison.Ordinal );
    }

    [Theory]
    [MemberData( nameof( Surfaces ) )]
    public void ControlVPastesOneLine( string name )
    {
        var s = Open( name ).Key( TestKeys.CtrlV );
        var read = Assert.Single( s.Effects.OfType<ReadTextClipboard>( ) );

        s.Complete( read, new TextPaste( read.Generation, read.Revision, "pen\ntool" ) );

        Assert.Equal( "pen tool", s.App.Router.TextInput!.Text );
        Assert.Contains( "pen tool", Shown( s ), StringComparison.Ordinal );
    }

    [Theory]
    [MemberData( nameof( Surfaces ) )]
    public void APasteThatArrivesAfterTypingIsDropped( string name )
    {
        var s = Open( name ).Key( TestKeys.CtrlV );
        var read = Assert.Single( s.Effects.OfType<ReadTextClipboard>( ) );

        s
            .Text( "x" )
            .Complete( read, new TextPaste( read.Generation, read.Revision, "late" ) );

        Assert.Equal( "x", s.App.Router.TextInput!.Text );
    }

    [Fact]
    public void APasteForAClosedPromptGoesNowhereAndAFailureIsTold( )
    {
        var s = Open( Prompt ).Key( TestKeys.CtrlV );
        var read = Assert.Single( s.Effects.OfType<ReadTextClipboard>( ) );
        s
            .Key( TestKeys.Escape )
            .Command( CommandNames.OpenCommandPalette )
            .Complete( read, new TextPaste( read.Generation, read.Revision, "late" ) );

        Assert.Equal( "", s.App.Router.TextInput!.Text );

        s.Key( TestKeys.CtrlV );
        var second = s.Effects.OfType<ReadTextClipboard>( ).Last( );
        s.Complete( second, new OperationFailure( new FixedWorkerNotice( WorkerNoticeId.ClipboardTextMissing ) ) );

        Assert.Equal( "The clipboard holds no text that can be pasted", s.App.State.Notices.Text );
    }

    /// <summary>The searches with a caret take the arrow keys that move it; the lists keep Up, Down, Home and End.</summary>
    [Theory]
    [InlineData( Palette )]
    [InlineData( Fonts )]
    public void SearchesEditInTheMiddleOfTheText( string name )
    {
        var s = Open( name )
            .Text( "pn" )
            .Key( "Left" )
            .Text( "e" );

        Assert.Equal( "pen", s.App.Router.TextInput!.Text );

        s
            .Key( TestKeys.CtrlA )
            .Text( "x" );

        Assert.Equal( "x", s.App.Router.TextInput!.Text );
    }

    private static Scenario Open( string name )
    {
        var s = Scenario.Start( new AppConfig { Overlay = new( ) { AnimatePalette = false } }, size: new( 1280, 900 ) );
        s.App.ConfigureFonts( new( [new( "Sans" ), new( "Serif" )] ) );

        return s.Command( name switch
        {
            Prompt => CommandNames.SavePalette,
            Palette => CommandNames.OpenCommandPalette,
            Help => CommandNames.ToggleHelp,
            Boards => CommandNames.ToggleSceneList,
            Fonts => CommandNames.OpenFontPicker,
            _ => "find_text"
        } );
    }

    /// <summary>What the field draws, or the header that shows a filter without a field of its own.</summary>
    private static string Shown( Scenario s )
    {
        var nodes = s.App.Build( );
        if ( nodes.Select( node => node.Payload ).OfType<InlineTextFieldVisual>( ).SingleOrDefault( ) is { } field )
        {
            return field.Composed;
        }

        return nodes
            .Select( node => node.Payload )
            .OfType<WidgetVisual>( )
            .Single( visual => visual is { Kind: WidgetKinds.PanelHeader, Detail: not null } ).Detail!;
    }
}
