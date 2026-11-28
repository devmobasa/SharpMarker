using System.Buffers.Binary;
using System.Text;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class InterfaceLanguageFontNoticeTests
{
    [Theory]
    [InlineData( 7, "Noto is a trademark of Google Inc." )]
    [InlineData( 13, "This Font Software is licensed under the SIL Open Font License, Version 1.1." )]
    [InlineData( 14, "http://scripts.sil.org/OFL" )]
    public void CommittedFixtureRetainsTrademarkAndFontLicenceMetadata( int nameId, string expected )
    {
        foreach ( var fixture in LocalNames.Fixtures )
        {
            var file = Path.Combine( AppContext.BaseDirectory, "Fixtures", "InterfaceLanguages", fixture );
            using var face = SKTypeface.FromFile( file );
            var table = face.GetTableData( LocalNames.NameTableTag );
            var names = ReadWindowsNames( table, nameId );
            Assert.Contains( names, value => value.Contains( expected, StringComparison.Ordinal ) );
        }
    }

    private static List<string> ReadWindowsNames( byte[] table, int nameId )
    {
        var count = Read( table, LocalNames.RecordCountOffset );
        var strings = Read( table, LocalNames.StringStorageOffset );
        var names = new List<string>( );
        for ( var index = 0; index < count; index++ )
        {
            var start = LocalNames.HeaderBytes + index * LocalNames.RecordBytes;
            var record = table.AsSpan( start, LocalNames.RecordBytes );
            if ( Read( record, 0 ) != LocalNames.WindowsPlatform || Read( record, LocalNames.NameIdOffset ) != nameId )
            {
                continue;
            }

            var length = Read( record, LocalNames.LengthOffset );
            var offset = strings + Read( record, LocalNames.OffsetOffset );
            names.Add( Encoding.BigEndianUnicode.GetString( table, offset, length ) );
        }

        return names;
    }

    private static ushort Read( ReadOnlySpan<byte> bytes, int offset ) => BinaryPrimitives.ReadUInt16BigEndian( bytes[offset..] );
}

file static class LocalNames
{
    internal static readonly string[] Fixtures = ["NotoSansCJKsc-Spike.otf", "NotoSansCJKsc-Catalogue.otf"];

    internal const uint NameTableTag = 0x6e616d65;

    internal const int RecordCountOffset = 2;

    internal const int StringStorageOffset = 4;

    internal const int HeaderBytes = 6;

    internal const int RecordBytes = 12;

    internal const int WindowsPlatform = 3;

    internal const int NameIdOffset = 6;

    internal const int LengthOffset = 8;

    internal const int OffsetOffset = 10;
}
