using SharpMarker.Config;

namespace SharpMarker.Tooling;

/// <summary>
/// The desktop entries and user service a release installs under <c>/usr</c>. The overlay's entry and the service are the ones the
/// application itself writes for <c>--install-desktop-entry</c> and <c>--install-service</c> (<see cref="IntegrationFiles"/>), with the
/// identity's display name and an <c>Icon</c>; the Configurator's entry follows Wayscriber's. Each package format replaces the
/// <c>/usr/bin/</c> prefix where it installs elsewhere.
/// </summary>
public static class DesktopIntegration
{
    public const string BinaryFolder = "/usr/bin/";

    private const string KeySeparator = "=";

    private const string NameKey = "Name";

    private const string ExecKey = "Exec";

    private const string DescriptionKey = "Description";

    private const string ApplicationName = "Wayscriber";

    public static string Launcher( PackageIdentity identity ) => BinaryFolder + identity.Binary;

    public static string ConfiguratorLauncher( PackageIdentity identity ) => BinaryFolder + identity.ConfiguratorBinary;

    /// <summary>The overlay's entry: the application's own, named after the identity, with <c>TryExec</c> and <c>Icon</c> after <c>Exec</c>.</summary>
    public static string DesktopEntry( PackageIdentity identity )
    {
        var lines = Lines( IntegrationFiles.DesktopEntry( Launcher( identity ) ) );
        Replace( lines, NameKey, identity.DisplayName );

        var exec = lines.FindIndex( line => line.StartsWith( ExecKey + KeySeparator, StringComparison.Ordinal ) );
        lines.Insert( exec + 1, "TryExec=" + Launcher( identity ) );
        lines.Insert( exec + 2, "Icon=" + identity.Icon );

        return string.Join( '\n', lines ) + "\n";
    }

    /// <summary>The application's own user service, described with the identity's display name.</summary>
    public static string Service( PackageIdentity identity )
    {
        var lines = Lines( IntegrationFiles.Service( Launcher( identity ) ) );
        var description = Value( lines, DescriptionKey );
        Replace( lines, DescriptionKey, description.Replace( ApplicationName, identity.DisplayName, StringComparison.Ordinal ) );

        return string.Join( '\n', lines ) + "\n";
    }

    /// <summary>The standalone Configurator's entry, in the shape of Wayscriber's <c>wayscriber-configurator.desktop</c>.</summary>
    public static string ConfiguratorEntry( PackageIdentity identity ) =>
        $"""
         [Desktop Entry]
         Type=Application
         Name={identity.DisplayName} Configurator
         Name[zh_CN]={identity.DisplayName} 配置器
         GenericName=Application Preferences
         GenericName[zh_CN]=应用程序首选项
         Comment=Configure {identity.DisplayName} drawing options and shortcuts
         Comment[zh_CN]=配置 {identity.DisplayName} 绘图选项和快捷键
         Exec="{ConfiguratorLauncher( identity )}"
         TryExec={ConfiguratorLauncher( identity )}
         Icon={identity.ConfiguratorIcon}
         Terminal=false
         Categories=Settings;
         Keywords=settings;configuration;draw;annotate;wayland;{identity.Package};
         Keywords[zh_CN]=设置;配置;绘图;标注;语言;settings;configuration;draw;annotate;language;wayland;{identity.Package};
         StartupNotify=false

         """;

    private static List<string> Lines( string text ) => text
        .TrimEnd( '\n' )
        .Split( '\n' )
        .ToList( );

    private static string Value( List<string> lines, string key ) => lines
        .Single( line => line.StartsWith( key + KeySeparator, StringComparison.Ordinal ) )[(key.Length + KeySeparator.Length)..];

    private static void Replace( List<string> lines, string key, string value )
    {
        var index = lines.FindIndex( line => line.StartsWith( key + KeySeparator, StringComparison.Ordinal ) );
        if ( index < 0 )
        {
            throw new InvalidDataException( "The application's integration file has no " + key + " line." );
        }

        lines[index] = key + KeySeparator + value;
    }
}
