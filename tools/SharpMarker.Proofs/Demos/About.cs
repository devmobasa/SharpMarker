using System.Security.Cryptography;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using SharpMarker.Tooling;
using SkiaSharp;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>
/// Opens About from the overlay's palette and with <c>--about</c> beside the running overlay, then on a fractional output, and crops
/// the window from each screenshot. The window is the Configurator companion, an X11 client of the owned compositor's Xwayland.
/// </summary>
internal static class About
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, "about", "Open About from the overlay and from the CLI, also at scale 5/3.",
        [ProofOptions.AppOption], [], [], Run );

    private const string Title = "About Wayscriber";

    private const string WindowClass = "wayscriber-about";

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        var companion = Proof.Companion( options.Application! );
        var result = new JsonObject { [ProtocolNames.WindowClass] = WindowClass, [PropertyNames.Title] = Title };
        await FromOverlay( options, result, cancellation )
            .ConfigureAwait( false );

        await Fractional( options, result, cancellation )
            .ConfigureAwait( false );

        result[ProtocolNames.CompanionSha256] = Convert.ToHexStringLower( SHA256.HashData( await File
            .ReadAllBytesAsync( companion, cancellation )
            .ConfigureAwait( false ) ) );

        return result;
    }

    /// <summary>The palette opens About over the running overlay; its keys copy, Escape returns to the overlay, then the CLI opens it.</summary>
    private static async Task FromOverlay( ProofOptions options, JsonObject result, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, "overlay", 1280, 800, cancellation: cancellation )
            .ConfigureAwait( false );

        await Prepare( overlay, cancellation )
            .ConfigureAwait( false );

        var config = overlay.Config( ProtocolNames.AboutJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Overlay] = new JsonObject { [PropertyNames.DefaultMode] = "whiteboard" },
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false }
            } );

        var app = await overlay
            .Launch( "app", [CliOptions.Active, CliOptions.Config, config],
                new Dictionary<string, string> { [ToolingTokens.EnvironmentNames.WAYLANDDEBUG] = "1" }, cancellation: cancellation )
            .ConfigureAwait( false );

        await Task
            .Delay( 100, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.K, "ctrl" )
            .ConfigureAwait( false );

        await overlay
            .Type( "commit" )
            .ConfigureAwait( false );

        await Capture( overlay, options.Output, ProtocolNames.NestedPalettePng )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.Return )
            .ConfigureAwait( false );

        var window = await Opened( overlay, app.Process, cancellation )
            .ConfigureAwait( false );

        result[ProtocolNames.OverlayWindow] = Describe( window );
        Check( result, ProtocolNames.OverlayUnmappedWhileOpen, OverlayState( app.Log ) == (false, "leave"),
            "The overlay must unmap and give up the keyboard while About is open" );

        await Capture( overlay, options.Output, ProtocolNames.NestedFullPng, window, ProtocolNames.NestedAboutPng )
            .ConfigureAwait( false );

        var details = await Copy( overlay, options.Output, window, result )
            .ConfigureAwait( false );

        await overlay
            .Shortcut( WindowClass, ConfigTokens.PropertyNames.Escape )
            .ConfigureAwait( false );

        await OwnedOverlay
            .WaitAsync( async ( ) => await overlay
                .Window( Title )
                .ConfigureAwait( false ) is null, app.Process, "About closing", 10, cancellation )
            .ConfigureAwait( false );

        await OwnedOverlay
            .Wait( ( ) => OverlayState( app.Log )
                .Attached, app.Process, "The overlay's return", 10, cancellation )
            .ConfigureAwait( false );

        await Task
            .Delay( 600, cancellation )
            .ConfigureAwait( false );

        Check( result, ProtocolNames.OverlayRemappedWithKeyboard, OverlayState( app.Log ) == (true, "enter"),
            "After Escape the overlay must map again with keyboard focus" );

        var kept = await overlay
            .ClipboardText( )
            .ConfigureAwait( false );

        result[ProtocolNames.CopyDetailsAfterClose] = kept;
        Proof.Require( kept == details, "The copied details must stay on the clipboard after About closes" );
        await Capture( overlay, options.Output, ProtocolNames.NestedReturnedPng )
            .ConfigureAwait( false );

        await FromCli( overlay, options.Output, app, details, result, cancellation )
            .ConfigureAwait( false );

        app.Signal( HarnessSignal.Terminate );
        var code = await app
            .Exit( )
            .ConfigureAwait( false );

        result[ProtocolNames.OverlayExitCode] = code;
        Proof.Require( code == 0, "The overlay must exit 0 after SIGTERM" );
    }

    /// <summary>
    /// Two Tabs move focus to Copy version and Enter copies it. Shift+Tab twice goes back past Close to Copy details, Tab and Shift+Tab
    /// leave and return, and Space there copies the three lines it returns; the keys never reach the links, which open a browser.
    /// </summary>
    private static async Task<string?> Copy( OwnedOverlay overlay, string output, JsonObject window, JsonObject result )
    {
        await overlay
            .Shortcut( WindowClass, ConfigTokens.PropertyNames.Tab )
            .ConfigureAwait( false );

        await overlay
            .Shortcut( WindowClass, ConfigTokens.PropertyNames.Tab )
            .ConfigureAwait( false );

        await Capture( overlay, output, ProtocolNames.NestedFocusFullPng, window, ProtocolNames.NestedFocusPng )
            .ConfigureAwait( false );

        await overlay
            .Shortcut( WindowClass, PropertyNames.Return )
            .ConfigureAwait( false );

        var version = await overlay
            .ClipboardText( )
            .ConfigureAwait( false );

        result[ProtocolNames.CopyVersion] = version;
        Proof.Require( !string.IsNullOrEmpty( version ), "Enter on Copy version must put the version on the clipboard" );
        await overlay
            .Shortcut( WindowClass, ConfigTokens.PropertyNames.Tab, "SHIFT" )
            .ConfigureAwait( false );

        await overlay
            .Shortcut( WindowClass, ConfigTokens.PropertyNames.Tab, "SHIFT" )
            .ConfigureAwait( false );

        await overlay
            .Shortcut( WindowClass, ConfigTokens.PropertyNames.Tab )
            .ConfigureAwait( false );

        await overlay
            .Shortcut( WindowClass, ConfigTokens.PropertyNames.Tab, "SHIFT" )
            .ConfigureAwait( false );

        await overlay
            .Shortcut( WindowClass, PropertyNames.Space )
            .ConfigureAwait( false );

        await Task
            .Delay( 300 )
            .ConfigureAwait( false );

        await Capture( overlay, output, ProtocolNames.NestedCopiedFullPng, window, ProtocolNames.NestedCopiedPng )
            .ConfigureAwait( false );

        var details = await overlay
            .ClipboardText( )
            .ConfigureAwait( false );

        result[ProtocolNames.CopyDetailsWhileOpen] = details;
        Proof.Require( details?.StartsWith( $"Wayscriber\nVersion: {version}\nCommit: ", StringComparison.Ordinal ) == true,
            "Space on Copy details must copy the product, version and commit lines: " + details );

        return details;
    }

    /// <summary><c>--about</c> beside the running overlay: Enter copies the details, Escape closes, and no profile file appears.</summary>
    private static async Task FromCli( OwnedOverlay overlay, string output, OverlayApp app, string? details, JsonObject result, CancellationToken cancellation )
    {
        var before = Profile( overlay );
        var cli = await overlay
            .Launch( "cli", [CliOptions.About], diagnostics: false, mapped: false, cancellation: cancellation )
            .ConfigureAwait( false );

        var window = await Opened( overlay, cli.Process, cancellation )
            .ConfigureAwait( false );

        result[ProtocolNames.CliWindow] = Describe( window );
        Check( result, ProtocolNames.CliBesideRunningOverlay, !app.Process.HasExited, "The overlay must keep running while the CLI shows About" );
        await Capture( overlay, output, ProtocolNames.NestedCliFullPng, window, ProtocolNames.NestedCliPng )
            .ConfigureAwait( false );

        await overlay
            .Shortcut( WindowClass, PropertyNames.Return )
            .ConfigureAwait( false );

        await overlay
            .Shortcut( WindowClass, ConfigTokens.PropertyNames.Escape )
            .ConfigureAwait( false );

        var code = await cli
            .Exit( )
            .ConfigureAwait( false );

        result[ProtocolNames.CliExitCode] = code;
        Proof.Require( code == 0, "wayscriber --about must exit 0 after Escape" );
        await Task
            .Delay( 300, cancellation )
            .ConfigureAwait( false );

        var kept = await overlay
            .ClipboardText( )
            .ConfigureAwait( false );

        result[ProtocolNames.CliCopyAfterExit] = kept;
        Proof.Require( kept == details, "The details the CLI window copied must stay on the clipboard after it exits" );
        Check( result, ProtocolNames.CliCreatedNoProfileFiles, Profile( overlay )
            .SequenceEqual( before ), "wayscriber --about must not create configuration, state or data files" );
    }

    /// <summary><c>--about</c> on a 1280 × 720 output at scale 5/3: the window must fit the 768 × 432 logical output.</summary>
    private static async Task Fractional( ProofOptions options, JsonObject result, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, "fractional", 1280, 720, 5.0 / 3, cancellation: cancellation )
            .ConfigureAwait( false );

        await Prepare( overlay, cancellation )
            .ConfigureAwait( false );

        var monitor = (await overlay
                .Nested.Monitors( cancellation )
                .ConfigureAwait( false ))
            .OfType<JsonObject>( )
            .Single( item => item[ToolingTokens.PropertyNames.Name]
                                 ?.GetValue<string>( ) ==
                             ToolingTokens.TokenNames.TEST );

        var cli = await overlay
            .Launch( "cli", [CliOptions.About], diagnostics: false, mapped: false, cancellation: cancellation )
            .ConfigureAwait( false );

        var window = await Opened( overlay, cli.Process, cancellation )
            .ConfigureAwait( false );

        var scale = monitor[ToolingTokens.PropertyNames.Scale]!.GetValue<double>( );
        var logical = (Width: ( int ) Math.Round( monitor[PropertyNames.Width]!.GetValue<double>( ) / scale ),
            Height: ( int ) Math.Round( monitor[ToolingTokens.PropertyNames.Height]!.GetValue<double>( ) / scale ));

        var (x, y, width, height) = Bounds( window );
        var fractional = new JsonObject
        {
            [ProtocolNames.MonitorScale] = scale,
            [ProtocolNames.LogicalOutput] = new JsonArray( logical.Width, logical.Height ),
            [PropertyNames.Window] = Describe( window )
        };

        result[ToolingTokens.PropertyNames.Fractional] = fractional;
        Check( fractional, ProtocolNames.InsideOutput, x >= 0 && y >= 0 && x + width <= logical.Width && y + height <= logical.Height,
            $"About must fit the {logical.Width}x{logical.Height} logical output" );

        await Capture( overlay, options.Output, ProtocolNames.NestedFractionalPng )
            .ConfigureAwait( false );

        await overlay
            .Shortcut( WindowClass, ConfigTokens.PropertyNames.Escape )
            .ConfigureAwait( false );

        var code = await cli
            .Exit( )
            .ConfigureAwait( false );

        fractional[ToolingTokens.ProtocolNames.ExitCode] = code;
        Proof.Require( code == 0, "wayscriber --about must exit 0 after Escape at scale 5/3" );
    }

    /// <summary>
    /// Points X11 clients at the compositor's own Xwayland and gives the pointer helper a virtual keyboard with a complete US keymap,
    /// which the compositor uses for the keys it sends to the X11 window.
    /// </summary>
    private static async Task Prepare( OwnedOverlay overlay, CancellationToken cancellation )
    {
        await overlay
            .Xwayland( cancellation )
            .ConfigureAwait( false );

        await overlay
            .Point( "mods none", cancellation )
            .ConfigureAwait( false );

        await Task
            .Delay( 400, cancellation )
            .ConfigureAwait( false );
    }

    /// <summary>Waits for the About window, then lets it settle, and requires it to be the floating companion window.</summary>
    private static async Task<JsonObject> Opened( OwnedOverlay overlay, System.Diagnostics.Process owner, CancellationToken cancellation )
    {
        await OwnedOverlay
            .WaitAsync( async ( ) => await overlay
                .Window( Title )
                .ConfigureAwait( false ) is not null, owner, "About window", 20, cancellation )
            .ConfigureAwait( false );

        await Task
            .Delay( 1000, cancellation )
            .ConfigureAwait( false );

        var window = await overlay
                         .Window( Title )
                         .ConfigureAwait( false ) ??
                     throw new ProofFailure( "The About window closed by itself" );

        Proof.Require( window[PropertyNames.Class]
                           ?.GetValue<string>( ) ==
                       WindowClass, "About must have the window class " + WindowClass );

        Proof.Require( window[PropertyNames.Floating]
                           ?.GetValue<bool>( ) ==
                       true, "About must open as a floating window" );

        return window;
    }

    /// <summary>Screenshots the output into the proof's folder and, for a window, crops it with a margin into a second file.</summary>
    private static async Task Capture( OwnedOverlay overlay, string output, string name, JsonObject? window = null, string? crop = null )
    {
        var path = Path.Combine( output, name );
        File.Move( await overlay
            .Screenshot( name )
            .ConfigureAwait( false ), path, overwrite: true );

        if ( window is null || crop is null )
        {
            return;
        }

        using var image = Png.Load( path );
        using var cropped = Png.Crop( image, CropBox( Bounds( window ), image.Width, image.Height ) );
        Png.Save( cropped, Path.Combine( output, crop ) );
    }

    /// <summary>The window's rectangle with a margin around it, clipped to the image.</summary>
    internal static SKRectI CropBox( (int X, int Y, int Width, int Height) window, int width, int height, int margin = 24 ) =>
        new( Math.Max( 0, window.X - margin ), Math.Max( 0, window.Y - margin ), Math.Min( width, window.X + window.Width + margin ),
            Math.Min( height, window.Y + window.Height + margin ) );

    private static (int X, int Y, int Width, int Height) Bounds( JsonObject window ) => (window[PropertyNames.At]![0]!.GetValue<int>( ),
        window[PropertyNames.At]![1]!.GetValue<int>( ), window[PropertyNames.Size]![0]!.GetValue<int>( ), window[PropertyNames.Size]![1]!.GetValue<int>( ));

    private static JsonObject Describe( JsonObject window )
    {
        var description = new JsonObject( );
        foreach ( var key in new[] { "class", "initialClass", "title", "floating", "xwayland", "size", "at" } )
        {
            description[key] = window[key]
                ?.DeepClone( );
        }

        return description;
    }

    /// <summary>Records a check in the receipt and requires it to hold.</summary>
    private static void Check( JsonObject facts, string name, bool holds, string message )
    {
        facts[name] = holds;
        Proof.Require( holds, message );
    }

    /// <summary>Every configuration, state and data file and folder in the private profile, relative to the compositor's root.</summary>
    private static List<string> Profile( OwnedOverlay overlay ) => new[]
        {
            ConfigTokens.EnvironmentNames.XDGCONFIGHOME, ConfigTokens.EnvironmentNames.XDGSTATEHOME, ConfigTokens.EnvironmentNames.XDGDATAHOME
        }
        .SelectMany( key => Directory.EnumerateFileSystemEntries( overlay.Environment[key], "*", SearchOption.AllDirectories ) )
        .Select( path => Path.GetRelativePath( overlay.Nested.Root, path ) )
        .Order( StringComparer.Ordinal )
        .ToList( );

    /// <summary>
    /// The overlay's layer surface as its own Wayland trace shows it: whether its last buffer attach gave it a buffer, and its last
    /// keyboard enter or leave, or null before any.
    /// </summary>
    internal static (bool Attached, string? Focus) OverlayState( string trace )
    {
        var surfaces = Regex.Matches( trace, ToolingTokens.RegexPatterns.GetLayerSurfaceWlSurfaceD );
        Proof.Require( surfaces.Count > 0, "The overlay's Wayland trace has no layer surface" );
        var surface = surfaces[^1]
            .Groups[1].Value;

        var attach = Regex
            .Matches( trace, RegexPatterns.WlSurfaceDAttach )
            .LastOrDefault( match => match.Groups[1].Value == surface );

        var focus = Regex
            .Matches( trace, ToolingTokens.RegexPatterns.WlKeyboardDEnterLeaveDSWlSurfaceD )
            .LastOrDefault( match => match.Groups[2].Value == surface );

        return (attach is not null && attach.Groups[2].Value != TokenNames.Nil, focus?.Groups[1].Value);
    }
}
