using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class FontPickerTests
{
    [Fact]
    public void PastedMissingFamiliesWarnAfterThePasteStatusAndAreDeduplicatedAcrossUndoAndRedo( )
    {
        var s = Start( )
            .Command( CommandNames.PasteShapes );

        var paste = Assert.Single( s.Effects.OfType<ReadPaste>( ) );
        var first = new TextShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 200, 200 ), 0 ),
            Style = s.Session.Tools.StyleFor( Tool.Text ),
            Text = "portable paste",
            TextStyle = s.Session.Tools.Text with { Family = "Missing pasted face" }
        };

        var second = first with { Id = ShapeId.New( ), TextStyle = first.TextStyle with { Family = "Another missing pasted face" } };
        s.Complete( paste, new PastedShapes( s.Scene.Id, [first, second], [], "fonts" ) );
        Assert.Equal( 2, s.Scene.Shapes.Length );
        Assert.Equal( 1, s.UndoCount );
        Assert.Contains( "Missing pasted face", s.App.State.Notices.Text, StringComparison.Ordinal );
        Assert.Contains( "Another missing pasted face", s.App.State.Notices.Text, StringComparison.Ordinal );
        Assert.Contains( "fallback", s.App.State.Notices.Text, StringComparison.Ordinal );
        s.App.Tell( "Unrelated status" );
        s
            .Command( CommandNames.Undo )
            .Command( CommandNames.Redo );

        Assert.Equal( "Unrelated status", s.App.State.Notices.Text );
    }

    [Theory]
    [InlineData( CommandNames.Undo, CommandNames.Redo )]
    [InlineData( CommandNames.UndoAll, CommandNames.RedoAll )]
    [InlineData( CommandNames.Redo, CommandNames.Undo )]
    [InlineData( CommandNames.RedoAll, CommandNames.UndoAll )]
    public void PortableHistoryWarnsWhenItRestoresAnUnknownFamilyAndDoesNotRepeatTheWarning( string command, string reverse )
    {
        var authored = Scenario
            .Start( )
            .Command( CommandNames.EnterTextMode )
            .Press( 300, 300 )
            .Release( )
            .Text( "portable text" )
            .Key( TestKeys.Enter );

        var scene = authored.Scene;
        var text = Assert.IsType<TextShape>( Assert.Single( scene.Shapes ) );
        var missing = scene with { Shapes = [text with { TextStyle = text.TextStyle with { Family = "Missing history face" } }] };
        var undo = command.StartsWith( "undo", StringComparison.Ordinal );
        var session = authored.Session with
        {
            Document = authored.Session.Document with { Scenes = authored.Session.Document.Scenes.Replace( scene, undo ? missing : scene ) },
            Histories = authored.Session.Histories.SetItem( scene.Id, SceneHistory.Empty )
        };

        session = HistoryEdits.Commit( session, scene.Id, undo ? scene : missing, "Family", authored.App.State.Kinds ).Value;

        if ( !undo )
        {
            session = HistoryEdits.Undo( session, scene.Id, authored.App.State.Kinds ).Value;
        }

        var s = Scenario.Start( session: session );
        var fonts = new FontCatalog( [] );
        s.App.ConfigureFonts( fonts );
        s.App.Tell( "Current fonts are available" );
        s.Command( command );
        Assert.Equal( "Missing history face", Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) )
            .TextStyle.Family );

        Assert.Contains( "Missing history face", s.App.State.Notices.Text, StringComparison.Ordinal );
        Assert.Contains( "fallback", s.App.State.Notices.Text, StringComparison.Ordinal );
        Assert.Equal( "Sans", s.Session.Tools.Text.Family );

        s.App.Tell( "Another status" );
        s
            .Command( reverse )
            .Command( command );

        Assert.Equal( "Another status", s.App.State.Notices.Text );
        s.App.ConfigureFonts( fonts );
        Assert.Equal( "Another status", s.App.State.Notices.Text );
        s.App.ApplyConfiguration( new( ) { Drawing = new( ) { FontFamily = "Another missing default" } } );
        Assert.Contains( "Another missing default", s.App.State.Notices.Text, StringComparison.Ordinal );
        Assert.Equal( "Another missing default", s.Session.Tools.Text.Family );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void OpeningOrLoadingThePickerFocusesTheSelectedFamilyAndScrollsItIntoView( bool loaded )
    {
        var s = Scenario
            .Start( new AppConfig { Drawing = new( ) { FontFamily = "Serif" } } )
            .Command( CommandNames.EnterTextMode )
            .Press( 300, 300 )
            .Release( )
            .Text( "selected serif" )
            .Key( TestKeys.Enter )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        var fonts = new FontCatalog( Enumerable
            .Range( 0, 24 )
            .Select( index => new FontFamily( "A" + index.ToString( "D2" ) ) )
            .Append( new( "Code Face" ) ) );

        if ( loaded )
        {
            s.App.ConfigureFonts( fonts );
            s
                .Command( CommandNames.SetFontFamily, "Code Face" )
                .Command( CommandNames.Undo );

            Assert.Equal( "Code Face", s.Session.Tools.Text.Family );
        }

        s.Command( CommandNames.OpenFontPicker );
        if ( !loaded )
        {
            Assert.Contains( "Loading installed fonts", s.DisplayText( ), StringComparison.Ordinal );
            s.App.ConfigureFonts( fonts );
        }

        var focused = Assert.Single( Rows( s ), row => row.Payload is WidgetVisual { Focused: true } );
        Assert.Equal( "Serif", Assert.IsType<WidgetVisual>( focused.Payload )
            .FontFamily );

        var before = s.Scene;
        var history = s.UndoCount;
        s.Key( TestKeys.Enter );
        Assert.Equal( before, s.Scene );
        Assert.Equal( history, s.UndoCount );
        Assert.Equal( "Serif", s.Session.Tools.Text.Family );
    }

    [Theory]
    [InlineData( false, "cycle_font_family", TestKeys.ShiftT, "Monospace" )]
    [InlineData( true, CommandNames.CycleFontFamily, TestKeys.ShiftT, "Monospace" )]
    [InlineData( false, CommandNames.CycleFontFamilyPrevious, TestKeys.CtrlAltJ, "Serif" )]
    [InlineData( true, CommandNames.CycleFontFamilyPrevious, TestKeys.CtrlAltJ, "Serif" )]
    [InlineData( false, CommandNames.SetFontFamily, null, "Code Face" )]
    [InlineData( true, CommandNames.SetFontFamily, null, "Code Face" )]
    [InlineData( false, CommandNames.RepeatLastObjectAction, TestKeys.CtrlR, "Serif" )]
    [InlineData( true, CommandNames.RepeatLastObjectAction, TestKeys.CtrlR, "Serif" )]
    public void FamilyChangesDuringMoveOrResizeAreRefusedWithoutChangingTheGestureHistory( bool resize, string command, string? key, string expected )
    {
        var config = new AppConfig { Keybindings = new AppConfig( ).Keybindings.Add( new( "style.cycle-font-family-previous" ), ["Ctrl+Alt+J"] ) };
        var s = Start( config )
            .Command( CommandNames.EnterTextMode )
            .Press( 300, 300 )
            .Release( )
            .Text( "drag this text" )
            .Key( TestKeys.Enter )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        if ( command == CommandNames.RepeatLastObjectAction )
        {
            s
                .Command( CommandNames.SetFontFamily, expected )
                .Command( CommandNames.Undo );
        }

        var before = s.Scene;
        var undo = s.UndoCount;
        var defaultFamily = s.Session.Tools.Text.Family;
        var start = resize
            ? s
                .App.Build( )
                .Single( node => node.Key.Owner == "selection:se" )
                .Bounds.Center
            : s.App.State.Kinds.WorldBounds( before.Shapes[0], s.App.State.ShapeContext ).Center;

        s
            .Press( start.X, start.Y )
            .Move( start.X + 60, start.Y + 40 );

        Assert.True( s.App.HasGesture );
        Assert.Equal( RefusalReason.Busy, s.App.Availability( command, expected )
            .Reason );

        if ( key is not null )
        {
            s.Key( key );
        }
        else
        {
            s.Command( command, expected );
        }

        Assert.Equal( undo, s.UndoCount );
        Assert.Equal( before, s.Scene );
        Assert.Equal( defaultFamily, s.Session.Tools.Text.Family );
        Assert.Equal( "Finish the pointer interaction first", s.App.State.Notices.Text );
        if ( key is not null )
        {
            s.Key( key, pressed: false );
        }

        s.Release( );
        var dragged = s.Scene;
        Assert.NotEqual( before, dragged );
        Assert.Equal( "Sans", Assert.IsType<TextShape>( Assert.Single( dragged.Shapes ) )
            .TextStyle.Family );

        Assert.Equal( undo + 1, s.UndoCount );

        if ( key is not null )
        {
            s.Key( key );
        }
        else
        {
            s.Command( command, expected );
        }

        Assert.Equal( expected, Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) )
            .TextStyle.Family );

        Assert.Equal( expected, s.Session.Tools.Text.Family );
        Assert.Equal( undo + 2, s.UndoCount );
        var restyled = s.Scene;
        s.Command( CommandNames.Undo );
        Assert.Equal( dragged, s.Scene );
        s.Command( CommandNames.Undo );
        Assert.Equal( before, s.Scene );
        s.Command( CommandNames.Redo );
        Assert.Equal( dragged, s.Scene );
        s.Command( CommandNames.Redo );
        Assert.Equal( restyled, s.Scene );
    }

    [Fact]
    public void HeldBackspaceDeletesTheQueryUntilReleaseAndCannotResumeAfterRelease( )
    {
        var s = Start( )
            .Command( CommandNames.OpenFontPicker )
            .Text( "Code" )
            .Key( TestKeys.Backspace );

        Assert.Equal( "Cod", s.App.Router.TextInput?.Text );

        s
            .Key( TestKeys.Backspace, repeat: true )
            .Key( TestKeys.Backspace, repeat: true )
            .Key( TestKeys.Backspace, repeat: true );

        Assert.Equal( "", s.App.Router.TextInput?.Text );

        s
            .Key( TestKeys.Backspace, pressed: false )
            .Text( "Code" )
            .Key( TestKeys.Backspace, repeat: true );

        Assert.Equal( "Code", s.App.Router.TextInput?.Text );
    }

    [Fact]
    public void HeldPrintableKeysKeepEditingTheQueryUntilThePickerCloses( )
    {
        var s = Start( )
            .Command( CommandNames.OpenFontPicker )
            .Key( TestKeys.A, text: "a" )
            .Key( TestKeys.A, text: "a", repeat: true )
            .Key( TestKeys.A, text: "a", repeat: true );

        Assert.Equal( "aaa", s.App.Router.TextInput?.Text );

        s
            .Key( TestKeys.Escape )
            .Command( CommandNames.OpenFontPicker )
            .Key( TestKeys.A, text: "a", repeat: true );

        Assert.Equal( "", s.App.Router.TextInput?.Text );
    }

    [Theory]
    [InlineData( "Sans", CommandNames.CycleFontFamily, "Monospace" )]
    [InlineData( "SERIF", CommandNames.CycleFontFamily, "Sans" )]
    [InlineData( "Sans", CommandNames.CycleFontFamilyPrevious, "Serif" )]
    [InlineData( "Serif", CommandNames.CycleFontFamilyPrevious, "Monospace" )]
    [InlineData( "Outside", CommandNames.CycleFontFamily, "Sans" )]
    [InlineData( "Outside", CommandNames.CycleFontFamilyPrevious, "Sans" )]
    public void CyclingWrapsInBothDirectionsAndAnUnlistedFamilyStartsAtTheFirst( string initial, string command, string expected )
    {
        var s = Start( new AppConfig { Drawing = new( ) { FontFamily = initial } } );
        s.Command( command );
        Assert.Equal( expected, s.Session.Tools.Text.Family );
        Assert.Contains( expected, s.App.State.Notices.Text, StringComparison.Ordinal );
        Assert.Equal( 0, s.UndoCount );
    }

    [Fact]
    public void ShiftTCyclesAndConfiguredBindingsCanReplaceIt( )
    {
        var s = Start( );
        s.Key( TestKeys.ShiftT );
        Assert.Equal( "Monospace", s.Session.Tools.Text.Family );
        Assert.DoesNotContain( BindingValidation.Diagnose( new( ) ), issue => issue.Command.Value.Contains( "font", StringComparison.Ordinal ) );
        var config = new AppConfig { Keybindings = new AppConfig( ).Keybindings.Add( new( "style.cycle-font-family" ), ["Ctrl+Alt+J"] ) };
        var rebound = Start( config );
        rebound.Key( TestKeys.ShiftT );
        Assert.Equal( "Sans", rebound.Session.Tools.Text.Family );
        rebound.Key( TestKeys.CtrlAltJ );
        Assert.Equal( "Monospace", rebound.Session.Tools.Text.Family );
    }

    [Fact]
    public void ReloadingTheCycleKeepsTheRuntimeFamilyAndAnEmptyOrSingleEntryListIsSafe( )
    {
        var s = Start( )
            .Command( CommandNames.SetFontFamily, "Code Face" );

        s.App.ApplyConfiguration( new AppConfig { Drawing = new( ) { FontCycle = ["Serif"] } } );
        Assert.Equal( "Code Face", s.Session.Tools.Text.Family );
        s.Command( CommandNames.CycleFontFamilyPrevious );
        Assert.Equal( "Serif", s.Session.Tools.Text.Family );
        s.Command( CommandNames.CycleFontFamily );
        Assert.Equal( "Serif", s.Session.Tools.Text.Family );
        Assert.Equal( 0, s.UndoCount );
        s.App.ApplyConfiguration( new AppConfig { Drawing = new( ) { FontCycle = [] } } );
        s.Command( CommandNames.CycleFontFamily );
        Assert.Equal( "Serif", s.Session.Tools.Text.Family );
        Assert.Equal( "No fonts configured to cycle through", s.App.State.Notices.Text );
    }

    [Fact]
    public void AFontChoiceChangesSelectedTextAndNotesAndFutureTextAsOneUndoStep( )
    {
        var s = TextAndNote( );
        var before = s.Scene;
        var undo = s.UndoCount;
        s.Command( CommandNames.SetFontFamily, "Code Face" );
        Assert.Equal( "Code Face", s.Session.Tools.Text.Family );
        Assert.Equal( undo + 1, s.UndoCount );
        Assert.All( s.Scene.Shapes, shape => Assert.Equal( "Code Face", (( TextShape ) shape).TextStyle.Family ) );
        Assert.Equal( before.Shapes.Select( shape => shape.Id ), s.Scene.Shapes.Select( shape => shape.Id ) );
        s.Command( CommandNames.Undo );
        Assert.Equal( before, s.Scene );
        s.Command( CommandNames.Redo );
        Assert.All( s.Scene.Shapes, shape => Assert.Equal( "Code Face", (( TextShape ) shape).TextStyle.Family ) );
        s
            .Command( CommandNames.EnterTextMode )
            .Press( 500, 300 )
            .Release( )
            .Text( "next" )
            .Key( TestKeys.Enter );

        Assert.Equal( "Code Face", (( TextShape ) s.Scene.Shapes[^1]).TextStyle.Family );
    }

    [Fact]
    public void MixedSelectionCyclesOnceFromTheFirstTextAndSkipsLockedText( )
    {
        var s = TextAndNote( );
        s.Key( TestKeys.Escape );
        var last = s.Scene.Shapes[^1];
        var bounds = s.App.State.Kinds.WorldBounds( last, s.App.State.ShapeContext );
        s
            .Press( bounds.Center.X, bounds.Center.Y )
            .Release( )
            .Command( CommandNames.SetFontFamily, "Serif" )
            .Command( CommandNames.LockSelection )
            .Command( CommandNames.SelectAllObjects );

        var undo = s.UndoCount;
        s.Command( CommandNames.CycleFontFamily );
        Assert.Equal( undo + 1, s.UndoCount );
        Assert.Equal( "Monospace", (( TextShape ) s.Scene.Shapes[0]).TextStyle.Family );
        Assert.Equal( "Serif", (( TextShape ) s.Scene.Shapes[1]).TextStyle.Family );
        Assert.Contains( "locked", s.App.State.Notices.Text, StringComparison.OrdinalIgnoreCase );
    }
}
