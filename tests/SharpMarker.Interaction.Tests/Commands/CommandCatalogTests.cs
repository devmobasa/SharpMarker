using System.Collections.Immutable;
using System.Globalization;
using SharpMarker.Config;

namespace SharpMarker.Interaction.Tests;

public sealed class CommandCatalogTests
{
    [Fact]
    public void EveryLegacyActionRetainsItsKeysAndCatalogOwnsPaletteAndHelp( )
    {
        var catalog = new CommandCatalog( new AppConfig( ), UiText.English.Commands, UiText.English.Drag );
        Assert.Empty( catalog.BindingIssues );
        Assert.Equal( 366, CommandSpecifications.All.Length );
        var expected = File.ReadAllLines( Path.Combine( AppContext.BaseDirectory, "Fixtures", "legacy-actions.tsv" ) );
        Assert.Equal( 124, expected.Length );
        foreach ( var line in expected )
        {
            var fields = line.Split( '\t' );
            var command = catalog.Get( fields[0] );

            // Deliberate departures from the legacy keys; most follow Wayscriber's defaults.
            var keys = fields[0] switch
            {
                "previous_scene" => string.Join( " / ", PageNavigationKeys.CurrentPrevious ),
                "next_scene" => string.Join( " / ", PageNavigationKeys.CurrentNext ),
                "delete_scene" => "Ctrl+Alt+Delete",
                "duplicate_scene" => "Ctrl+Alt+D",
                "save_annotated_screen_png" => "",
                "capture_file_region" => "Ctrl+Alt+6",
                "enter_object_eraser_mode" => "Shift+E / D",
                "toggle_click_highlights" => "Ctrl+Shift+H",
                "set_color_purple" => "",
                "open_command_palette" => "Ctrl+K / Ctrl+Shift+P",
                "capture_full_screen" => "Ctrl+Alt+F",
                "capture_clipboard_selection" => "",
                "choose_palette" => "Ctrl+Alt+Shift+C",
                "review_canvas_png" => "",
                "open_selection_properties" => "Menu / Shift+F10 / Ctrl+Alt+P",
                "choose_style_preset" => "Ctrl+Alt+Shift+P",
                "restore_deleted_scene" => "",
                "bring_selection_to_front" => "]",
                "send_selection_to_back" => "[",
                "nudge_selection_left" => "ArrowLeft / Shift+ArrowLeft / Shift+PageUp",
                "nudge_selection_right" => "ArrowRight / Shift+ArrowRight / Shift+PageDown",
                "paste_image_scene" => "Ctrl+Shift+V",
                "toggle_scene_list" => "Ctrl+Shift+B",
                "enter_pen_mode" => "F",
                "toggle_spotlight" => "Shift+F",
                "enter_highlighter_mode" => "H",
                "toggle_toolbar" => "F9 / Shift+F9",
                "cycle_toolbar_display" => "F2 / Ctrl+F9",
                "rename_scene" => "Shift+F2",
                "focus_toolbar" => "Shift+F8",
                "toggle_help" => "F1 / F10",
                _ => fields[1]
            };

            Assert.Equal( keys, string.Join( " / ", command.Specification.DefaultBindings ) );
        }

        Assert.Equal( 321, catalog.Search( "" )
            .Count );

        foreach ( var name in new[]
                 {
                     "enter_redaction_mode", "save_sanitized_copy", "redaction_secure", "redaction_blackout", "redaction_blur", "redaction_pixelate",
                     "redaction_rectangle", "redaction_ellipse", "eraser_mode_object", "eraser_mode_pixel", "toggle_eraser_mode", "enter_sticky_note_mode",
                     "note_color_yellow", "note_color_orange", "note_color_pink", "note_color_purple", "note_color_blue", "note_color_green"
                 } )
        {
            Assert.Contains( catalog.Get( name ), catalog.Search( "" ) );
        }

        Assert.All( catalog.Help( ), command => Assert.True( command.Specification.Exposure.HasFlag( CommandVisibility.Help ) ) );
        Assert.Empty( catalog.Matches( new KeyEvent( 0, KeyCode.F8, "", true, false, Modifiers.None ) ) );

        Assert.Contains( catalog.Search( "crop review" ), command => command.Name == CommandNames.ReviewCanvasPng );
        Assert.All( catalog.Search( "ctrl d" ), command => Assert.Contains( catalog.Bindings( command.Id ), binding => binding
                .Display.Split( '+' )
                .Contains( "Ctrl" ) &&
            binding
                .Display.Split( '+' )[^1]
                .StartsWith( "D", StringComparison.Ordinal ) ) );
    }

    [Theory]
    [InlineData( "toggle_toolbar", "F9" )]
    [InlineData( "cycle_toolbar_display", "Shift+F9" )]
    [InlineData( "focus_toolbar", "F8" )]
    [InlineData( "toggle_help", "F10" )]
    public void ExplicitToolbarAndHelpBindingsKeepTheirPreviousKeys( string name, string key )
    {
        var command = new CommandCatalog( new AppConfig( ), UiText.English.Commands, UiText.English.Drag ).Get( name );
        var config = new AppConfig { Keybindings = ImmutableDictionary<CommandId, ImmutableArray<string>>.Empty.Add( command.Id, [key] ) };
        var catalog = new CommandCatalog( config, UiText.English.Commands, UiText.English.Drag );
        Assert.True( KeyChordParser.TryParse( key, out var parsed, out _ ) );
        var input = new KeyEvent( 0, parsed.Chord.Key, "", true, false, parsed.Chord.Modifiers );

        Assert.Equal( command.Id, Assert.Single( catalog.Matches( input ) )
            .Id );

        Assert.Equal( key, Assert.Single( catalog.Bindings( command.Id ) )
            .Display );
    }

    [Fact]
    public void AvailabilityUsesTypedReasonsAndPreservesUserTexts( )
    {
        var catalog = new CommandCatalog( new AppConfig( ), UiText.English.Commands, UiText.English.Drag );
        var context = new CommandContext( SharpMarker.Domain.Session.Create( ), [], ( _, _ ) => Outcome.Consumed ) { UiText = UiText.English };
        Assert.Equal( RefusalReason.NoUndo, catalog
            .Get( "undo" )
            .CanRun( context )
            .Reason );

        Assert.Equal( "Nothing to redo", catalog
            .Get( "redo" )
            .CanRun( context )
            .Text );

        Assert.Equal( "Select an object first", catalog
            .Get( "delete_selected" )
            .CanRun( context )
            .Text );

        Assert.Equal( RefusalReason.NotZoomed, catalog
            .Get( "reset_zoom" )
            .CanRun( context )
            .Reason );

        Assert.Equal( RefusalReason.ToolbarDisabled, catalog
            .Get( "focus_toolbar" )
            .CanRun( context with { ToolbarEnabled = false } )
            .Reason );

        Assert.Equal( RefusalReason.CaptureDisabled, catalog
            .Get( "capture_full_screen" )
            .CanRun( context with { CaptureEnabled = false } )
            .Reason );

        Assert.Equal( RefusalReason.TextInput, catalog
            .Get( "delete_selected" )
            .CanRun( context with { TextInput = true } )
            .Reason );

        Assert.True( catalog
            .Get( "increase_font_size" )
            .CanRun( context with { TextInput = true } )
            .Available );
    }

    [Fact]
    public void ConfiguredFirstClaimantWinsEmptyUnbindsAndInvalidChordsAreReported( )
    {
        var defaults = new CommandCatalog( new AppConfig( ), UiText.English.Commands, UiText.English.Drag );
        var pen = defaults.Get( "enter_pen_mode" ).Id;

        var undo = defaults.Get( "undo" ).Id;

        var redo = defaults.Get( "redo" ).Id;

        var config = new AppConfig
        {
            Keybindings = ImmutableDictionary<CommandId, ImmutableArray<string>>
                .Empty.Add( pen, ["Ctrl+Z", "garbage"] )
                .Add( undo, ["Ctrl+Z"] )
                .Add( redo, [] ),
            KeybindingOrder = [pen, undo, redo]
        };

        var catalog = new CommandCatalog( config, UiText.English.Commands, UiText.English.Drag );
        var key = new KeyEvent( 1, KeyCode.Z, "", true, false, Modifiers.Ctrl );
        Assert.Equal( pen, Assert.Single( catalog.Matches( key ) )
            .Id );

        Assert.Empty( catalog.Bindings( undo ) );
        Assert.Empty( catalog.Bindings( redo ) );
        Assert.Equal( 2, catalog.BindingIssues.Length );
        Assert.Empty( catalog.Matches( key with { Repeat = true } ) );
        Assert.NotEmpty( catalog.Matches( new KeyEvent( 2, KeyCode.ArrowLeft, "", true, true, Modifiers.None ) ) );
    }

    [Fact]
    public void UnorderedClaimsGoToTheSameCommandInEveryCulture( )
    {
        var defaults = new CommandCatalog( new AppConfig( ), UiText.English.Commands, UiText.English.Drag );
        var pen = defaults.Get( "enter_pen_mode" ).Id;

        var zoomIn = defaults.Get( "zoom.zoom-in" ).Id;

        var config = new AppConfig
        {
            Keybindings = ImmutableDictionary<CommandId, ImmutableArray<string>>
                .Empty.Add( zoomIn, ["Ctrl+Alt+Shift+J"] )
                .Add( pen, ["Ctrl+Alt+Shift+J"] )
        };

        Assert.True( KeyChordParser.TryParse( "Ctrl+Alt+Shift+J", out var parsed, out _ ) );
        var key = new KeyEvent( 1, parsed.Chord.Key, "", true, false, parsed.Chord.Modifiers );
        var culture = CultureInfo.CurrentCulture;
        try
        {
            // Estonian collation sorts z between s and t, so a culture-sensitive order would give the chord to Zoom in.
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo( "et-EE" );
            var catalog = new CommandCatalog( config, UiText.English.Commands, UiText.English.Drag );
            Assert.Equal( pen, Assert.Single( catalog.Matches( key ) )
                .Id );

            Assert.Empty( catalog.Bindings( zoomIn ) );
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void DefaultChordGroupRunsFirstAvailableAndConfiguredClaimStillWins( bool typing )
    {
        var defaults = new CommandCatalog( new AppConfig( ), UiText.English.Commands, UiText.English.Drag );
        var previous = defaults.Get( "previous_scene" ).Id;

        var next = defaults.Get( "next_scene" ).Id;

        var time = new SharpMarker.TestSupport.ManualTimeProvider( );
        var app = new InteractionController( new AppConfig( ), time, new SharpMarker.TestSupport.TestTextLayout( ), new( 800, 600 ),
            chordGroups: [new( "Ctrl+G", [previous, next] )] );

        app.Execute( "new_scene" );
        app.Execute( "previous_scene" );
        if ( typing )
        {
            app.Execute( "enter_text_mode" );
            app.Handle( new PointerButton( 0, new( 300, 300 ), MouseButton.Left, true, Modifiers.None ) );
            app.Handle( new PointerButton( 0, new( 300, 300 ), MouseButton.Left, false, Modifiers.None ) );
            app.Handle( new TextCommit( 0, "Keep this", 0, 0 ) );
            Assert.NotNull( app.Router.TextInput );
        }

        app.Handle( new KeyEvent( time.GetTimestamp( ), KeyCode.G, "", true, false, Modifiers.Ctrl ) );
        Assert.Equal( "Page 2", app.State.Scene.Name );
        Assert.NotEqual( "Already at the first page", app.State.Notices.Text );
        Assert.Equal( 2, app.Commands.Matches( new( 0, KeyCode.G, "", true, false, Modifiers.Ctrl ) )
            .Count );

        var config = new AppConfig { Keybindings = ImmutableDictionary<CommandId, ImmutableArray<string>>.Empty.Add( previous, ["Ctrl+G"] ) };
        var catalog = new CommandCatalog( config, UiText.English.Commands, UiText.English.Drag, [new( "Ctrl+G", [previous, next] )] );
        Assert.Equal( previous, Assert.Single( catalog.Matches( new( 0, KeyCode.G, "", true, false, Modifiers.Ctrl ) ) )
            .Id );
    }
}
