using System.Text;
using SharpMarker.Services.Integration;
using SharpMarker.Services.Processes;
using SharpMarker.Services.Shortcuts;

namespace SharpMarker.Services.Tests;

public sealed class InstalledShortcutSetupTests
{
    private const string Schema = "org.gnome.settings-daemon.plugins.media-keys";

    private const string Entry = "/org/gnome/settings-daemon/plugins/media-keys/custom-keybindings/wayscriber-toggle/";

    private const string Custom = Schema + ".custom-keybinding:" + Entry;

    public enum LauncherLayout
    {
        PackagePrefix, PackageExecutable, ForeignPrefix, DefaultHome, LocalRelease
    }

    [Theory]
    [InlineData( LauncherLayout.PackagePrefix )]
    [InlineData( LauncherLayout.PackageExecutable )]
    [InlineData( LauncherLayout.ForeignPrefix )]
    [InlineData( LauncherLayout.DefaultHome )]
    [InlineData( LauncherLayout.LocalRelease )]
    [Trait( "Category", "Linux" )]
    public async Task LookupSuppliesGnomeApplyWithTheStableAbsoluteLauncher( LauncherLayout layout )
    {
        var root = Directory.CreateTempSubdirectory( "sm-installed-shortcut-" );
        try
        {
            var fixture = PrepareInstallation( root.FullName, layout );
            var state = new Dictionary<string, string> { [Schema + "/custom-keybindings"] = "[]" };

            Task<ProcessResult> Run( IReadOnlyList<string> arguments, CancellationToken stop )
            {
                var key = arguments[1] + "/" + arguments[2];
                if ( arguments[0] == "set" )
                {
                    state[key] = arguments[3];
                }

                return Task.FromResult( new ProcessResult( 0, Encoding.UTF8.GetBytes( state.GetValueOrDefault( key, "''" ) ), "" ) );
            }

            var launcher = HyprlandBindText.InstalledLauncher( fixture.Companion, fixture.Home );
            var setup = new ShortcutSetup( ShortcutBackend.Gnome, launcher, Run );
            await setup.ApplyAsync( "<Super>g", TestContext.Current.CancellationToken );

            Assert.Equal( fixture.Expected + " --daemon-toggle", GVariantStrings.ParseString( state[Custom + "/command"] ) );
            Assert.Equal( "<Super>g", (await setup.ReadAsync( TestContext.Current.CancellationToken )).Binding );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task WithoutAnOwnedLauncherGnomeSettingsAreNotWritten( bool escapingLink )
    {
        var root = Directory.CreateTempSubdirectory( "sm-missing-shortcut-" );
        try
        {
            var library = Directory.CreateDirectory( Path.Combine( root.FullName, "lib/wayscriber" ) ).FullName;
            if ( escapingLink )
            {
                var foreign = Path.Combine( root.FullName, "foreign" );
                File.WriteAllText( foreign, "foreign" );
                File.CreateSymbolicLink( Path.Combine( library, "wayscriber" ), foreign );
            }

            var launcher = HyprlandBindText.InstalledLauncher( Path.Combine( library, "configurator" ), Path.Combine( root.FullName, "home" ) );
            var calls = 0;
            var setup = new ShortcutSetup( ShortcutBackend.Gnome, launcher, ( _, _ ) =>
            {
                calls++;

                return Task.FromResult( new ProcessResult( 0, [], "" ) );
            } );

            await Assert.ThrowsAnyAsync<IOException>( ( ) => setup.ApplyAsync( "<Super>g", TestContext.Current.CancellationToken ) );

            Assert.Equal( "wayscriber", launcher );
            Assert.Equal( 0, calls );
        }
        finally
        {
            root.Delete( true );
        }
    }

    private static (string Companion, string Home, string Expected) PrepareInstallation( string root, LauncherLayout layout )
    {
        // The home installer's release sits under home's own prefix, and its launcher links there.
        var relative = layout switch
        {
            LauncherLayout.LocalRelease => "lib/wayscriber/releases/release.A",
            LauncherLayout.DefaultHome => "home/.local/lib/wayscriber/releases/release.A",
            _ => "lib/wayscriber"
        };
        var library = Directory.CreateDirectory( Path.Combine( root, relative ) ).FullName;
        var name = layout == LauncherLayout.LocalRelease ? "wayscriber" : "wayscriber";
        var expected = Path.Combine( library, name );
        File.WriteAllText( expected, "overlay" );
        var companion = Directory.CreateDirectory( Path.Combine( library, "configurator" ) ).FullName;
        var home = Path.Combine( root, "home" );
        if ( layout is LauncherLayout.PackagePrefix or LauncherLayout.LocalRelease or LauncherLayout.ForeignPrefix )
        {
            var bin = Directory.CreateDirectory( Path.Combine( root, "bin" ) ).FullName;
            var launcher = Path.Combine( bin, "wayscriber" );
            var target = expected;
            if ( layout == LauncherLayout.ForeignPrefix )
            {
                target = Path.Combine( root, "foreign" );
                File.WriteAllText( target, "foreign" );
            }

            File.CreateSymbolicLink( launcher, target );
            if ( layout != LauncherLayout.ForeignPrefix )
            {
                expected = launcher;
            }
        }

        if ( layout == LauncherLayout.DefaultHome )
        {
            var bin = Directory.CreateDirectory( Path.Combine( home, ".local/bin" ) ).FullName;
            var launcher = Path.Combine( bin, "wayscriber" );
            File.CreateSymbolicLink( launcher, expected );
            expected = launcher;
        }

        return (companion, home, expected);
    }
}
