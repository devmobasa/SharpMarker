using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Every name prompt keeps a label above its field and opens with the present name selected, so that typing replaces it and Enter alone
/// changes nothing.
/// </summary>
public sealed class NamePromptTests
{
    private const string Page = "page";

    private const string PanelPage = "panel-page";

    private const string Board = "board";

    private const string BoardEditor = "board-editor";

    private const string Session = "session";

    private const string Timer = "timer";

    [Theory]
    [InlineData( Page, "Page name", "Page 1" )]
    [InlineData( PanelPage, "Page name", "Page 1" )]
    [InlineData( Board, "Board name", "Whiteboard" )]
    [InlineData( BoardEditor, "Board name", "Whiteboard" )]
    [InlineData( Session, "Session name", "Lecture" )]
    [InlineData( Timer, "Timer minutes, 1 to 600", "25" )]
    public void ThePresentNameIsSelectedUnderItsLabelAndEnterAloneChangesNothing( string prompt, string label, string present )
    {
        var s = Open( prompt );
        var session = s.Session;
        var config = s.App.State.Config;

        var field = Field( s );
        Assert.Equal( (present, 0, present.Length), (field.Text, Math.Min( field.Anchor, field.Caret ), Math.Max( field.Anchor, field.Caret )) );
        Assert.Equal( label, Label( s ) );

        s.Effects.Clear( );
        s.Key( TestKeys.Enter );

        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is InlineTextFieldVisual );
        Assert.Same( session, s.Session );
        Assert.Same( config, s.App.State.Config );
        Assert.DoesNotContain( s.Effects, effect => effect is SessionFileRequest or SaveConfiguration );
    }

    [Fact]
    public void TypingReplacesThePresentName( )
    {
        var s = Open( Page );

        s
            .Text( "Budget" )
            .Key( TestKeys.Enter );

        Assert.Equal( "Budget", s.Scene.Name );
    }

    [Theory]
    [InlineData( CommandNames.SaveStylePreset, "Preset name", true )]
    [InlineData( CommandNames.SaveStylePreset, "Preset name", false )]
    [InlineData( CommandNames.SavePalette, "Palette name", true )]
    [InlineData( CommandNames.SavePalette, "Palette name", false )]
    public void TheLabelStaysWhetherOrNotPresetMessagesShow( string command, string label, bool messages )
    {
        var s = Scenario
            .Start( new( ) { Toolbar = new( ) { ShowPresetToasts = messages } } )
            .Command( command );

        Assert.Equal( label, Label( s ) );
        Assert.Equal( "", Field( s ).Text );

        s
            .Text( "Marker" )
            .Advance( 10_000 );

        Assert.Equal( label, Label( s ) );
    }

    [Fact]
    public void BackspaceRemovesAWholeEmoji( )
    {
        var s = Open( Page );

        s
            .Text( "Plan 👩‍👩‍👧" )
            .Key( TestKeys.Backspace )
            .Key( TestKeys.Enter );

        Assert.Equal( "Plan", s.Scene.Name );
    }

    /// <summary>The Enter that opens a prompt from the palette, still held, does not also answer it.</summary>
    [Fact]
    public void AHeldEnterDoesNotAnswerThePrompt( )
    {
        var s = Open( Page ).Key( TestKeys.Enter, repeat: true );

        Assert.Equal( "Page name", Label( s ) );
    }

    [Fact]
    public void APressOutsideKeepsWhatWasTypedAndChangesNothingOtherwise( )
    {
        var s = Open( Page );
        var session = s.Session;

        s
            .Press( 700, 500 )
            .Release( );

        Assert.Same( session, s.Session );

        s
            .Command( CommandNames.RenameScene )
            .Text( "Notes" )
            .Press( 700, 500 )
            .Release( );

        Assert.Equal( "Notes", s.Scene.Name );
    }

    [Fact]
    public void TheLabelsAreTranslated( )
    {
        var s = Scenario
            .Start( uiText: UiText.SimplifiedChinese )
            .Command( CommandNames.RenameScene );

        Assert.Equal( "页面名称", Label( s ) );
    }

    private static Scenario Open( string prompt )
    {
        switch ( prompt )
        {
            case PanelPage:
                return Scenario
                    .Start( )
                    .Command( CommandNames.ToggleSceneList )
                    .Key( "F2" );
            case Board:
                return Scenario
                    .Start( )
                    .Command( CommandNames.ToggleWhiteboard )
                    .Command( CommandNames.RenameBoard );
            case BoardEditor:
                var editor = Scenario
                    .Start( size: new( 1280, 900 ) )
                    .Command( CommandNames.ToggleWhiteboard )
                    .Command( CommandNames.EditBoard );

                return Click( editor, "board-editor:board:name" );
            case Session:
                var session = Scenario.Start( );
                session.App.ConfigureSessions( new( "Lecture", FileOperationsAvailable: true ) );
                session.Command( CommandNames.OpenSessionPanel );
                var rename = session
                    .App.Build( )
                    .Single( node => node.Payload is WidgetVisual { Label: "Rename…" } );

                return Click( session, rename.Key.Owner, rename.Key.Local );
            case Timer:
                var timer = Scenario
                    .Start( new AppConfig { Overlay = new( ) { TimerMinutes = 25 } }, size: new( 1920, 1080 ) )
                    .Command( CommandNames.TogglePresenterTimer );
                var chip = timer
                    .App.Build( )
                    .Single( node => node.Payload is TimerVisual )
                    .Bounds.Center;

                timer
                    .Press( chip.X, chip.Y, button: MouseButton.Right )
                    .Release( button: MouseButton.Right );

                return Click( timer, "toolbar-popup:chrome:timer-custom" );
            default:
                return Scenario
                    .Start( )
                    .Command( CommandNames.RenameScene );
        }
    }

    private static Scenario Click( Scenario s, string owner, long part = 0 )
    {
        var at = s
            .App.Build( )
            .Single( node => node.Key.Owner == owner && node.Key.Local == part )
            .Bounds.Center;

        return s
            .Press( at.X, at.Y )
            .Release( );
    }

    private static InlineTextFieldVisual Field( Scenario s ) => s
        .App.Build( )
        .Select( node => node.Payload )
        .OfType<InlineTextFieldVisual>( )
        .Single( );

    private static string Label( Scenario s )
    {
        var label = s
            .App.Build( )
            .Single( node => node.Key.Owner.EndsWith( ":label", StringComparison.Ordinal ) && node.Payload is WidgetVisual { Kind: WidgetKinds.Label } );

        return Assert.IsType<WidgetVisual>( label.Payload ).Label;
    }
}
