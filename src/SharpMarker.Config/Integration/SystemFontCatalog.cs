using System.Runtime.InteropServices;

namespace SharpMarker.Config;

/// <summary>One background enumeration per process through CoreText on macOS and fontconfig on Linux.</summary>
public static class SystemFontCatalog
{
    private static FontCatalog? _ready;

    private static readonly Lazy<Task<FontCatalog>> Cached = new( ( ) => Task.Run( ( ) =>
    {
        var fonts = OperatingSystem.IsWindows( )
            ? Ready ?? new( [], error: "Windows font enumeration is unavailable; enter the font family by name." )
            : OperatingSystem.IsMacOS( ) ? CoreTextFonts.Load( ) : Fontconfig.Load( );
        Volatile.Write( ref _ready, fonts );

        return fonts;
    } ) );

    public static Task<FontCatalog> LoadAsync( ) => OperatingSystem.IsWindows( ) && Ready is { } fonts ? Task.FromResult( fonts ) : Cached.Value;

    public static void SetWindowsFamilies( IEnumerable<FontFamily> families ) => Volatile.Write( ref _ready, new( families ) );

    public static FontCatalog? Ready => Volatile.Read( ref _ready );
}

internal static partial class Fontconfig
{
    private const string Library = "libfontconfig.so.1";

    private const int DifferentLanguageResult = 2;

    /// <summary>Byte offset of <c>FcPattern** fonts</c> in <c>FcFontSet { int nfont; int sfont; FcPattern** fonts; }</c>.</summary>
    private const int FontsPointerOffset = 2 * sizeof( int );

    internal static FontCatalog Load( )
    {
        try
        {
            return Enumerate( );
        }
        catch ( Exception error ) when ( error is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException or InvalidOperationException )
        {
            return new( [], issue: new FontCatalogIssue( FontCatalogIssueKind.Unavailable, error.Message ) );
        }
    }

    private static FontCatalog Enumerate( )
    {
        using var config = new Handle( FcInitLoadConfigAndFonts( ), Kind.Config );
        using var pattern = new Handle( FcPatternCreate( ), Kind.Pattern );
        using var objects = new Handle( FcObjectSetCreate( ), Kind.Objects );
        if ( config.IsInvalid ||
             pattern.IsInvalid ||
             objects.IsInvalid ||
             FcObjectSetAdd( objects, "family" ) == 0 ||
             FcObjectSetAdd( objects, "lang" ) == 0 ||
             FcObjectSetAdd( objects, "spacing" ) == 0 )
        {
            throw new InvalidOperationException( "Fontconfig could not initialize its family list." );
        }

        using var fonts = new Handle( FcFontList( config, pattern, objects ), Kind.Fonts );
        if ( fonts.IsInvalid )
        {
            throw new InvalidOperationException( "Fontconfig could not list installed families." );
        }

        var handle = fonts.DangerousGetHandle( );
        var count = Marshal.ReadInt32( handle );
        var list = Marshal.ReadIntPtr( handle, FontsPointerOffset );
        var families = new List<FontFamily>( );
        for ( var index = 0; index < count; index++ )
        {
            var font = Marshal.ReadIntPtr( list, index * nint.Size );
            var monospace = FcPatternGetInteger( font, "spacing", 0, out var spacing ) == 0 && spacing is 100 or 110;
            var chinese = FcPatternGetLangSet( font, "lang", 0, out var languages ) == 0 &&
                FcLangSetHasLang( languages, "zh-cn" ) < DifferentLanguageResult;
            for ( var nameIndex = 0; FcPatternGetString( font, "family", nameIndex, out var name ) == 0; nameIndex++ )
            {
                if ( Marshal.PtrToStringUTF8( name ) is { Length: > 0 } family )
                {
                    families.Add( new( family, monospace, chinese ) );
                }
            }
        }

        GC.KeepAlive( fonts );

        return families.Count > 0 ? new( families ) : new( [], issue: new FontCatalogIssue( FontCatalogIssueKind.NoFonts ) );
    }

    private enum Kind
    {
        Config, Pattern, Objects, Fonts
    }

    private sealed class Handle : SafeHandle
    {
        private readonly Kind _kind;

        internal Handle( nint value, Kind kind ) : base( 0, ownsHandle: true )
        {
            _kind = kind;
            SetHandle( value );
        }

        public override bool IsInvalid => handle == 0;

        protected override bool ReleaseHandle( )
        {
            switch ( _kind )
            {
                case Kind.Config:
                    FcConfigDestroy( handle );

                    break;
                case Kind.Pattern:
                    FcPatternDestroy( handle );

                    break;
                case Kind.Objects:
                    FcObjectSetDestroy( handle );

                    break;
                case Kind.Fonts:
                    FcFontSetDestroy( handle );

                    break;
            }

            return true;
        }
    }

    [LibraryImport( Library )]
    private static partial nint FcInitLoadConfigAndFonts( );

    [LibraryImport( Library )]
    private static partial nint FcPatternCreate( );

    [LibraryImport( Library )]
    private static partial nint FcObjectSetCreate( );

    [LibraryImport( Library, StringMarshalling = StringMarshalling.Utf8 )]
    private static partial int FcObjectSetAdd( Handle objects, string name );

    [LibraryImport( Library )]
    private static partial nint FcFontList( Handle config, Handle pattern, Handle objects );

    [LibraryImport( Library, StringMarshalling = StringMarshalling.Utf8 )]
    private static partial int FcPatternGetString( nint pattern, string name, int index, out nint value );

    [LibraryImport( Library, StringMarshalling = StringMarshalling.Utf8 )]
    private static partial int FcPatternGetInteger( nint pattern, string name, int index, out int value );

    [LibraryImport( Library, StringMarshalling = StringMarshalling.Utf8 )]
    private static partial int FcPatternGetLangSet( nint pattern, string name, int index, out nint value );

    [LibraryImport( Library, StringMarshalling = StringMarshalling.Utf8 )]
    private static partial int FcLangSetHasLang( nint languages, string language );

    [LibraryImport( Library )]
    private static partial void FcConfigDestroy( nint config );

    [LibraryImport( Library )]
    private static partial void FcPatternDestroy( nint pattern );

    [LibraryImport( Library )]
    private static partial void FcObjectSetDestroy( nint objects );

    [LibraryImport( Library )]
    private static partial void FcFontSetDestroy( nint fonts );
}
