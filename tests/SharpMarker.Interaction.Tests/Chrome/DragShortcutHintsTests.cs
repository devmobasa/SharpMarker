using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class DragShortcutHintsTests
{
    private const KeyCode ControlLeft = ( KeyCode ) 0xffe3;

    private const KeyCode ShiftLeft = ( KeyCode ) 0xffe1;

    [Fact]
    public void FullHelpIncludesTheConfiguredToolDragEvenWithoutAKey( )
    {
        var s = Scenario.Start( size: new( 1280, 800 ) ).Command( CommandNames.ToggleHelp ).Text( "Arrow tool" );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Arrow tool", Shortcut: "Ctrl+Shift + drag" } );
    }

    [Fact]
    public void GroupedToolHintRestoresItsOriginalIconOnRelease( )
    {
        var s = Scenario.Start( size: new( 1280, 800 ) ).Move( 600, 450 );
        var before = ( WidgetVisual ) s.App.Build( ).Single( node => node.Key.Owner == "toolbar:shapes" ).Payload;
        s.Move( 600, 450, Modifiers.Ctrl );
        var held = ( WidgetVisual ) s.App.Build( ).Single( node => node.Key.Owner == "toolbar:shapes" ).Payload;
        Assert.True( held.Checked );
        Assert.Equal( "tool.rectangle", held.IconKey );
        s.Move( 600, 450 );
        var after = ( WidgetVisual ) s.App.Build( ).Single( node => node.Key.Owner == "toolbar:shapes" ).Payload;
        Assert.Equal( before.IconKey, after.IconKey );
        Assert.Equal( before.Checked, after.Checked );
    }

    [Fact]
    public void BadgeChangesWithoutPointerMotionWhenModifiersChange( )
    {
        var s = Scenario.Start( size: new( 1280, 800 ) ).Move( 600, 450 );
        Assert.True( s.App.Handle( new KeyEvent( 0, ControlLeft, "", true, false, Modifiers.Ctrl ) ).Handled );
        Assert.Equal( "tool.rectangle", (( WidgetVisual ) Badge( s )!.Payload).IconKey );
        Assert.True( s.App.Handle( new KeyEvent( 0, ShiftLeft, "", true, false, Modifiers.Ctrl | Modifiers.Shift ) ).Handled );
        Assert.Equal( "tool.arrow", (( WidgetVisual ) Badge( s )!.Payload).IconKey );
        Assert.True( s.App.Handle( new KeyEvent( 0, ShiftLeft, "", false, false, Modifiers.Ctrl ) ).Handled );
        Assert.Equal( "tool.rectangle", (( WidgetVisual ) Badge( s )!.Payload).IconKey );
        Assert.True( s.App.Handle( new KeyEvent( 0, ControlLeft, "", false, false, Modifiers.None ) ).Handled );
        Assert.Null( Badge( s ) );
    }

    [Fact]
    public void AModifierCannotInventACanvasPointerBeforeThePointerArrives( )
    {
        var s = Scenario.Start( size: new( 1280, 800 ) );
        s.Send( new KeyEvent( 0, ControlLeft, "", true, false, Modifiers.Ctrl ) );
        Assert.Null( Badge( s ) );
    }

    [Theory]
    [InlineData( "tool.line", "Shift + drag" )]
    [InlineData( "tool.arrow", "Ctrl+Shift + drag" )]
    [InlineData( "tool.rectangle", "Ctrl + drag" )]
    [InlineData( "tool.ellipse", "Tab + drag" )]
    public void HintsResolveDefaultGesturesForTheTool( string command, string expected ) =>
        Assert.Equal( [expected], ToolDragShortcuts.ForCommand( new( ), new( command ), UiText.English.Drag.Shortcuts ) );

    [Fact]
    public void HintsResolveInheritedOverridesAndBothMouseButtons( )
    {
        var drawing = new DrawingConfig
        {
            ShiftDragTool = DragTool.Arrow,
            DragTools = new( )
            {
                Left = new( ) { CtrlShiftDragTool = DragTool.Line },
                Right = new( ) { DragTool = DragTool.Arrow, CtrlDragTool = DragTool.Arrow },
                Middle = new( ) { TabDragTool = DragTool.Arrow }
            }
        };

        Assert.Equal( ["Right drag", "Shift + drag", "Ctrl + Right drag", "Tab + Middle drag"],
            ToolDragShortcuts.ForCommand( drawing, new( "tool.arrow" ), UiText.English.Drag.Shortcuts ) );
        Assert.Equal( ["Ctrl+Shift + drag"], ToolDragShortcuts.ForCommand( drawing, new( "tool.line" ), UiText.English.Drag.Shortcuts ) );
        Assert.Equal( ["右键拖动", "Shift + 拖动", "Ctrl + 右键拖动", "Tab + 中键拖动"],
            ToolDragShortcuts.ForCommand( drawing, new( "tool.arrow" ), UiText.SimplifiedChinese.Drag.Shortcuts ) );
    }

    [Fact]
    public void RecorderWrapsEveryConfiguredGestureInsideTheCard( )
    {
        var button = new DragButtonConfig
        {
            DragTool = DragTool.Arrow,
            ShiftDragTool = DragTool.Arrow,
            CtrlDragTool = DragTool.Arrow,
            CtrlShiftDragTool = DragTool.Arrow,
            TabDragTool = DragTool.Arrow
        };
        var config = new AppConfig { Drawing = new( ) { DragTools = new( ) { Left = button, Right = button, Middle = button } } };
        var s = OpenArrow( config );
        var frame = s.App.Build( );
        var card = frame.Single( node => node.Key.Owner == "shortcut-capture" ).Bounds;
        var chips = frame.Where( node => node.Key.Owner == "shortcut-capture:drag-chip" ).ToArray( );
        Assert.Equal( 15, chips.Length );
        Assert.Equal( 15, chips.Select( chip => (( WidgetVisual ) chip.Payload).Label ).Distinct( ).Count( ) );
        Assert.All( chips, chip => Assert.True( card.Contains( chip.Bounds.Center ) ) );
    }

    [Theory]
    [InlineData( false, "Now: no key · Ctrl+Shift + drag draws one" )]
    [InlineData( true, "Now: F7" )]
    public void RecorderExplainsOneShotDrawingWithAndWithoutAKey( bool bound, string expected )
    {
        var config = new AppConfig( );
        if ( bound )
        {
            config = config with { Keybindings = config.Keybindings.SetItem( new( "tool.arrow" ), ["F7"] ) };
        }

        var s = OpenArrow( config );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "shortcut-capture:line" &&
            node.Key.Local == 1 && (( WidgetVisual ) node.Payload).Label == expected );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "shortcut-capture:drag-chip" &&
            (( WidgetVisual ) node.Payload).Label == "Ctrl+Shift + drag" );
    }

    [Fact]
    public void KeyboardDragChoiceIsStagedCancelledOrSavedWithTheDisplacedToolNamed( )
    {
        var s = OpenArrow( );
        var original = s.App.State.Config;
        s.Key( TestKeys.Tab ).Key( TestKeys.ArrowLeft );
        Assert.Same( original, s.App.State.Config );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Ctrl + drag: Arrow · replaces Rectangle" } );
        s.Key( TestKeys.Escape );
        Assert.Same( original, s.App.State.Config );
        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );

        s.Key( TestKeys.CtrlE ).Key( TestKeys.Tab ).Key( TestKeys.ArrowLeft ).Key( TestKeys.Enter );
        var saved = Assert.Single( s.Effects.OfType<SaveConfiguration>( ) ).Config;
        Assert.Equal( DragTool.Arrow, saved.Drawing.LeftDragBinding( DragModifier.Ctrl ).Tool );
        Assert.Equal( DragTool.Pen, saved.Drawing.LeftDragBinding( DragModifier.CtrlShift ).Tool );
        Assert.Equal( "Ctrl + drag: Arrow · replaces Rectangle", s.App.State.Notices.Text );
        Assert.DoesNotContain( "shortcut-capture", s.Surfaces );
    }

    [Fact]
    public void PointerCanChooseNoneAndApplyWithoutRecordingAKey( )
    {
        var s = OpenArrow( );
        ClickDrag( s, 2 );
        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );
        ClickDrag( s, 8 );
        var saved = Assert.Single( s.Effects.OfType<SaveConfiguration>( ) ).Config;
        Assert.DoesNotContain( DragShortcutBindings.ForTool( saved.Drawing, DragTool.Arrow ), binding => binding.Button == "left" );
        Assert.False( saved.Keybindings.ContainsKey( new( "tool.arrow" ) ) );
    }

    [Theory]
    [InlineData( Modifiers.Shift, false, "tool.line" )]
    [InlineData( Modifiers.Ctrl, false, "tool.rectangle" )]
    [InlineData( Modifiers.Ctrl | Modifiers.Shift, false, "tool.arrow" )]
    [InlineData( Modifiers.None, true, "tool.ellipse" )]
    public void BadgeTracksTheEffectiveModifierAndDisappearsWhenReleasedOrDrawingStarts( Modifiers mods, bool tab, string icon )
    {
        var s = Scenario.Start( size: new( 1280, 800 ) ).Move( 600, 450, mods );
        if ( tab )
        {
            s.Key( TestKeys.Tab );
        }

        var badge = Badge( s );
        Assert.NotNull( badge );
        Assert.Equal( NodeLayer.Presentation, badge.Key.Layer );
        Assert.Equal( icon, (( WidgetVisual ) badge.Payload).IconKey );
        s.Press( 600, 450, mods );
        Assert.Null( Badge( s ) );
        s.Move( 650, 480, mods ).Release( mods );
        Assert.NotNull( Badge( s ) );
        if ( tab )
        {
            s.Key( TestKeys.Tab, pressed: false );
        }

        s.Move( 650, 480 );
        Assert.Null( Badge( s ) );
    }

    [Fact]
    public void BadgeAndToolbarHighlightUseLiveColourAndIgnoreTheSeparateHoldHintsSetting( )
    {
        var config = Scenario.StillToolbar( );
        config = config with
        {
            Overlay = config.Overlay with { HoldHints = false },
            Drawing = config.Drawing with { DragTools = new( ) { Left = new( ) { CtrlShiftDragColor = "#123456" } } }
        };
        var s = Scenario.Start( config, size: new( 1280, 800 ) ).Move( 600, 450, Modifiers.Ctrl | Modifiers.Shift );
        Assert.Equal( new Rgba( 18, 52, 86 ), (( WidgetVisual ) Badge( s )!.Payload).Color );
        Assert.Contains( s.App.Build( ), node => node.Key.Layer == NodeLayer.Chrome &&
            node.Payload is WidgetVisual { IconKey: "tool.arrow", Checked: true } );
        s.Move( 600, 450 );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Layer == NodeLayer.Chrome &&
            node.Payload is WidgetVisual { IconKey: "tool.arrow", Checked: true } );
    }

    [Theory]
    [InlineData( "off" )]
    [InlineData( "same-tool" )]
    [InlineData( "select" )]
    [InlineData( "typing" )]
    [InlineData( "passthrough" )]
    [InlineData( "modal" )]
    [InlineData( "eyedropper" )]
    [InlineData( "hide-presentation" )]
    [InlineData( "chrome" )]
    [InlineData( "floating-chrome" )]
    [InlineData( "away" )]
    [InlineData( "alt" )]
    public void BadgeOnlyShowsWhereTheDragWouldDraw( string blocked )
    {
        var config = Scenario.StillToolbar( );
        if ( blocked == "off" )
        {
            config = config with { Drawing = config.Drawing with { DragToolHints = false } };
        }

        var s = Scenario.Start( config, size: new( 1280, 800 ) ).Move( 600, 450, Modifiers.Ctrl | Modifiers.Shift );
        if ( blocked != "off" )
        {
            Assert.NotNull( Badge( s ) );
        }

        BlockHint( s, blocked );
        Assert.Null( Badge( s ) );
    }

    private static void BlockHint( Scenario s, string blocked )
    {
        switch ( blocked )
        {
            case "same-tool":
                s.Command( CommandNames.EnterArrowMode );

                break;
            case "select":
                s.Command( CommandNames.EnterSelectMode );

                break;
            case "typing":
                s.Command( CommandNames.EnterTextMode ).Press( 600, 450 ).Release( ).Text( "hello" );
                s.Move( 600, 450, Modifiers.Ctrl | Modifiers.Shift );

                break;
            case "passthrough":
                s.App.PassthroughSupported = true;
                s.Command( CommandNames.TogglePassthrough );
                Assert.True( s.App.Passthrough );

                break;
            case "modal":
                s.Key( TestKeys.CtrlK );

                break;
            case "eyedropper":
                s.Command( CommandNames.PickScreenColor );
                Assert.Contains( TestSurfaceNames.Eyedropper, s.Surfaces );

                break;
            case "hide-presentation":
                s.App.State.Surfaces.Push( new QuietSurface( ) );

                break;
            case "chrome":
                var toolbar = s.App.Build( ).First( node => node.Key.Owner.StartsWith( "toolbar:", StringComparison.Ordinal ) ).Bounds;
                s.Move( toolbar.Center.X, toolbar.Center.Y, Modifiers.Ctrl | Modifiers.Shift );

                break;
            case "floating-chrome":
                s.Command( CommandNames.ToggleStatusBar );
                var badge = s.App.Build( ).First( node => node.Key.Owner == "board-badge" );
                var badgeBounds = badge.Bounds.Translate( badge.Offset );
                s.Move( badgeBounds.Center.X, badgeBounds.Center.Y, Modifiers.Ctrl | Modifiers.Shift );

                break;
            case "away":
                s.Send( new PointerLeft( 0 ) );

                break;
            case "alt":
                s.Move( 600, 450, Modifiers.Ctrl | Modifiers.Shift | Modifiers.Alt );

                break;
        }
    }

    private static Scenario OpenArrow( AppConfig? config = null ) => Scenario.Start( config, size: new( 1280, 800 ) )
        .Key( TestKeys.CtrlK ).Text( "Arrow tool" ).Key( TestKeys.CtrlE );

    private static DisplayNode? Badge( Scenario s ) => s.App.Build( ).SingleOrDefault( node => node.Key.Owner == "drag-tool:badge" );

    private static void ClickDrag( Scenario s, int index )
    {
        var point = s.App.Build( ).Single( node => node.Key.Owner == "shortcut-capture:drag-choice" && node.Key.Local == index ).Bounds.Center;
        s.Press( point.X, point.Y ).Release( );
    }

    private sealed class QuietSurface : ISurface
    {
        public SurfaceId Id => new( "quiet-surface" );

        public SurfaceTraits Traits => SurfaceTraits.HidePresentation | SurfaceTraits.HitTransparent;

        public bool WantsKeys => false;

        public bool Contains( Point2 point ) => false;

        public Claim ClaimPointer( Point2 point, MouseButton? button ) => Claim.None;

        public Outcome Handle( InputEvent input ) => Outcome.Ignored;

        public void Build( DisplayListBuilder builder, LayoutContext layout )
        {
        }

        public long? NextDeadline( long now ) => null;
    }
}
