using System.Text.Json;
using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed class PdfConfigTests
{
    [Theory]
    [InlineData( -10, 1, 0, 1 )]
    [InlineData( 20, 20, 20, 20 )]
    [InlineData( 20000, 14400, 240, 72 )]
    [InlineData( float.NaN, 800, 0, 10 )]
    [InlineData( float.PositiveInfinity, 800, 0, 10 )]
    public void SizesAndMarginsAreFiniteAndBounded( float input, float dimension, float margin, float font )
    {
        var normalized = new PdfConfig
        {
            CustomWidth = input,
            CustomHeight = input,
            PageMargin = input,
            LabelMargin = input,
            LabelFontSize = input,
            ContentSourcePadding = input
        }.Normalize( );

        Assert.Equal( dimension, normalized.CustomWidth );
        Assert.Equal( float.IsFinite( input ) ? dimension : 600, normalized.CustomHeight );
        Assert.Equal( margin, normalized.PageMargin );
        Assert.Equal( float.IsFinite( input ) ? margin : 12, normalized.LabelMargin );
        Assert.Equal( font, normalized.LabelFontSize );
        Assert.Equal( float.IsFinite( input ) ? Math.Clamp( input, 0, 1000 ) : 24, normalized.ContentSourcePadding );
    }

    [Fact]
    public void UnknownEnumValuesAndInvalidTemplatesReturnToDefaults( )
    {
        var normalized = new PdfConfig
        {
            PageSize = ( PdfPageSize ) 99,
            Orientation = ( PdfOrientation ) 99,
            Fit = ( PdfFit ) 99,
            LabelPosition = ( PdfLabelPosition ) 99,
            LabelContent = ( PdfLabelContent ) 99,
            LabelTemplate = "{missing}"
        }.Normalize( );

        Assert.Equal( new PdfConfig( ), normalized );
    }

    [Theory]
    [InlineData( "{{ {board_name} }} {page}/{pages}", true )]
    [InlineData( "{app_board}/{app_boards} {export_board}/{export_boards} {document_page}/{document_pages} {page_name}", true )]
    [InlineData( "{missing}", false )]
    [InlineData( "{board_name", false )]
    [InlineData( "{}", false )]
    [InlineData( "{board_{name}}", false )]
    [InlineData( "oops }", false )]
    [InlineData( "", false )]
    [InlineData( null, false )]
    public void TemplatesAcceptOnlyKnownPlaceholdersAndEscapedBraces( string? template, bool valid )
    {
        Assert.Equal( valid, PdfLabelTemplate.Valid( template ) );
    }

    [Fact]
    public void ExpansionDoesNotInterpretNamesAsTemplatesAndKeepsOneLine( )
    {
        Assert.Equal( "{ Name {page}\n? }".Replace( '\n', ' ' ), PdfLabelTemplate.Expand( "{{ {board_name} }}", _ => "Name {page}\n?" ) );
        Assert.False( PdfLabelTemplate.Valid( new string( 'x', 1025 ) ) );
    }

    [Theory]
    [InlineData( '\n' )]
    [InlineData( '\r' )]
    [InlineData( '\u2028' )]
    [InlineData( '\u2029' )]
    [InlineData( '\u0085' )]
    [InlineData( '\v' )]
    [InlineData( '\f' )]
    [InlineData( '\t' )]
    public void LabelsNormalizeSeparatorsInBothLiteralTemplatesAndSubstitutedNames( char separator )
    {
        var text = "Header" + separator + "Footer";

        Assert.Equal( "Header Footer", PdfLabelTemplate.Expand( text, _ => "unused" ) );
        Assert.Equal( "Header Footer", PdfLabelTemplate.Expand( "{board_name}", _ => text ) );
    }

    [Fact]
    public void OptionsRoundTripThroughTheSourceGeneratedConfigContract( )
    {
        var config = new AppConfig
        {
            Pdf = new( )
            {
                PageSize = PdfPageSize.Letter,
                Orientation = PdfOrientation.Portrait,
                Fit = PdfFit.FitContentToPage,
                CustomWidth = 300,
                CustomHeight = 400,
                PageMargin = 30,
                ContentSourcePadding = 40,
                Labels = true,
                LabelPosition = PdfLabelPosition.TopRight,
                LabelContent = PdfLabelContent.PageName,
                LabelTemplate = "{page_name}",
                LabelFontSize = 12,
                LabelMargin = 18
            }
        };

        var json = ConfigurationStore.Format( config );
        Assert.Equal( config.Pdf, JsonSerializer.Deserialize( json, ConfigJson.Default.AppConfig )!.Pdf );
    }
}
