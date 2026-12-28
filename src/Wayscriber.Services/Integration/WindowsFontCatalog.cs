using SkiaSharp;
using Wayscriber.Config;

namespace Wayscriber.Services.Integration;

/// <summary>Enumerates installed Windows font families through SkiaSharp's DirectWrite font manager off the UI thread.</summary>
public static class WindowsFontCatalog
{
    private const char VerticalPrefix = '@';

    private const char ChineseSample = '中';

    public static void Register( )
    {
        if ( !OperatingSystem.IsWindows( ) )
        {
            return;
        }

        SystemFontCatalog.SetWindowsLoader( Load );
        _ = SystemFontCatalog.LoadAsync( );
    }

    internal static FontCatalog Load( )
    {
        try
        {
            return LoadFrom( SKFontManager.Default );
        }
        catch ( Exception error ) when ( error is InvalidOperationException or DllNotFoundException or EntryPointNotFoundException or
            BadImageFormatException or TypeInitializationException )
        {
            return new( [], issue: new FontCatalogIssue( FontCatalogIssueKind.Unavailable, error.Message ) );
        }
    }

    internal static FontCatalog LoadFrom( SKFontManager manager )
    {
        ArgumentNullException.ThrowIfNull( manager );

        var families = new List<FontFamily>( );
        foreach ( var name in manager.GetFontFamilies( ) )
        {
            if ( string.IsNullOrWhiteSpace( name ) || name[0] == VerticalPrefix )
            {
                continue;
            }

            families.Add( ReadFamily( manager, name ) );
        }

        return families.Count > 0 ? new( families ) : new( [], issue: new FontCatalogIssue( FontCatalogIssueKind.NoFonts ) );
    }

    private static FontFamily ReadFamily( SKFontManager manager, string name )
    {
        using var face = manager.MatchFamily( name );
        if ( face is null )
        {
            return new( name );
        }

        using var font = new SKFont( face );
        var chinese = font.ContainsGlyph( ChineseSample );

        return new( name, face.IsFixedPitch, chinese );
    }
}
