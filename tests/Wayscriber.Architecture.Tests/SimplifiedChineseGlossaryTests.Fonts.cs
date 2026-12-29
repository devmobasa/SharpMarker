using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text;
using HarfBuzzSharp;
using SkiaSharp;
using SkiaSharp.HarfBuzz;
using Wayscriber.Domain;
using Wayscriber.Rendering;

namespace Wayscriber.Architecture.Tests;

public sealed partial class SimplifiedChineseGlossaryTests
{
    [Fact]
    public void CatalogueScalarInputMatchesEveryTypedChineseAreaAndFixtureShapesWithoutMissingGlyphs( )
    {
        var captions = SampleChineseCatalogue( );
        Assert.NotEmpty( captions );
        var scalars = CatalogueScalars( captions );
        var root = ProjectModel.RepositoryRoot( );
        var generated = Path.Combine( root, FontNames.GeneratedScalars );
        Directory.CreateDirectory( Path.GetDirectoryName( generated )! );
        File.WriteAllText( generated, scalars );
        var committed = File.ReadAllText( Path.Combine( root, FontNames.ScalarInput ) );
        Assert.True( string.Equals( committed, scalars, StringComparison.Ordinal ),
            $"Committed Chinese scalar list {FontNames.ScalarInput} does not match the shipped Simplified Chinese catalogues. " +
            $"Copy {FontNames.GeneratedScalars} to {FontNames.ScalarInput} and rebuild {FontNames.Fixture} with 'smtool fonts subset' " +
            "(see tests/Wayscriber.TestSupport/Fixtures/InterfaceLanguages/README.md)." );

        var bytes = File.ReadAllBytes( Path.Combine( root, FontNames.Fixture ) );
        using var data = SKData.CreateCopy( bytes );
        using var face = SKTypeface.FromData( data );
        using var font = new SKFont( face, 14 );
        foreach ( var scalar in scalars.EnumerateRunes( ).Where( scalar => !Rune.IsControl( scalar ) ) )
        {
            Assert.True( font.ContainsGlyph( scalar.Value ), $"Missing catalogue glyph U+{scalar.Value:X4}: {scalar}" );
        }

        using var shaper = new SKShaper( face );
        var latin = File.ReadAllBytes( Path.Combine( root, FontNames.LatinFixture ) );
        using var engine = new SkiaTextLayoutEngine( latin, fallbackFont: bytes );
        foreach ( var caption in captions )
        {
            using var buffer = new HarfBuzzSharp.Buffer( );
            // Line breaks and other controls have no painted glyph; cmap input excludes them too.
            var visible = string.Concat( caption.EnumerateRunes( ).Where( scalar => !Rune.IsControl( scalar ) ) );
            buffer.AddUtf16( visible );
            buffer.GuessSegmentProperties( );
            buffer.Language = new Language( FontNames.Language );
            var shaped = shaper.Shape( buffer, font );
            Assert.True( !shaped.Codepoints.Contains( 0u ), $"Shaping produced .notdef: {caption}" );
            Assert.NotNull( engine.Layout( caption, new TextStyle( "Sans", 14 ), null, FontNames.Language ) );
        }
    }

    private static string CatalogueScalars( IEnumerable<string> captions )
    {
        var ascii = Enumerable.Range( FontNames.FirstAscii, FontNames.AsciiCount ).Select( value => new Rune( value ) );
        var scalars = captions
            .Append( FontNames.FormProbe )
            .SelectMany( value => value.EnumerateRunes( ) )
            .Concat( ascii )
            .Where( scalar => !Rune.IsControl( scalar ) )
            .Distinct( )
            .OrderBy( scalar => scalar.Value );

        return string.Concat( scalars ) + "\n";
    }

    private static string[] SampleChineseCatalogue( )
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

            return ChineseCatalogueStrings( ).Distinct( StringComparer.Ordinal ).ToArray( );
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    private static IEnumerable<string> ChineseCatalogueStrings( )
    {
        foreach ( var translated in TranslatedAreas( ) )
        {
            var literals = new List<string>( );
            var area = CreateForFontAudit( translated.Chinese!, literals );
            foreach ( var literal in literals )
            {
                yield return literal;
            }

            foreach ( var (member, value) in AreaValues( translated.Contract, area ) )
            {
                foreach ( var caption in DisplayStrings( member, value ) )
                {
                    yield return caption;
                }
            }
        }
    }

    private static object CreateForFontAudit( object area, List<string> literals )
    {
        var type = area.GetType( );
        var constructor = type.GetConstructor( [typeof( Func<string, string> )] );
        if ( constructor is null )
        {
            var patterns = type
                .GetProperties( LocalNames.InstanceMembers )
                .Where( IsPattern )
                .Select( pattern => ( string ) pattern.GetValue( area )! );

            literals.AddRange( patterns );

            return area;
        }

        string Capture( string value )
        {
            literals.Add( value );

            return value;
        }

        // Capture typed message templates too, including branches a representative call does not take.
        return constructor.Invoke( [new Func<string, string>( Capture )] );
    }

    private static IEnumerable<string> DisplayStrings( string member, object? value )
    {
        if ( value is string caption )
        {
            yield return caption;

            yield break;
        }

        if ( value is IEnumerable entries )
        {
            foreach ( var entry in entries )
            {
                var content = entry!.GetType( ).GetProperty( LocalNames.KeyProperty ) is null ? entry : EntryValue( entry );
                foreach ( var text in DisplayStrings( member + "[]", content ) )
                {
                    yield return text;
                }
            }

            yield break;
        }

        if ( value is null || value.GetType( ).IsPrimitive || value.GetType( ).IsEnum )
        {
            yield break;
        }

        foreach ( var property in value.GetType( ).GetProperties( LocalNames.InstanceMembers ).Where( IsDisplayProperty ) )
        {
            foreach ( var text in DisplayStrings( member + "." + property.Name, property.GetValue( value ) ) )
            {
                yield return text;
            }
        }

        var fields = value.GetType( ).GetFields( BindingFlags.Instance | BindingFlags.Public ).Where( field => field.FieldType == typeof( string ) );
        foreach ( var field in fields )
        {
            if ( field.Name != LocalNames.TupleFirst || !member.StartsWith( LocalNames.LayoutSections, StringComparison.Ordinal ) )
            {
                yield return ( string ) field.GetValue( value )!;
            }
        }
    }

    private static class FontNames
    {
        internal const string ScalarInput = "tests/Wayscriber.TestSupport/Fixtures/InterfaceLanguages/catalogue-scalars.txt";

        internal const string GeneratedScalars = "artifacts/interface-languages/catalogue-scalars.txt";

        internal const string Fixture = "tests/Wayscriber.TestSupport/Fixtures/InterfaceLanguages/NotoSansCJKsc-Catalogue.otf";

        internal const string LatinFixture = "tests/Wayscriber.TestSupport/Fixtures/ExportBaseline/LiberationSans-Regular.ttf";

        internal const string Language = "zh-Hans";

        internal const string FormProbe = "骨直令";

        internal const int FirstAscii = 32;

        internal const int AsciiCount = 95;
    }
}
