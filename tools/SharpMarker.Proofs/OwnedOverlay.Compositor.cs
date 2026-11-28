using System.Text.Json.Nodes;
using SharpMarker.Tooling;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs;

/// <summary>
/// The owned compositor itself: subfolder compositors for proofs that run several, its Xwayland display, its windows and layers,
/// shortcuts sent through it, Lua commands, and lookups on its PATH.
/// </summary>
internal sealed partial class OwnedOverlay
{
    /// <summary>
    /// Like <see cref="Start(ProofOptions, int, int, double, bool, CancellationToken)"/>, with this compositor's traces and evidence in
    /// <paramref name="folder"/> under the proof's output, so a proof can run several compositors without mixing their traces.
    /// </summary>
    public static Task<OwnedOverlay> Start( ProofOptions options, string folder, int width, int height, double scale = 1, bool halfPixel = false,
        CancellationToken cancellation = default, int transform = 0 )
    {
        List<string> arguments = [ProofOptions.OutputOption, Path.Combine( options.Output, folder ), ProofOptions.DotnetOption, options.Dotnet];
        arguments.AddRange( [ProofOptions.CompositorOption, options.Compositor] );
        if ( options.PodmanStorage is { } storage )
        {
            arguments.AddRange( [ProofOptions.PodmanStorageOption, storage] );
        }

        if ( options.PodmanRunroot is { } runroot )
        {
            arguments.AddRange( [ProofOptions.PodmanRunrootOption, runroot] );
        }

        if ( options.Application is { } application )
        {
            arguments.AddRange( [ProofOptions.AppOption, application] );
        }

        if ( options.Aquamarine is { } aquamarine )
        {
            arguments.AddRange( [ProofOptions.AquamarineOption, aquamarine] );
        }

        var within = new ProofOptions( new CommandArguments( arguments, ProofCatalog.Common ), options.Root );

        return Start( within, width, height, scale, halfPixel, cancellation,
            transform );
    }

    /// <summary>
    /// Points X11 clients at this compositor's own Xwayland. The display is read from a child the compositor starts, so the owner's
    /// <c>DISPLAY</c> is never inherited; every application and helper started afterwards gets it.
    /// </summary>
    public async Task<string> Xwayland( CancellationToken cancellation = default )
    {
        var marker = Private( "TMPDIR", LocalNames.OwnedDisplay );
        var command = "printf \"%s\" \"$DISPLAY\" > " + ShellQuote( marker );
        await Eval( "hl.exec_cmd(" + LuaQuote( "/bin/sh -c " + ShellQuote( command ) ) + ")" )
            .ConfigureAwait( false );

        await Wait( ( ) => File.Exists( marker ) && new FileInfo( marker ).Length > 0, null, "The owned Xwayland display", 10, cancellation )
            .ConfigureAwait( false );

        var display = await File
            .ReadAllTextAsync( marker, cancellation )
            .ConfigureAwait( false );

        Proof.Require( display.StartsWith( ':' ), "The owned compositor did not expose its Xwayland display" );
        Nested.Environment[LocalNames.DISPLAY] = display;

        return display;
    }

    /// <summary>A hyprctl JSON query of the owned compositor, such as <c>activewindow</c>, <c>clients</c> or <c>layers</c>.</summary>
    public async Task<JsonNode?> Query( string what )
    {
        if ( Nested is Compositors.ContainerCompositor container )
        {
            return await container.Query( what ).ConfigureAwait( false );
        }

        return JsonNode.Parse( await Nested.Control( [CliOptions.J, what] ).ConfigureAwait( false ) );
    }

    /// <summary>Runs a command of Hyprland's Lua API in the owned compositor, such as <c>hl.dispatch(hl.dsp.window.close())</c>.</summary>
    public Task Eval( string lua ) => Nested.Control( ["eval", lua] );

    internal async Task FocusPatternWithoutPointerWarp( )
    {
        if ( Nested is Compositors.ContainerCompositor container )
        {
            await container.FocusPatternWithoutPointerWarp( )
                .ConfigureAwait( false );

            return;
        }

        await Eval( "hl.config({cursor={no_warps=true}})" )
            .ConfigureAwait( false );

        await Eval( "hl.dispatch(hl.dsp.focus({window=\"class:imv\"}))" )
            .ConfigureAwait( false );
    }

    /// <summary>The compositor's window with this title, as <c>hyprctl clients</c> describes it, or null while there is none.</summary>
    public async Task<JsonObject?> Window( string title ) => ((await Query( "clients" )
                                                                  .ConfigureAwait( false ))?.AsArray( ) ??
                                                              [])
        .OfType<JsonObject>( )
        .FirstOrDefault( client => client[PropertyNames.Title]
                                       ?.GetValue<string>( ) ==
                                   title );

    /// <summary>
    /// Sends one key to the window of this class through the compositor's own shortcut dispatcher, which uses a complete keymap;
    /// wtype's per-key keymaps are not reliable for X11 clients. <paramref name="modifiers"/> are Hyprland's names, such as SHIFT.
    /// </summary>
    public async Task Shortcut( string windowClass, string key, string modifiers = "" )
    {
        await Eval( $"hl.dispatch(hl.dsp.send_shortcut({{mods={LuaQuote( modifiers )}, key={LuaQuote( key )}, " +
                    $"window={LuaQuote( "class:" + windowClass )}}}))" )
            .ConfigureAwait( false );

        await Task
            .Delay( 350 )
            .ConfigureAwait( false );
    }

    /// <summary>The first match for a command on the compositor's PATH, as a shell would find it.</summary>
    public string Which( string command ) => Environment[ToolingTokens.PropertyNames.PATH]
                                                 .Split( ':', StringSplitOptions.RemoveEmptyEntries )
                                                 .Select( folder => Path.Combine( folder, command ) )
                                                 .FirstOrDefault( File.Exists ) ??
                                             throw new ProofFailure( command + " is not on the compositor's PATH" );

    /// <summary>A single-quoted shell word.</summary>
    private static string ShellQuote( string text ) => "'" + text.Replace( "'", "'\"'\"'", StringComparison.Ordinal ) + "'";

    /// <summary>A double-quoted Lua string for Hyprland's eval.</summary>
    private static string LuaQuote( string text ) => "\"" +
                                                     text
                                                         .Replace( "\\", "\\\\", StringComparison.Ordinal )
                                                         .Replace( "\"", "\\\"", StringComparison.Ordinal ) +
                                                     "\"";
}

file static class LocalNames
{
    internal const string DISPLAY = "DISPLAY";

    internal const string OwnedDisplay = "owned-display";
}
