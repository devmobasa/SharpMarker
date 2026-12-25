using System.Globalization;
using System.Text;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SkiaSharp;

namespace SharpMarker.App.Mac.Tests;

public sealed class PdfImportNativeTests
{
    [AvaloniaFact]
    public async Task NativePickerImportsANewBoardAndRetainsItsPixels( )
    {
        if ( !OperatingSystem.IsMacOS( ) )
        {
            Assert.Skip( "CoreGraphics requires macOS." );
        }

        using var directory = new PreviewTemporaryDirectory( );
        using var session = new PreviewSession( new PreviewSessionServices { Time = new ReadinessTestTime( ) } ) { PdfImporter = new( MacPdfDocument.Open ) };
        var dialogs = new PdfDialogs { Path = WritePdf( directory ) };
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, dialogs, directory.File( "settings.json" ) );
        PreviewTestSteps.ShowPanel( panel );
        session.AddTestScene( );
        var before = session.Snapshot.Document;

        session.Execute( CommandNames.ImportPdf );
        await session.PdfWork;
        EditingTestHost.Pump( );

        Assert.Equal( 1, dialogs.Calls );
        Assert.Equal( before.Boards.Length + 1, session.Snapshot.Document.Boards.Length );
        Assert.Equal( "-chosen ü", session.Snapshot.Document.ActiveBoard.Name );
        Assert.Equal( "Page 1", session.Snapshot.Document.Active.Name );
        Assert.IsType<ImageBackground>( session.Snapshot.Document.Active.Background );
        Assert.Single( session.ImageAssets );
        Assert.True( session.HasChanges );
        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.PdfImport ) );
        Assert.Equal( 1, PreviewTestSteps.PdfImportActivity( session ).Done );
        Assert.True( panel.IsDrawing );
    }

    [Theory]
    [InlineData( 1, 1 )]
    [InlineData( 2, 0 )]
    public void NativeMultiPageOrderAndOmissionsMatchTheRequest( int mostPages, int omitted )
    {
        if ( !OperatingSystem.IsMacOS( ) )
        {
            Assert.Skip( "CoreGraphics requires macOS." );
        }

        using var directory = new PreviewTemporaryDirectory( );
        var path = directory.File( "Pages.pdf" );
        using ( var stream = File.Create( path ) )
        {
            using var pdf = SKDocument.CreatePdf( stream );

            // first page
            var first = pdf.BeginPage( 144, 72 );
            first.Clear( SKColors.Red );
            pdf.EndPage( );

            // second page
            var second = pdf.BeginPage( 72, 144 );
            second.Clear( SKColors.Blue );
            pdf.EndPage( );

            pdf.Close( );
        }

        var importer = new PreviewPdfImporter( MacPdfDocument.Open );

        using var result = importer.Import( path, 72, mostPages, long.MaxValue, null, CancellationToken.None );

        Assert.True( result.TryGetValue( out var imported ), result.Describe( UiText.English ) );
        Assert.Equal( mostPages, imported.Pages.Length );
        Assert.Equal( omitted, imported.LeftOut );

        using var red = SKBitmap.Decode( imported.Pages[0].Png.ToArray( ) );
        Assert.Equal( 144, red.Width );
        Assert.Equal( 72, red.Height );
        Assert.Equal( SKColors.Red, red.GetPixel( 20, 20 ) );

        if ( mostPages == 2 )
        {
            using var blue = SKBitmap.Decode( imported.Pages[1].Png.ToArray( ) );
            Assert.Equal( 72, blue.Width );
            Assert.Equal( 144, blue.Height );
            Assert.Equal( SKColors.Blue, blue.GetPixel( 20, 20 ) );
        }
    }

    [Theory]
    [InlineData( 0, 72, 144, 72 )]
    [InlineData( 90, 72, 72, 144 )]
    [InlineData( 180, 144, 288, 144 )]
    [InlineData( 270, 72, 72, 144 )]
    [InlineData( 0, 300, 2400, 1200 )]
    public void NativePagesRespectDensityRotationOriginAndWhitePaper( int rotation, int dpi, int width, int height )
    {
        if ( !OperatingSystem.IsMacOS( ) )
        {
            Assert.Skip( "CoreGraphics requires macOS." );
        }

        using var directory = new PreviewTemporaryDirectory( );
        var path = WritePdf( directory, rotation, dpi == 300 ? 10 : 1 );
        var progress = new List<int>( );
        var importer = new PreviewPdfImporter( MacPdfDocument.Open );

        using var result = importer.Import( path, dpi, 10, long.MaxValue, ( done, _ ) => progress.Add( done ), CancellationToken.None );

        Assert.True( result.TryGetValue( out var imported ), result.Describe( UiText.English ) );
        var page = Assert.Single( imported.Pages );
        Assert.Equal( width, page.Asset.Width );
        Assert.Equal( height, page.Asset.Height );
        Assert.Equal( "image/png", page.Asset.MediaType );
        Assert.Equal( [1], progress );

        using var bitmap = SKBitmap.Decode( page.Png.ToArray( ) );
        Assert.Equal( SKColors.White, bitmap.GetPixel( width / 2, height / 2 ) );
        var corner = rotation switch
        {
            90 => bitmap.GetPixel( width - 5, 5 ),
            180 => bitmap.GetPixel( width - 5, height - 5 ),
            270 => bitmap.GetPixel( 5, height - 5 ),
            _ => bitmap.GetPixel( 5, 5 )
        };
        Assert.Equal( SKColors.Red, corner );
        Assert.Equal( [path], Directory.GetFiles( directory.Root ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void NativeDamagedAndPasswordProtectedFilesAreTypedFailures( bool encrypted )
    {
        if ( !OperatingSystem.IsMacOS( ) )
        {
            Assert.Skip( "CoreGraphics requires macOS." );
        }

        using var directory = new PreviewTemporaryDirectory( );
        var path = WritePdf( directory, encrypted: encrypted );
        if ( !encrypted )
        {
            File.WriteAllText( path, "not a PDF" );
        }

        var importer = new PreviewPdfImporter( MacPdfDocument.Open );

        using var result = importer.Import( path, 72, 10, long.MaxValue, null, CancellationToken.None );

        Assert.False( result.TryGetValue( out _ ) );
        var notice = Assert.IsType<FixedWorkerNotice>( result.Failure!.Feedback );
        Assert.Equal( encrypted ? WorkerNoticeId.PdfPasswordProtected : WorkerNoticeId.PdfDamaged, notice.Kind );
    }

    internal static string WritePdf( PreviewTemporaryDirectory directory, int rotation = 0, int factor = 1, bool encrypted = false )
    {
        var path = directory.File( "-chosen ü.pdf" );
        var width = 144 * factor;
        var height = 72 * factor;
        var content = FormattableString.Invariant( $"1 0 0 rg 10 {20 + height - height / 4} {width / 4} {height / 4} re f\n" );
        string[] objects =
        [
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            FormattableString.Invariant( $"<< /Type /Page /Parent 2 0 R /MediaBox [10 20 {10 + width} {20 + height}] /Rotate {rotation}" ) +
                " /Resources << >> /Contents 4 0 R >>",
            $"<< /Length {content.Length.ToString( CultureInfo.InvariantCulture )} >>\nstream\n{content}endstream",
            "<< /Filter /Standard /V 1 /R 2 /Length 40 /O <0000000000000000000000000000000000000000000000000000000000000000> " +
                "/U <0000000000000000000000000000000000000000000000000000000000000000> /P -4 >>"
        ];
        var pdf = new StringBuilder( "%PDF-1.4\n" );
        var offsets = new List<int> { 0 };
        var count = encrypted ? objects.Length : objects.Length - 1;
        for ( var index = 0; index < count; index++ )
        {
            offsets.Add( pdf.Length );
            pdf.Append( FormattableString.Invariant( $"{index + 1} 0 obj\n{objects[index]}\nendobj\n" ) );
        }

        var xref = pdf.Length;
        pdf.Append( FormattableString.Invariant( $"xref\n0 {count + 1}\n0000000000 65535 f \n" ) );
        foreach ( var offset in offsets.Skip( 1 ) )
        {
            pdf.Append( offset.ToString( "D10", CultureInfo.InvariantCulture ) ).Append( " 00000 n \n" );
        }

        var protection = encrypted ? "/Encrypt 5 0 R /ID [<00112233445566778899aabbccddeeff> <00112233445566778899aabbccddeeff>]" : "";
        pdf.Append( FormattableString.Invariant( $"trailer\n<< /Size {count + 1} /Root 1 0 R {protection} >>\nstartxref\n{xref}\n%%EOF\n" ) );
        File.WriteAllText( path, pdf.ToString( ), Encoding.ASCII );

        return path;
    }

}
