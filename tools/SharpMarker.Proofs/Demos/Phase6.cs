using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using SharpMarker.Tooling;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>
/// Walks the finished Phase 6 interface with real input at several logical sizes and display scales: toolbar layouts, the live
/// colour picker, command search, the context menu, More, the micro and hidden toolbars, Properties, scenes, help, sessions and a
/// notice. Each walk keeps the compositor screenshot and the application's own reference snapshot of every step in its folder.
/// </summary>
internal static class Phase6
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, "phase6", "Capture the finished Phase 6 interface with real input at several scales.",
        [ProofOptions.AppOption], [], [NarrowOnly], Run );

    /// <summary>Checks only the 400 px viewport, at scales 2 and 5/3.</summary>
    private const string NarrowOnly = "--narrow-only";

    private static readonly JsonSerializerOptions Indented = new( ) { WriteIndented = true };

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        (int Width, int Height, double Scale)[] sizes = options.Arguments.Has( NarrowOnly )
            ? [(400, 600, 2), (400, 600, 5.0 / 3)]
            : [(1280, 720, 1), (960, 600, 2), (400, 600, 1), (1152, 648, 5.0 / 3)];

        var runs = new JsonArray( );
        foreach ( var (width, height, scale) in sizes )
        {
            runs.Add( await Walkthrough( options, width, height, scale, cancellation )
                .ConfigureAwait( false ) );
        }

        return new JsonObject { [ProtocolNames.RealInput] = true, [ToolingTokens.PropertyNames.Runs] = runs };
    }

    /// <summary>One walk through every Phase 6 surface on a <paramref name="width"/> × <paramref name="height"/> logical output.</summary>
    private static async Task<JsonObject> Walkthrough( ProofOptions options, int width, int height, double scale, CancellationToken cancellation )
    {
        var folder = $"{width}x{height}-scale-{scale.ToString( ValueFormats.RoundTrip, CultureInfo.InvariantCulture )}";
        await using var overlay = await OwnedOverlay
            .Start( options, folder, ( int ) Math.Round( width * scale ), ( int ) Math.Round( height * scale ), scale, halfPixel: scale != Math.Floor( scale ),
                cancellation )
            .ConfigureAwait( false );

        var monitor = (await overlay
                .Nested.Monitors( cancellation )
                .ConfigureAwait( false ))
            .OfType<JsonObject>( )
            .Single( item => item[ToolingTokens.PropertyNames.Name]
                                 ?.GetValue<string>( ) ==
                             ToolingTokens.TokenNames.TEST );

        Proof.Require( Math.Abs( monitor[ToolingTokens.PropertyNames.Scale]!.GetValue<double>( ) - scale ) < .001,
            "Compositor silently changed the requested display scale" );

        var config = overlay.Config( ProtocolNames.ConfigJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Overlay] = new JsonObject { [PropertyNames.DefaultMode] = "whiteboard" },
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false }
            } );

        var app = await overlay
            .Launch( "app", [
                    CliOptions.Active, CliOptions.Config, config, CliOptions.Session,
                    overlay.Private( ConfigTokens.EnvironmentNames.XDGSTATEHOME, ProtocolNames.DemoWayscriber )
                ],
                new Dictionary<string, string>
                {
                    [EnvironmentNames.WAYSCRIBERDIAGNOSTICSCALE] = scale.ToString( ValueFormats.RoundTrip, CultureInfo.InvariantCulture )
                }, cancellation: cancellation )
            .ConfigureAwait( false );

        var walk = new Walk( overlay, app, width, height, scale, cancellation );
        await walk
            .Picker( await walk
                .Layouts( )
                .ConfigureAwait( false ) )
            .ConfigureAwait( false );

        await walk
            .Menus( )
            .ConfigureAwait( false );

        await walk
            .Toolbars( )
            .ConfigureAwait( false );

        await walk
            .Properties( )
            .ConfigureAwait( false );

        await walk
            .Panels( )
            .ConfigureAwait( false );

        app.Signal( HarnessSignal.Terminate );
        Proof.Require( await app
                           .Exit( 10 )
                           .ConfigureAwait( false ) ==
                       0, "The application must exit 0 after SIGTERM" );

        var result = new JsonObject
        {
            [ProtocolNames.RealInput] = true,
            [ToolingTokens.ProtocolNames.OwnedCompositor] = true,
            [ProtocolNames.EightPixelPanelMargins] = true,
            [ProtocolNames.DisplayScale] = scale,
            [ToolingTokens.ProtocolNames.LogicalSize] = new JsonArray( width, height ),
            [ProtocolNames.AppExitCode] = 0
        };

        await File
            .WriteAllTextAsync( Path.Combine( overlay.Output, ToolingTokens.PathNames.ResultJson ), result.ToJsonString( Indented ) + "\n", cancellation )
            .ConfigureAwait( false );

        return result;
    }

    /// <summary>
    /// The steps of one walk. Pointer scripts use logical coordinates, as the UI tree does; they are scaled to the output's pixels,
    /// the space the pointer helper moves in.
    /// </summary>
    private sealed class Walk( OwnedOverlay overlay, OverlayApp app, int width, int height, double scale, CancellationToken cancellation )
    {
        /// <summary>
        /// A stroke, then Simple, Advanced and back to Regular, through the layout button or, when it does not fit, through More.
        /// Returns the regular toolbar's UI tree.
        /// </summary>
        public async Task<List<JsonObject>> Layouts( )
        {
            await Point( $"move {At( 160, 210 )}\ndown\nmove {At( 200, 250 )}\nmove {At( 270, 205 )}\nup" )
                .ConfigureAwait( false );

            var nodes = await Snapshot( "01-regular" )
                .ConfigureAwait( false );

            foreach ( var (label, name) in new[] { ("Simple", "02-simple"), ("Advanced", "03-advanced"), ("Regular", "04-regular") } )
            {
                if ( nodes.Any( node => Key( node ) == ProtocolNames.ToolbarLayout ) )
                {
                    await Click( PropertyNames.ToolbarLayout, nodes )
                        .ConfigureAwait( false );
                }
                else
                {
                    await Click( PropertyNames.ToolbarOverflow, nodes )
                        .ConfigureAwait( false );

                    await Click( PropertyNames.ToolbarPopupLayout, await Snapshot( name + CliOptions.More )
                            .ConfigureAwait( false ) )
                        .ConfigureAwait( false );
                }

                var choices = await Snapshot( name + CliOptions.Layout )
                    .ConfigureAwait( false );

                var choice = choices.FirstOrDefault( node => Label( node ) == label ) ?? throw new ProofFailure( "No layout choice " + label );
                await Click( Key( choice ), choices )
                    .ConfigureAwait( false );

                nodes = await Snapshot( name )
                    .ConfigureAwait( false );
            }

            return nodes;
        }

        /// <summary>
        /// The third palette swatch previews in the live toolbar's colour button; the button in the picker's bottom-left quarter, now
        /// Revert, then closes it.
        /// </summary>
        public async Task Picker( List<JsonObject> toolbar )
        {
            await Click( PropertyNames.ToolbarPicker, toolbar )
                .ConfigureAwait( false );

            await Click( PropertyNames.PickerPalette2, await Snapshot( "05-picker-open" )
                    .ConfigureAwait( false ) )
                .ConfigureAwait( false );

            var picker = await Snapshot( "05-picker" )
                .ConfigureAwait( false );

            Proof.Require( picker.Any( node => Key( node ) == ProtocolNames.PickerPalette0 ), "The picker must show its palette" );
            var chip = Find( picker, PropertyNames.ToolbarPicker );
            using ( var pixels = Png.Load( Path.Combine( overlay.Output, PathNames.Value05PickerPng ) ) )
            {
                var pixel = Png.Pixel( pixels, ( int ) Math.Round( (Number( chip, "Left" ) + Number( chip, "Right" )) / 2 * scale ),
                    ( int ) Math.Round( (Number( chip, "Top" ) + Number( chip, "Bottom" )) / 2 * scale ) );

                Proof.Require( (pixel.R, pixel.G, pixel.B) == (64, 156, 255),
                    "Live toolbar must follow the default palette blue preview, not " + Png.Hex( pixel ) );
            }

            var bounds = Find( picker, PropertyNames.Picker );
            var left = Number( bounds, "Left" );
            await Point( $"click {At( left + (Number( bounds, "Right" ) - left) / 4, Number( bounds, "Bottom" ) - 12 )}" )
                .ConfigureAwait( false );
        }

        /// <summary>Command search for undo, the context menu and its Tools pane, then the More popup.</summary>
        public async Task Menus( )
        {
            await overlay
                .Chord( PropertyNames.K, "ctrl" )
                .ConfigureAwait( false );

            await overlay
                .Type( "undo" )
                .ConfigureAwait( false );

            var palette = await Snapshot( "06-palette" )
                .ConfigureAwait( false );

            Proof.Require( palette.Any( node => Key( node ) == ProtocolNames.PaletteRow ), "Command search must list rows for undo" );
            await overlay
                .Press( ConfigTokens.PropertyNames.Escape )
                .ConfigureAwait( false );

            await Point( $"move {At( width / 2, height / 2 )}\ndown right\nup right" )
                .ConfigureAwait( false );

            var menu = await Snapshot( "07-menu" )
                .ConfigureAwait( false );

            // The canvas menu row is labelled "Tool"; its "Pen ›" summary is drawn beside the label since the panel redesign.
            var tool = menu.FirstOrDefault( node => Key( node ) == ProtocolNames.MenuRow && Label( node ) == TokenNames.Tool ) ??
                       throw new ProofFailure( "The context menu must offer the Tool pane" );

            await ClickNode( tool )
                .ConfigureAwait( false );

            await Snapshot( "08-tools-menu" )
                .ConfigureAwait( false );

            await overlay
                .Press( ConfigTokens.PropertyNames.Escape )
                .ConfigureAwait( false );

            await overlay
                .Press( ConfigTokens.PropertyNames.Escape )
                .ConfigureAwait( false );

            await Click( PropertyNames.ToolbarOverflow, await Snapshot( "09-before-more" )
                    .ConfigureAwait( false ) )
                .ConfigureAwait( false );

            await Snapshot( "10-more" )
                .ConfigureAwait( false );

            await overlay
                .Press( ConfigTokens.PropertyNames.Escape )
                .ConfigureAwait( false );
        }

        /// <summary>Ctrl+F9 shrinks the toolbar to its Restore chip, a second Ctrl+F9 hides it and Shift+F8 restores it.</summary>
        public async Task Toolbars( )
        {
            await overlay
                .Chord( PropertyNames.F9, "ctrl" )
                .ConfigureAwait( false );

            var micro = await Snapshot( "11-micro" )
                .ConfigureAwait( false );

            Proof.Require( micro.Any( node => Key( node ) == ProtocolNames.ToolbarRecover ), "Ctrl+F9 must leave the micro toolbar's Restore chip" );
            await overlay
                .Chord( PropertyNames.F9, "ctrl" )
                .ConfigureAwait( false );

            var hidden = await Snapshot( "12-hidden" )
                .ConfigureAwait( false );

            Proof.Require( !hidden.Any( node => Key( node )
                .StartsWith( ProtocolNames.Toolbar, StringComparison.Ordinal ) ), "A second Ctrl+F9 must hide the toolbar" );

            await overlay
                .Chord( PropertyNames.F8, "shift" )
                .ConfigureAwait( false );

            var restored = await Snapshot( "13-restored" )
                .ConfigureAwait( false );

            Proof.Require( restored.Any( node => Key( node ) == ProtocolNames.ToolbarGrip ), "Shift+F8 must restore the full toolbar" );
        }

        /// <summary>A rectangle drawn, selected and inspected: Properties keeps its margins and clear of its scrollbar gutter.</summary>
        public async Task Properties( )
        {
            await Command( "Rectangle tool" )
                .ConfigureAwait( false );

            await Point( $"move {At( 180, 220 )}\nsleep 40\ndown\nsleep 40\nmove {At( 290, 320 )}\nsleep 40\nup" )
                .ConfigureAwait( false );

            await overlay
                .Type( "v" )
                .ConfigureAwait( false );

            await Point( $"move {At( 290, 270 )}\ndown\nup" )
                .ConfigureAwait( false );

            await overlay
                .Chord( PropertyNames.F10, "shift" )
                .ConfigureAwait( false );

            var properties = await Snapshot( "14-properties" )
                .ConfigureAwait( false );

            Proof.Require( properties.Any( node => Key( node ) == ProtocolNames.PropertiesWidth ), "Properties must show the width slider" );
            Proof.Require( properties.Any( node => Key( node ) == ProtocolNames.PropertiesFill ), "Properties must show the fill control" );
            RequireMargin( properties, PropertyNames.PropertiesPanel );
            var gutter = Number( Find( properties, PropertyNames.PropertiesScroll ), "Left" );
            var controls = properties
                .Where( node => Key( node ) is ProtocolNames.PropertiesWidth or ProtocolNames.PropertiesOpacity ||
                                Key( node )
                                    .StartsWith( ProtocolNames.PropertiesColor, StringComparison.Ordinal ) )
                .ToList( );

            Proof.Require( controls.Count > 0, "Properties demo must actually inspect sliders and swatches" );
            Proof.Require( controls.All( node => Number( node, "Right" ) <= gutter - 3 ), "Properties controls overlap the scrollbar gutter" );
            await overlay
                .Press( ConfigTokens.PropertyNames.Escape )
                .ConfigureAwait( false );
        }

        /// <summary>A second page in the boards panel, keyboard help, the session panel and the notice after saving a PNG.</summary>
        public async Task Panels( )
        {
            await overlay
                .Chord( PropertyNames.N, "ctrl", "alt" )
                .ConfigureAwait( false );

            await overlay
                .Press( PropertyNames.F3 )
                .ConfigureAwait( false );

            var scenes = await Snapshot( "15-scenes" )
                .ConfigureAwait( false );

            Proof.Require( scenes.Any( node => Key( node ) == ProtocolNames.BoardsCard &&
                                               Label( node )
                                                   ?.StartsWith( "2. ", StringComparison.Ordinal ) ==
                                               true ), "Ctrl+Alt+N must add a second page to the boards panel" );

            await overlay
                .Press( ConfigTokens.PropertyNames.Escape )
                .ConfigureAwait( false );

            await overlay
                .Press( PropertyNames.F1 )
                .ConfigureAwait( false );

            var help = await Snapshot( "16-help" )
                .ConfigureAwait( false );

            Proof.Require( help.Any( node => Label( node ) == TokenNames.KeyboardHelp ), "F1 must open Keyboard help" );
            RequireMargin( help, PropertyNames.HelpPanel );
            await overlay
                .Press( PropertyNames.F1 )
                .ConfigureAwait( false );

            await Command( "Manage sessions" )
                .ConfigureAwait( false );

            var sessions = await Snapshot( "17-sessions" )
                .ConfigureAwait( false );

            Proof.Require( sessions.Any( node => Label( node ) == TokenNames.SaveAs ), "The session panel must offer Save As…" );
            Proof.Require( sessions.Any( node => Label( node ) == TokenNames.Rename ), "The session panel must offer Rename…" );
            RequireMargin( sessions, PropertyNames.SessionsPanel );
            await overlay
                .Press( ConfigTokens.PropertyNames.Escape )
                .ConfigureAwait( false );

            await Command( "Save canvas PNG" )
                .ConfigureAwait( false );

            await Snapshot( "18-notice" )
                .ConfigureAwait( false );
        }

        /// <summary>Runs a command through search, requiring exactly one row with its label.</summary>
        private async Task Command( string label )
        {
            var name = label
                .Replace( ' ', '-' )
                .ToLowerInvariant( );

            await overlay
                .Chord( PropertyNames.K, "ctrl" )
                .ConfigureAwait( false );

            await overlay
                .Type( label )
                .ConfigureAwait( false );

            var rows = await Snapshot( ProtocolNames.Command + name )
                .ConfigureAwait( false );

            Proof.Require( rows.Count( node => Key( node ) == ProtocolNames.PaletteRow && Label( node ) == label ) == 1,
                "Command search must find one " + label );

            await overlay
                .Press( PropertyNames.Return )
                .ConfigureAwait( false );

            await Snapshot( ProtocolNames.Executed + name )
                .ConfigureAwait( false );
        }

        /// <summary>The application's reference snapshot and its UI tree, kept as NAME.reference.png, then the compositor's NAME.png.</summary>
        private async Task<List<JsonObject>> Snapshot( string name )
        {
            var snapshot = await app
                .Snapshot( name + StorageNames.ReferencePng, cancellation )
                .ConfigureAwait( false );

            await Task
                .Delay( 150, cancellation )
                .ConfigureAwait( false );

            await overlay
                .Screenshot( name + StorageNames.Png )
                .ConfigureAwait( false );

            return [.. snapshot.Ui.OfType<JsonObject>( )];
        }

        /// <summary>Runs a pointer script, then releases every button, and requires the application to still be running.</summary>
        private async Task Point( string script )
        {
            await overlay
                .Point( script + "\nup\nup middle\nup right\nsleep 50", cancellation )
                .ConfigureAwait( false );

            Proof.Require( !app.Process.HasExited, "The application exited during pointer input" );
        }

        private Task Click( string key, List<JsonObject> nodes ) => ClickNode( Find( nodes, key ) );

        private Task ClickNode( JsonObject node )
        {
            var (x, y) = Center( node );

            return Point( $"move {At( x, y )}\ndown\nup" );
        }

        /// <summary>A panel keeps eight logical pixels from both sides of the output.</summary>
        private void RequireMargin( List<JsonObject> nodes, string key )
        {
            var panel = Find( nodes, key );
            Proof.Require( Number( panel, "Left" ) >= 8 && Number( panel, "Right" ) <= width - 8, $"{key} must keep 8 px from the sides: {panel}" );
        }

        /// <summary>A logical point as pointer coordinates on the output's pixels.</summary>
        private string At( double x, double y ) => string.Create( CultureInfo.InvariantCulture, $"{Math.Round( x * scale )} {Math.Round( y * scale )}" );
    }

    private static JsonObject Find( List<JsonObject> nodes, string key ) => nodes.FirstOrDefault( node => Key( node ) == key ) ??
                                                                            throw new ProofFailure( "No UI node " + key );

    private static (double X, double Y) Center( JsonObject node ) => (Math.Round( (Number( node, "Left" ) + Number( node, "Right" )) / 2 ),
        Math.Round( (Number( node, "Top" ) + Number( node, "Bottom" )) / 2 ));

    private static string Key( JsonObject node ) => node[PropertyNames.Key]
                                                        ?.GetValue<string>( ) ??
                                                    "";

    private static string? Label( JsonObject node ) => node[PropertyNames.Label]
        ?.GetValue<string>( );

    private static double Number( JsonObject node, string name ) => node[name]!.GetValue<double>( );
}
