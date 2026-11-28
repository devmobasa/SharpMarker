using System.Globalization;
using System.Text.RegularExpressions;

namespace SharpMarker.Tooling;

public sealed record OverlayReadiness( bool Mapped, bool KeyboardOwned, int? Surface );

public static class OverlayProof
{
    private const string LayerPattern = @"get_layer_surface\(new id zwlr_layer_surface_v1[#@](\d+),\s*wl_surface[#@](\d+),\s*wl_output[#@](\d+),";

    public static OverlayReadiness Read( string trace, string monitor, int width, int height )
    {
        var reconnection = Regex
            .Matches( trace, LocalNames.WlDisplayDGetRegistry )
            .LastOrDefault( );

        if ( reconnection is not null )
        {
            trace = trace[reconnection.Index..];
        }

        var names = new Dictionary<int, string>( );
        foreach ( Match name in Regex.Matches( trace, LocalNames.WlOutputDNameN ) )
        {
            names[Integer( name, 1 )] = name.Groups[2].Value;
        }

        var layer = Regex
            .Matches( trace, LayerPattern )
            .LastOrDefault( );

        if ( layer is null || names.GetValueOrDefault( Integer( layer, 3 ) ) != monitor )
        {
            return new( false, false, null );
        }

        var surface = Integer( layer, 2 );
        var shell = Integer( layer, 1 );
        var scope = trace[(layer.Index + layer.Length)..];
        var configuration = Regex
            .Matches( scope, $@"zwlr_layer_surface_v1[#@]{shell}\.configure\((\d+), (\d+), (\d+)\)" )
            .LastOrDefault( );

        if ( configuration is null || Integer( configuration, 2 ) != width || Integer( configuration, 3 ) != height )
        {
            return new( false, false, surface );
        }

        var applied = scope[(configuration.Index + configuration.Length)..];
        var mapped = Presented( applied, shell, surface, Integer( configuration, 1 ) );
        var focus = Regex
            .Matches( trace, RegexPatterns.WlKeyboardDEnterLeaveDSWlSurfaceD )
            .LastOrDefault( );

        var keyboard = mapped && focus is not null && focus.Groups[1].Value == LocalNames.Enter && Integer( focus, 2 ) == surface;

        return new( mapped, keyboard, surface );
    }

    private static bool Presented( string applied, int shell, int surface, int serial )
    {
        var ack = Regex.Match( applied, $@"zwlr_layer_surface_v1[#@]{shell}\.ack_configure\({serial}\)" );
        if ( !ack.Success )
        {
            return false;
        }

        var attachment = Regex.Match( applied[(ack.Index + ack.Length)..], $@"wl_surface[#@]{surface}\.attach\(wl_buffer[#@]\d+," );
        if ( !attachment.Success )
        {
            return false;
        }

        var attachedEnd = ack.Index + ack.Length + attachment.Index + attachment.Length;
        var commit = Regex.Match( applied[attachedEnd..], $@"wl_surface[#@]{surface}\.commit\(\)" );
        if ( !commit.Success )
        {
            return false;
        }

        var committedEnd = attachedEnd + commit.Index + commit.Length;
        var frame = Regex
            .Matches( applied[..committedEnd], $@"wl_surface[#@]{surface}\.frame\(new id wl_callback[#@](\d+)\)" )
            .LastOrDefault( );

        if ( frame is null )
        {
            return false;
        }

        var after = applied[committedEnd..];

        return Regex.IsMatch( after, $@"wl_callback[#@]{Integer( frame, 1 )}\.done\(" ) &&
               !Regex.IsMatch( after, $@"wl_surface[#@]{surface}\.(?:attach\((?:nil|null)|destroy\()" ) &&
               !Regex.IsMatch( after, $@"zwlr_layer_surface_v1[#@]{shell}\.(?:closed|destroy)\(" );
    }

    public static bool ViewPresented( string trace, string monitor, int width, int height, int offset )
    {
        var state = Read( trace, monitor, width, height );
        if ( !state.KeyboardOwned || offset < 0 || offset > trace.Length )
        {
            return false;
        }

        var changed = trace[offset..];
        var ready = changed.IndexOf( "[zoom-ready]", StringComparison.Ordinal );
        if ( ready < 0 )
        {
            return false;
        }

        var after = changed[ready..];
        var frame = Regex.Match( after, $@"wl_surface[#@]{state.Surface}\.frame\(new id wl_callback[#@](\d+)\)" );
        if ( !frame.Success )
        {
            return false;
        }

        var committed = Regex.Match( after[(frame.Index + frame.Length)..], $@"wl_surface[#@]{state.Surface}\.commit\(\)" );
        if ( !committed.Success )
        {
            return false;
        }

        return Regex.IsMatch( after[(frame.Index + frame.Length + committed.Index + committed.Length)..], $@"wl_callback[#@]{Integer( frame, 1 )}\.done\(" );
    }

    private static int Integer( Match match, int group ) => int.Parse( match.Groups[group].Value, CultureInfo.InvariantCulture );
}

file static class LocalNames
{
    internal const string Enter = "enter";

    internal const string WlDisplayDGetRegistry = "wl_display[#@]\\d+\\.get_registry\\(";

    internal const string WlOutputDNameN = "wl_output[#@](\\d+)\\.name\\(\"([^\"\\n]+)\"\\)";
}
