using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class OnboardingTests
{
    /// <summary>A tip waiting behind help for Help's key is dropped when that key closes help: it is known.</summary>
    [Fact]
    public void UsingTheKeyDropsATipWaitingForIt( )
    {
        var s = Coached( );
        for ( var run = 0; run < 3; run++ )
        {
            Click( s, StatusPart( s, StatusAction.Help ) );
            if ( run < 2 )
            {
                s.Key( TestKeys.Escape );
            }
        }

        Assert.Contains( TestSurfaceNames.Help, s.Surfaces );
        s.Key( TestKeys.F1 );

        Assert.DoesNotContain( TestSurfaceNames.Help, s.Surfaces );
        Assert.Null( Tip( s ) );
    }

    /// <summary>An exit refused, as just after typing, does not hide the overlay, so the last step stays.</summary>
    [Fact]
    public void ARefusedExitDoesNotFinishTheTour( )
    {
        var s = Scenario.Start( size: Screen );
        s.App.ConfigureOnboarding( new( ) { Step = 4 } );
        s
            .Command( CommandNames.EnterTextMode )
            .Press( 300, 500 )
            .Release( )
            .Text( "note" )
            .Key( TestKeys.Escape );

        s.Key( TestKeys.CtrlQ );

        Assert.Equal( "Text kept · wait a moment before closing", s.App.State.Notices.Text );
        Assert.Equal( "Hide and come back", Card( s )!.Title );
    }

    /// <summary>Shift+Escape skips the tour while a text is being typed, and the text stays open.</summary>
    [Fact]
    public void ShiftEscapeSkipsTheTourWhileTyping( )
    {
        var s = Scenario.Start( size: Screen );
        s.App.ConfigureOnboarding( new( ) { Step = 2 } );

        s
            .Command( CommandNames.EnterTextMode )
            .Press( 300, 500 )
            .Release( )
            .Text( "note" );

        s.Key( TestKeys.ShiftEscape );

        Assert.Null( Card( s ) );
        Assert.Equal( TourProgress.Skipped, Saved( s )
            .Tour );

        Assert.NotNull( s.App.State.Surfaces.Items.FirstOrDefault( surface => surface.TextInput is not null ) );
    }

    /// <summary>The card shows the key a reload gives a task's command, even with nothing else about the card changed.</summary>
    [Fact]
    public void TheCardShowsAReloadedKey( )
    {
        var s = Toured( );
        Assert.Equal( "Ctrl+Z", Card( s )!.Tasks[1].Key );

        s.App.ApplyConfiguration( new AppConfig
        {
            Keybindings =
                System.Collections.Immutable.ImmutableDictionary<CommandId, System.Collections.Immutable.ImmutableArray<string>>.Empty.Add(
                    new( "edit.undo" ), ["Ctrl+Alt+Z"] )
        } );

        Assert.Equal( "Ctrl+Alt+Z", Card( s )!.Tasks[1].Key );
    }

    /// <summary>A colour and a size kept on the text being typed meet their goals, as on a selection.</summary>
    [Fact]
    public void ColourAndSizeKeptOnTheTextBeingTypedMeetTheirGoals( )
    {
        var s = Scenario.Start( size: Screen );
        s.App.ConfigureOnboarding( new( ) { Step = 1, Goals = ["Draw", "Undo"] } );
        s
            .Command( CommandNames.EnterTextMode )
            .Press( 300, 500 )
            .Release( )
            .Text( "note" );

        var colour = s.App.BeginStyleEdit( )!;
        colour.Preview( "stroke", new PropertyValue.Color( new Rgba( 20, 140, 60 ) ) );
        colour.Commit( );
        Assert.True( Card( s )!.Tasks[0].Done );
        var size = s.App.BeginStyleEdit( )!;
        size.Preview( "fontSize", new PropertyValue.Number( 40 ) );
        size.Commit( );

        Assert.Equal( "Menus where you point", Card( s )!.Title );
    }

    /// <summary>
    /// A note's colour and a fill are colours too: on the note being typed, on a selected shape, as a tool's default or chosen for the next
    /// note, each meets the colour goal.
    /// </summary>
    [Fact]
    public void ANoteColourOrAFillMeetsTheColourGoal( )
    {
        var note = Scenario.Start( size: Screen );
        note.App.ConfigureOnboarding( new( ) { Step = 1, Goals = ["Draw", "Undo"] } );
        note
            .Command( CommandNames.EnterStickyNoteMode )
            .Press( 300, 500 )
            .Release( )
            .Text( "note" );

        note.Command( CommandNames.NoteColorBlue );

        Assert.True( Card( note )!.Tasks[0].Done );

        var fill = Scenario.Start( size: Screen );
        fill.App.ConfigureOnboarding( new( ) { Step = 1, Goals = ["Draw", "Undo"] } );
        fill
            .Command( CommandNames.EnterRectangleMode )
            .Press( 300, 500 )
            .Move( 400, 560 )
            .Release( );

        fill
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.SetSelectionFill, new Rgba( 20, 140, 60 ) );

        Assert.True( Card( fill )!.Tasks[0].Done );

        var defaults = Scenario.Start( size: Screen );
        defaults.App.ConfigureOnboarding( new( ) { Step = 1, Goals = ["Draw", "Undo"] } );
        defaults
            .Command( CommandNames.EnterRectangleMode )
            .Command( CommandNames.SetDrawingFill, new Rgba( 20, 140, 60 ) );

        Assert.True( Card( defaults )!.Tasks[0].Done );

        var next = Scenario.Start( size: Screen );
        next.App.ConfigureOnboarding( new( ) { Step = 1, Goals = ["Draw", "Undo"] } );
        next.Command( CommandNames.NoteColorBlue );
        Assert.True( Card( next )!.Tasks[0].Done );
    }

    /// <summary>A pasted object is drawing too, as a stroke is.</summary>
    [Fact]
    public void APasteMeetsDraw( )
    {
        var s = Toured( )
            .Command( CommandNames.PasteShapes );

        var shape = new RectangleShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 300, 500 ), 0 ),
            Size = new( 100, 50 ),
            Style = s.Session.Tools.StyleFor( Tool.Rectangle )
        };

        s.Complete( Assert.Single( s.Effects.OfType<ReadPaste>( ) ), new PastedShapes( s.Scene.Id, [shape], [], "shapes" ) );

        Assert.True( Card( s )!.Tasks[0].Done );
    }

    /// <summary>Undo all, step by step meets Undo with its first step back.</summary>
    [Fact]
    public void UndoAllStepByStepMeetsUndo( )
    {
        var s = Toured( );
        Draw( s );
        Draw( s );

        s
            .Command( CommandNames.UndoAllDelayed )
            .Advance( 700 );

        Assert.Equal( "Colour and size", Card( s )!.Title );
    }

    /// <summary>
    /// Hints turned off stop a tour that started by itself and close a tip; turned on again, the tour comes back where it was. A replayed
    /// tour runs regardless of them.
    /// </summary>
    [Fact]
    public void TheHintsSettingStartsAndStopsTheTour( )
    {
        var s = Toured( );
        Draw( s );
        s.App.ApplyConfiguration( new AppConfig { Overlay = new( ) { OnboardingHints = false } } );
        Assert.Null( Card( s ) );

        s.App.ApplyConfiguration( new AppConfig( ) );
        Assert.True( Card( s )!.Tasks[0].Done );

        s.App.ApplyConfiguration( new AppConfig { Overlay = new( ) { OnboardingHints = false } } );
        s.Command( CommandNames.ReplayTour );
        s.App.ApplyConfiguration( new AppConfig { Overlay = new( ) { OnboardingHints = false } } );
        Assert.NotNull( Card( s ) );

        var coached = Coached( );
        Streak( coached );
        coached.App.ApplyConfiguration( new AppConfig { Overlay = new( ) { OnboardingHints = false } } );
        Assert.Null( Tip( coached ) );
    }

    /// <summary>A tip waiting for a key that a reload has taken away is dropped rather than shown empty.</summary>
    [Fact]
    public void ATipWhoseKeyIsTakenAwayPointsToThePaletteInstead( )
    {
        var s = Coached( );
        for ( var run = 0; run < 3; run++ )
        {
            Click( s, StatusPart( s, StatusAction.Help ) );
            if ( run < 2 )
            {
                s.Key( TestKeys.Escape );
            }
        }

        s.App.ApplyConfiguration( new AppConfig
        {
            Keybindings =
                System.Collections.Immutable.ImmutableDictionary<CommandId, System.Collections.Immutable.ImmutableArray<string>>.Empty.Add(
                    new( "present.toggle-help" ), [] )
        } );

        s.Key( TestKeys.Escape );

        Assert.DoesNotContain( TestSurfaceNames.Help, s.Surfaces );
        Assert.Equal( "Tip: press Ctrl+K and type Help", Tip( s ) );
    }

    /// <summary>An undo that only cancels a stroke under way takes nothing back from history, so it does not count.</summary>
    [Fact]
    public void AnUndoThatOnlyCancelsAStrokeDoesNotCount( )
    {
        var s = Toured( );
        Draw( s );
        s
            .Press( 300, 600 )
            .Move( 360, 640 );

        var steps = s.UndoCount;

        s.Command( CommandNames.Undo );

        Assert.Equal( steps, s.UndoCount );
        Assert.Equal( ("Draw, then undo", false), (Card( s )!.Title, Card( s )!.Tasks[1].Done) );
    }

    /// <summary>Shift+Escape skips the tour during a playback too, stopping the playback as any key does.</summary>
    [Fact]
    public void ShiftEscapeSkipsTheTourDuringAPlayback( )
    {
        var s = Toured( );
        Draw( s );
        Draw( s );
        s.Command( CommandNames.ReplayDrawing );

        s.Key( TestKeys.ShiftEscape );

        Assert.Null( Card( s ) );
        Assert.Equal( TourProgress.Skipped, Saved( s )
            .Tour );
    }

    /// <summary>On a short output the card moves up and gives up its text first, so its tasks and buttons stay on the output.</summary>
    [Fact]
    public void ACardOnAShortOutputKeepsItsButtons( )
    {
        var s = Scenario.Start( size: new( 800, 240 ) );
        s.App.ConfigureOnboarding( new( ) );

        var panel = Card( s )!.Panel;

        Assert.InRange( panel.Top, 0, 240 );
        Assert.InRange( TourCardLayout.NextBox( panel )
            .Bottom, 0, 240 );

        Assert.InRange( TourCardLayout.SkipBox( panel )
            .Bottom, 0, 240 );
    }

    /// <summary>On an output narrower than the card, it narrows to fit across it, and Next and Skip tour stay on it, apart, and work.</summary>
    [Fact]
    public void ACardOnANarrowOutputKeepsItsButtonsOnIt( )
    {
        var s = Scenario.Start( size: new( 220, 600 ) );
        s.App.ConfigureOnboarding( new( ) );

        var panel = Card( s )!.Panel;
        var (next, skip) = (TourCardLayout.NextBox( panel ), TourCardLayout.SkipBox( panel ));

        Assert.True( panel is { Left: >= 0, Right: <= 220 }, $"The card spans {panel.Left} to {panel.Right}" );
        Assert.True( skip.Left >= 0 && skip.Bottom < next.Top && next.Right <= 220,
            $"Skip spans {skip.Left} to {skip.Right}, Next {next.Left} to {next.Right}" );

        Click( s, next );
        Assert.Equal( "Colour and size", Card( s )!.Title );
    }

    /// <summary>A right-click on an object opens its own actions, which the card's text names: the menu task is done.</summary>
    [Fact]
    public void RightClickingAnObjectOpensAMenuForTheTour( )
    {
        var s = Toured( );
        Draw( s );
        s
            .Key( TestKeys.CtrlZ )
            .Command( CommandNames.SetColorBlue )
            .Command( CommandNames.IncreaseThickness );

        s
            .Command( CommandNames.EnterRectangleMode )
            .Press( 300, 400 )
            .Move( 400, 480 )
            .Release( )
            .Command( CommandNames.EnterSelectMode );

        Assert.Equal( "Menus where you point", Card( s )!.Title );

        ContextSurfaceTests.RightClick( s, new( 400, 440 ) );
        Assert.Contains( TestSurfaceNames.Properties, s.Surfaces );
        s.Key( TestKeys.Escape );

        Assert.Equal( "Find anything", Card( s )!.Title );
    }

    /// <summary>The ring's own key closing it is the key used: a tip waiting for that key is dropped.</summary>
    [Fact]
    public void TheRingsOwnKeyClosingItDropsItsTip( )
    {
        var config = new SharpMarker.Config.AppConfig( );
        var s = Scenario.Start( config with { Keybindings = config.Keybindings.SetItem( new( "tool.radial-menu" ), ["Alt+R"] ) }, size: Screen );
        s.App.ConfigureOnboarding( new( ) { Tour = TourProgress.Completed } );
        for ( var run = 0; run < 3; run++ )
        {
            s
                .Key( TestKeys.CtrlK )
                .Text( "radial menu" );

            var row = s
                .App.Build( )
                .First( node => node.Key.Owner == TestNodeNames.PaletteRow && node.Payload is WidgetVisual { Kind: WidgetKinds.Command } );

            s
                .Press( row.Bounds.Center.X, row.Bounds.Center.Y )
                .Release( );

            Assert.Contains( TestSurfaceNames.RadialMenu, s.Surfaces );
            s.Key( run < 2 ? TestKeys.Escape : "Alt+R" );
        }

        Assert.DoesNotContain( TestSurfaceNames.RadialMenu, s.Surfaces );
        Assert.Null( Tip( s ) );
    }
}
