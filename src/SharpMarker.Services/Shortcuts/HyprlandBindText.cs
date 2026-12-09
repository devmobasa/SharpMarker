using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Services.Shortcuts;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Services.Shortcuts;

/// <summary>
/// <c>--print-binds</c>: compositor bindings for passthrough, printed and never written. The portal forms bind global shortcuts, whose press
/// and release arrive in order; they are the ones proven on Hyprland 0.56.2. The command-line forms run separate processes, so their order
/// is best effort. In Lua the tap-or-hold key comes first; the guarded chord for keyboards without Scroll Lock follows, commented out.
/// </summary>
public static partial class HyprlandBindText
{
    /// <summary>A stable launcher for bindings printed by the overlay, including installations under a custom prefix.</summary>
    public static string Launcher( )
    {
        var home = Environment.GetFolderPath( Environment.SpecialFolder.UserProfile );

        return StableLauncher( AppContext.BaseDirectory, home );
    }

    /// <summary>The overlay launcher used by the separate Settings executable.</summary>
    public static string InstalledLauncher( )
    {
        var home = Environment.GetFolderPath( Environment.SpecialFolder.UserProfile );

        return InstalledLauncher( AppContext.BaseDirectory, home );
    }

    /// <summary>A stable home, prefix or package launcher for copied bindings, never a local release's executable.</summary>
    public static string InstalledLauncher( string companionDirectory, string homeDirectory )
    {
        var release = Path.GetFullPath( Path.Combine( companionDirectory, StorageNames.ParentDirectory ) );

        return StableLauncher( release, homeDirectory );
    }

    /// <summary>
    /// This installation's own stable launcher: its package or prefix launcher, else the home launcher while it links into the home
    /// installer's releases, else the executable of a build that no installer manages, such as a checkout's. A home launcher that belongs to
    /// anything else, such as Wayscriber 0.9, is never suggested, and neither is the executable of a release the home installer prunes; only
    /// when none is found does the command name stand, run from the compositor's PATH.
    /// </summary>
    private static string StableLauncher( string releaseDirectory, string homeDirectory )
    {
        var local = Path.Combine( homeDirectory, ConfigTokens.PathNames.Local );
        var installed = Path.Combine( local, LocalNames.Bin, ConfigTokens.PathNames.Wayscriber );
        var releases = Path.Combine( local, ConfigTokens.ReleasePaths.LibraryDirectory, ConfigTokens.ProtocolNames.AppId,
            ConfigTokens.ReleasePaths.ReleasesDirectory );

        return FindLayoutLauncher( releaseDirectory ) ?? FindLauncherWithin( installed, releases ) ?? FindBuildExecutable( releaseDirectory ) ??
               ConfigTokens.PathNames.Wayscriber;
    }

    /// <summary>
    /// The executable of a build outside the installers' layouts, which stays where it was built: under the command's name when it was
    /// renamed, else under the project's, as a checkout builds it. None inside a pruned release.
    /// </summary>
    private static string? FindBuildExecutable( string releaseDirectory )
    {
        if ( ConfigTokens.ReleasePaths.IsLocalReleaseDirectory( releaseDirectory ) || ConfigTokens.ReleasePaths.IsPackageDirectory( releaseDirectory ) )
        {
            return null;
        }

        var renamed = Path.Combine( releaseDirectory, ConfigTokens.PathNames.Wayscriber );
        if ( NativeFiles.IsRegularFile( renamed ) )
        {
            return renamed;
        }

        var built = Path.Combine( releaseDirectory, LocalNames.BuildExecutable );

        return NativeFiles.IsRegularFile( built ) ? built : null;
    }

    private static string? FindLayoutLauncher( string releaseDirectory )
    {
        try
        {
            var release = NativeFiles.ResolvePath( releaseDirectory );
            if ( ConfigTokens.ReleasePaths.IsPackageDirectory( release ) )
            {
                return FindPackageLauncher( release );
            }

            if ( !ConfigTokens.ReleasePaths.IsLocalReleaseDirectory( release ) )
            {
                return null;
            }

            var releases = Path.GetFullPath( Path.Combine( release, StorageNames.ParentDirectory ) );
            var prefix = Path.GetFullPath( Path.Combine( releases, StorageNames.ParentDirectory, StorageNames.ParentDirectory, StorageNames.ParentDirectory ) );
            var launcher = Path.Combine( prefix, LocalNames.Bin, ConfigTokens.PathNames.Wayscriber );

            return FindLauncherWithin( launcher, releases );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            return null;
        }
    }

    /// <summary>
    /// A package's launcher in its prefix's bin: a link into the package's library, or a wrapper script that runs one, as Nix's makeWrapper
    /// leaves it, with the link renamed beside it. The wrapper sets the PATH the app's helpers need, so it wins over the program it runs.
    /// Without either, the library's own executable.
    /// </summary>
    private static string? FindPackageLauncher( string library )
    {
        var prefix = Path.GetFullPath( Path.Combine( library, StorageNames.ParentDirectory, StorageNames.ParentDirectory ) );
        var launcher = Path.Combine( prefix, LocalNames.Bin, ConfigTokens.PathNames.Wayscriber );
        var wrapped = Path.Combine( prefix, LocalNames.Bin, LocalNames.NixWrappedLauncher );
        var executable = Path.Combine( library, ConfigTokens.PathNames.Wayscriber );

        return FindLauncherWithin( launcher, library ) ?? FindWrapper( launcher, wrapped, library ) ?? FindLauncherWithin( executable, library );
    }

    /// <summary>The wrapper script at <paramref name="launcher"/> while the link it runs still leads into the package's library.</summary>
    private static string? FindWrapper( string launcher, string wrapped, string library )
    {
        if ( !NativeFiles.IsRegularFile( launcher ) )
        {
            return null;
        }

        return FindLauncherWithin( wrapped, library ) is null ? null : launcher;
    }

    /// <summary>The launcher while it leads into <paramref name="directory"/>; none when it does not, or it is a link that leads nowhere.</summary>
    private static string? FindLauncherWithin( string launcher, string directory )
    {
        if ( !File.Exists( launcher ) )
        {
            return null;
        }

        // File.Exists answers yes for a link whose target is gone, which then cannot be resolved.
        string target;
        try
        {
            target = NativeFiles.ResolvePath( launcher );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            return null;
        }

        return target.StartsWith( directory + Path.DirectorySeparatorChar, StringComparison.Ordinal ) ? launcher : null;
    }

    public static int Print( string syntax, bool cli, string launcher, string? commit, TextWriter output, ServiceText text )
    {
        output.WriteLine( Comment( syntax, $"Wayscriber passthrough bindings for Hyprland ({(cli ? "command line, best effort" : "desktop portal")})." ) );
        if ( commit is not null and not HyprlandEvents.ProvenCommit )
        {
            output.WriteLine( Comment( syntax,
                $"Warning: proven on Hyprland 0.56.2 ({HyprlandEvents.ProvenCommit[..7]}); this compositor is " +
                $"{commit[..Math.Min( 7, commit.Length )]}. Check that a held key's release still arrives." ) );
        }

        output.Write( syntax == LocalNames.HyprlandConf ? Conf( cli, text ) : Lua( cli, Command( launcher ), text ) );

        return 0;
    }

    private static string Comment( string syntax, string text ) => (syntax == LocalNames.HyprlandConf ? "# " : "-- ") + text;

    /// <summary>
    /// The launcher as one shell word, single-quoted unless every character is plainly safe, then escaped for a Lua string. A ']' is escaped
    /// too, so a path cannot end the block comment that holds the guarded chord.
    /// </summary>
    private static string Command( string launcher )
    {
        return ShellWord( launcher )
            .Replace( "\\", "\\\\", StringComparison.Ordinal )
            .Replace( "\"", "\\\"", StringComparison.Ordinal )
            .Replace( "\n", "\\n", StringComparison.Ordinal )
            .Replace( "]", "\\093", StringComparison.Ordinal );
    }

    // Hyprland can call the portal bindings on the opposite edge after hl.dsp.global marks a release pending.
    private static string Lua( bool cli, string command, ServiceText text ) => cli
        ? $$"""
            -- Separate processes: a press that arrives within 250 ms after its release is ignored; a later one draws until Escape.
            hl.bind("SUPER + ALT + P", hl.dsp.exec_cmd("{{command}} --passthrough"))
            hl.bind("Scroll_Lock", hl.dsp.exec_cmd("{{command}} --draw-on"), {locked=true, ignore_mods=true})
            hl.bind("Scroll_Lock", hl.dsp.exec_cmd("{{command}} --draw-off"), {locked=true, release=true, ignore_mods=true, transparent=true})
            -- Without Scroll Lock, replace the two Scroll_Lock lines with this guarded chord, so a bare H never starts a process:
            --[[
            local press, release
            press = hl.bind("SUPER + ALT + H", function()
                hl.dispatch(hl.dsp.exec_cmd("{{command}} --draw-on"))
                press:set_enabled(false)
                release:set_enabled(true)
            end, {locked=true})
            release = hl.bind("H", function()
                hl.dispatch(hl.dsp.exec_cmd("{{command}} --draw-off"))
                release:set_enabled(false)
                press:set_enabled(true)
            end, {locked=true, release=true, ignore_mods=true, transparent=true})
            release:set_enabled(false)
            ]]

            """
        : $$"""
          -- {{text.PortalBindingSetup}}
          hl.bind("SUPER + ALT + P", hl.dsp.global("wayscriber:toggle-passthrough"))
          -- {{text.TapOrHoldBinding}}
          local draw_toggle = hl.dsp.global("wayscriber:draw-toggle")
          local draw_edge
          hl.on("input.keyboard.key", function(_, _, edge) draw_edge = edge end)
          hl.bind("Scroll_Lock", function()
              if draw_edge == 1 then hl.dispatch(draw_toggle) end
          end, {ignore_mods=true, transparent=true})
          hl.bind("Scroll_Lock", function()
              if draw_edge == 0 then hl.dispatch(draw_toggle) end
          end, {locked=true, release=true, ignore_mods=true, transparent=true})
          -- {{text.OptionalDrawingBindings}}
          -- hl.bind("<key>", hl.dsp.global("wayscriber:draw-hold"), {locked=true, ignore_mods=true, transparent=true})
          -- hl.bind("<key>", hl.dsp.global("wayscriber:draw-stroke"))
          -- {{text.GuardedChordInstructions.Replace( "\n", "\n-- ", StringComparison.Ordinal )}}
          --[[
          local press, release
          local action = hl.dsp.global("wayscriber:draw-toggle")
          press = hl.bind("SUPER + ALT + H", function()
              hl.dispatch(action)
              press:set_enabled(false)
              release:set_enabled(true)
          end)
          release = hl.bind("H", function()
              hl.dispatch(action)
              release:set_enabled(false)
              press:set_enabled(true)
          end, {locked=true, release=true, ignore_mods=true, transparent=true})
          release:set_enabled(false)
          ]]

          """;

    /// <summary>Classic global bindings send both edges, so the default uses the unlocked hold-only action.</summary>
    private static string Conf( bool cli, ServiceText text ) => cli
        ? """
          # The command-line fallback has no proven hyprland.conf form; use the Lua one: wayscriber --print-binds hyprland-lua --cli

          """
        : $$"""
          # {{text.PortalBindingSetup}}
          bind = SUPER ALT, P, global, wayscriber:toggle-passthrough
          # {{text.ClassicHoldBinding.Replace( "\n", "\n# ", StringComparison.Ordinal )}}
          bindit = , Scroll_Lock, global, wayscriber:draw-hold
          # bind = <mods>, <key>, global, wayscriber:draw-stroke
          # {{text.GuardedChordLuaOnly}}

          """;
}

file static class LocalNames
{
    internal const string Bin = "bin";

    /// <summary>The overlay's executable as the project builds it, before an installer renames it to the command's name.</summary>
    internal const string BuildExecutable = "SharpMarker.App";

    internal const string HyprlandConf = "hyprland-conf";

    /// <summary>The name Nix's makeWrapper gives the program it wraps, beside the wrapper script that takes its place.</summary>
    internal const string NixWrappedLauncher = ".wayscriber-wrapped";
}
