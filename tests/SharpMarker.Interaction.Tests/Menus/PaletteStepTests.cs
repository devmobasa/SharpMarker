using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class PaletteStepTests( ITestOutputHelper output )
{
    [Theory]
    [InlineData( PaletteCommandNames.Board, "Boards" )]
    [InlineData( PaletteCommandNames.Page, "Pages" )]
    [InlineData( PaletteCommandNames.Preset, "Presets" )]
    [InlineData( PaletteCommandNames.Colour, "Colours" )]
    [InlineData( PaletteCommandNames.Font, "Fonts" )]
    [InlineData( PaletteCommandNames.Profile, "Colour profiles" )]
    [InlineData( PaletteCommandNames.Theme, "Interface theme" )]
    [InlineData( PaletteCommandNames.Template, "Board templates" )]
    [InlineData( PaletteCommandNames.Session, "Sessions" )]
    [InlineData( PaletteCommandNames.Layout, "Toolbar layouts" )]
    [InlineData( PaletteCommandNames.StatusPosition, "Status bar position" )]
    [InlineData( PaletteCommandNames.ZoomPosition, "Zoom pill position" )]
    [InlineData( PaletteCommandNames.HudPosition, "Input HUD position" )]
    public void EveryStepStaysInThePaletteAndBackspaceRestoresQueryAndFocus( string command, string heading )
    {
        var s = Ready( );
        var query = s.App.Commands.Get( command ).Label;
        s
            .Command( CommandNames.OpenCommandPalette )
            .Text( query );
        var focus = Focused( s ).Label;
        s.Key( TestKeys.Enter );

        Assert.Equal( ["palette"], s.Surfaces
            .Where( name => name is "palette" or "fonts" or "prompt" or "sessions" )
            .ToArray( ) );
        Assert.Contains( Rows( s ), row => row.Kind == WidgetKinds.SectionHeader && row.Label == heading );
        Assert.NotNull( Chip( s ) );
        Assert.Equal( "Choose…", Query( s ) );
        s.Key( TestKeys.Backspace );
        Assert.Null( Chip( s ) );
        Assert.Equal( query, Query( s ) );
        Assert.Equal( focus, Focused( s ).Label );
    }

    [Fact]
    public void TheChipLeavesOnlyTheQueryInTheInputMethodRectangle( )
    {
        var s = Ready( )
            .Command( CommandNames.OpenCommandPalette )
            .Text( "Interface theme" );
        var original = s.App.State.Surfaces.Items.Single( surface => surface.Id.Value == TestSurfaceNames.Palette ).TextInput!;
        s.Key( TestKeys.Enter );
        var surface = s.App.State.Surfaces.Items.Single( item => item.Id.Value == TestSurfaceNames.Palette );

        Assert.Equal( "", surface.TextInput!.Text );
        Assert.True( surface.TextInput.CursorRect.Left > original.CursorRect.Left );
        Assert.Equal( original.CursorRect.Right, surface.TextInput.CursorRect.Right );
        s.Text( "浅色" );
        Assert.Equal( "浅色", surface.TextInput.Text );
    }

    [Theory]
    [InlineData( TestKeys.CtrlK )]
    [InlineData( "outside" )]
    [InlineData( "focus-lost" )]
    public void EveryCloseRestoresChromeWithoutChangingTheSessionOrConfiguration( string close )
    {
        var s = Step( PaletteCommandNames.Theme );
        var session = s.Session;
        var config = s.App.State.Config;
        s.Key( TestKeys.End );
        Assert.True( s.App.LightChrome );
        Assert.Same( config, s.App.State.Config );
        Assert.Empty( s.Effects );

        Close( s, close );

        Assert.False( s.App.LightChrome );
        Assert.Same( session, s.Session );
        Assert.Same( config, s.App.State.Config );
        Assert.DoesNotContain( s.Effects, effect => effect is SaveConfiguration or SaveOverlayPreferences );
        Assert.DoesNotContain( TestSurfaceNames.Palette, s.Surfaces );
    }

    [Fact]
    public void EscapeReturnsFromAFilteredStepWithItsParentQueryAndFocus( )
    {
        var s = Ready( ).Command( CommandNames.OpenCommandPalette ).Text( "theme" );
        var selected = Focused( s ).Label;
        s.Key( TestKeys.Enter ).Text( "t" ).Key( TestKeys.End );
        Assert.NotNull( Chip( s ) );
        Assert.True( s.App.LightChrome );

        s.Key( TestKeys.Escape );

        Assert.Null( Chip( s ) );
        Assert.Equal( "theme", Query( s ) );
        Assert.Equal( selected, Focused( s ).Label );
        Assert.False( s.App.LightChrome );
        s.Key( TestKeys.Escape );
        Assert.DoesNotContain( TestSurfaceNames.Palette, s.Surfaces );
    }

    [Fact]
    public void ArrowingPreviewsTheThemeAndEnterWritesExactlyOneConfiguration( )
    {
        var s = Step( PaletteCommandNames.Theme );
        Assert.True( Focused( s ).Checked );
        s.Key( TestKeys.End );
        Assert.True( s.App.LightChrome );
        Assert.False( s.App.State.Config.Ui.LightChrome );
        Assert.Empty( s.Effects );
        s.Key( TestKeys.Enter );
        Assert.True( s.App.LightChrome );
        Assert.Equal( UiTheme.Light, Assert.Single( s.Effects.OfType<SaveConfiguration>( ) ).Config.Ui.Theme );
        Assert.DoesNotContain( TestSurfaceNames.Palette, s.Surfaces );
    }

    [Fact]
    public void HoverWaitsForItsDeadlineAndRepeatedMotionDoesNotPostponeIt( )
    {
        var s = Step( PaletteCommandNames.Theme );
        var light = RowNode( s, "Light" ).Bounds.Center;
        s
            .Move( light.X, light.Y )
            .Advance( 100 )
            .Move( light.X, light.Y )
            .Advance( 49 );
        Assert.False( s.App.LightChrome );
        s.Advance( 1 );
        Assert.True( s.App.LightChrome );
        s.Key( TestKeys.Escape );
        Assert.False( s.App.LightChrome );
    }

    [Theory]
    [InlineData( PaletteCommandNames.StatusPosition )]
    [InlineData( PaletteCommandNames.HudPosition )]
    [InlineData( PaletteCommandNames.ZoomPosition )]
    [InlineData( PaletteCommandNames.Layout )]
    public void PositionAndLayoutPreviewsRestoreAndCommitThroughTheirRememberedUiPath( string command )
    {
        var s = Step( command );
        var toolbar = s.App.State.Toolbar;
        var status = s.App.State.StatusBarOptions;
        var hud = s.App.State.InputHudOptions;
        s.Key( command == PaletteCommandNames.ZoomPosition ? TestKeys.Home : TestKeys.End );
        Assert.Equal( command == PaletteCommandNames.Layout, toolbar != s.App.State.Toolbar );
        Assert.Equal( command is PaletteCommandNames.StatusPosition or PaletteCommandNames.ZoomPosition, status != s.App.State.StatusBarOptions );
        Assert.Equal( command == PaletteCommandNames.HudPosition, hud != s.App.State.InputHudOptions );
        Assert.Empty( s.Effects );
        s.Key( TestKeys.Escape );
        Assert.Same( toolbar, s.App.State.Toolbar );
        Assert.Same( status, s.App.State.StatusBarOptions );
        Assert.Same( hud, s.App.State.InputHudOptions );
        s
            .Command( command )
            .Key( command == PaletteCommandNames.ZoomPosition ? TestKeys.Home : TestKeys.End )
            .Key( TestKeys.Enter );

        Assert.Single( s.Effects, effect => effect is SaveOverlayPreferences or SaveToolbar );
    }

    [Theory]
    [InlineData( CommandNames.RenameScene, "Page" )]
    [InlineData( CommandNames.RenameBoard, "Board" )]
    public void RenamePrefillsTheQueryAndConfirmsInPlace( string command, string suffix )
    {
        var s = Ready( )
            .Command( CommandNames.OpenCommandPalette )
            .Text( RenameLabel( command ) )
            .Key( TestKeys.Enter );

        var previous = command == CommandNames.RenameScene ? s.Scene.Name : s.Session.Document.ActiveBoard.Name;
        Assert.Equal( previous, Query( s ) );
        Assert.NotNull( Chip( s ) );
        s
            .Text( suffix, previous.Length )
            .Key( TestKeys.Enter );

        Assert.Equal( suffix, command == CommandNames.RenameScene ? s.Scene.Name : s.Session.Document.ActiveBoard.Name );
        Assert.DoesNotContain( "prompt", s.Surfaces );
    }

    private static string RenameLabel( string command ) => command == CommandNames.RenameScene ? "Rename page" : "Rename board";

    private static Scenario Step( string command )
    {
        var s = Ready( );
        s
            .Command( CommandNames.OpenCommandPalette )
            .Text( s.App.Commands.Get( command ).Label )
            .Key( TestKeys.Enter );

        s.Effects.Clear( );

        return s;
    }

    private static Scenario Ready( )
    {
        var config = new AppConfig
        {
            Overlay = new( ) { AnimatePalette = false },
            Toolbar = new( ) { IdleFade = false },
            Boards = new( ) { Templates = [new( ) { Id = "lecture", Name = "Lecture paper", Color = "#FFFFFF" }] },
            RenderProfiles = new( ) { Profiles = [new( ) { Id = "lecture", Name = "Lecture profile" }] }
        };
        var s = Scenario.Start( config );
        s.Command( CommandNames.NewBoard, BoardTemplates.Whiteboard with { Name = "Lecture board" } );
        s.Command( CommandNames.RenameScene, "Lecture page" );
        var style = s.Session.Tools.StyleFor( Tool.Pen ) with { Stroke = new( 255, 128, 0 ), Width = 4 };
        var preset = new ToolPreset( Guid.NewGuid( ), "Lecture ink", Tool.Pen, style, s.Session.Tools.Text );
        var slots = PresetSlots.Empty.SetItem( 0, new( Tool.Pen, preset.Style, preset.Text ) );
        s.App.ConfigureStyles( [preset], [new( "Lecture colours", [new( 255, 0, 0 ), new( 0, 0, 255 )] )], slots );
        s.App.ConfigureFonts( new( [new( "Lecture Sans" )] ) );
        s.App.ConfigureSessions( new( "Current", Recent: [new( "Lecture session", "lecture-session" )], FileOperationsAvailable: true ) );
        s.Effects.Clear( );

        return s;
    }

    private static WidgetVisual[] Rows( Scenario s ) => s.App.Build( )
        .Where( node => node.Key.Owner == TestNodeNames.PaletteRow )

            .Select( node => ( WidgetVisual ) node.Payload )
            .ToArray( );

    private static WidgetVisual Focused( Scenario s ) => Rows( s ).Single( row => row.Focused || row.Hovered );

    /// <summary>What the search field shows: the text, or the placeholder while it is empty.</summary>
    private static string Query( Scenario s )
    {
        var field = Assert.IsType<InlineTextFieldVisual>( s.App.Build( ).Single( node => node.Key.Owner == "palette:query" ).Payload );

        return field.Text.Length == 0 ? field.Placeholder : field.Text;
    }

    private static WidgetVisual? Chip( Scenario s ) => s.App.Build( )
        .Where( node => node.Key.Owner == "palette:chip" )
        .Select( node => node.Payload ).OfType<WidgetVisual>( ).SingleOrDefault( );

    private static DisplayNode RowNode( Scenario s, string label ) => s.App.Build( )
        .Single( node => node.Key.Owner == TestNodeNames.PaletteRow && node.Payload is WidgetVisual row && row.Label == label );

    private static void Close( Scenario s, string close )
    {
        if ( close == "outside" )
        {
            s
                .Press( 10, 590 )
                .Release( );
        }
        else if ( close == "focus-lost" )
        {
            s.Send( new FocusChanged( 0, true, true, false ) );
        }
        else
        {
            s.Key( close );
        }
    }
}
