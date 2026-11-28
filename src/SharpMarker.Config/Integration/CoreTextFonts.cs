using System.Runtime.InteropServices;

namespace SharpMarker.Config;

/// <summary>Public CoreText enumeration; every retained native value belongs to this enumeration's worker.</summary>
internal static partial class CoreTextFonts
{
    internal static FontCatalog Load( )
    {
        try
        {
            return Enumerate( );
        }
        catch ( Exception error ) when ( error is DllNotFoundException or EntryPointNotFoundException or InvalidOperationException )
        {
            return new( [], issue: new FontCatalogIssue( FontCatalogIssueKind.Unavailable, error.Message ) );
        }
    }

    private static FontCatalog Enumerate( )
    {
        var array = CTFontManagerCopyAvailableFontFamilyNames( );
        if ( array == 0 )
        {
            throw new InvalidOperationException( "CoreText could not list installed families." );
        }

        try
        {
            var families = new List<FontFamily>( );
            var count = CFArrayGetCount( array );
            for ( nint index = 0; index < count; index++ )
            {
                families.Add( ReadFamily( CFArrayGetValueAtIndex( array, index ) ) );
            }

            return new( families );
        }
        finally
        {
            CFRelease( array );
        }
    }

    private static unsafe FontFamily ReadFamily( nint name )
    {
        var length = CFStringGetLength( name );
        var characters = new char[checked(( int ) length)];
        fixed ( char* buffer = characters )
        {
            CFStringGetCharacters( name, new( 0, length ), buffer );
        }

        var family = new string( characters );

        var font = CTFontCreateWithName( name, EnumerationFontSizePoints, 0 );
        if ( font == 0 )
        {
            return new( family );
        }

        try
        {
            var sample = ChineseSample;
            ushort glyph = 0;
            var chinese = CTFontGetGlyphsForCharacters( font, &sample, &glyph, 1 ) != 0 && glyph != 0;
            var monospace = (CTFontGetSymbolicTraits( font ) & MonospaceTrait) != 0;

            return new( family, monospace, chinese );
        }
        finally
        {
            CFRelease( font );
        }
    }

    private const string CoreText = "/System/Library/Frameworks/CoreText.framework/CoreText";

    private const string CoreFoundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";

    private const double EnumerationFontSizePoints = 12;

    private const uint MonospaceTrait = 1 << 10;

    private const char ChineseSample = '中';

    [StructLayout( LayoutKind.Sequential )]
    private readonly record struct Range( nint Location, nint Length );

    [LibraryImport( CoreText )]
    private static partial nint CTFontManagerCopyAvailableFontFamilyNames( );

    [LibraryImport( CoreText )]
    private static partial nint CTFontCreateWithName( nint name, double size, nint matrix );

    [LibraryImport( CoreText )]
    private static partial uint CTFontGetSymbolicTraits( nint font );

    [LibraryImport( CoreText )]
    private static unsafe partial byte CTFontGetGlyphsForCharacters( nint font, char* characters, ushort* glyphs, nint count );

    [LibraryImport( CoreFoundation )]
    private static partial void CFRelease( nint value );

    [LibraryImport( CoreFoundation )]
    private static partial nint CFArrayGetCount( nint array );

    [LibraryImport( CoreFoundation )]
    private static partial nint CFArrayGetValueAtIndex( nint array, nint index );

    [LibraryImport( CoreFoundation )]
    private static partial nint CFStringGetLength( nint text );

    [LibraryImport( CoreFoundation )]
    private static unsafe partial void CFStringGetCharacters( nint text, Range range, char* buffer );
}
