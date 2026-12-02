using System.Text;
using System.Text.Json.Nodes;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Import;

namespace SharpMarker.Services.Tests;

public sealed partial class WayscriberImportTests
{
    private const int MaximumTextAdmissionAllocationBytes = 500_000;

    [Theory]
    [InlineData( "Freehand", "[[1]]" )]
    [InlineData( "Freehand", "[[1,2,3]]" )]
    [InlineData( "MarkerStroke", "[[1]]" )]
    [InlineData( "Polygon", "[[1,2,3],[3,4],[5,6]]" )]
    [InlineData( "FreehandPressure", "[[1,2]]" )]
    [InlineData( "FreehandPressure", "[[1,2,3,4]]" )]
    [InlineData( "view_offset", "[]" )]
    [InlineData( "view_offset", "[1]" )]
    [InlineData( "view_offset", "[1,2,3]" )]
    [Trait( "Category", "MacKnownFailure" )]
    public void MalformedTuplesAreInvalidAndALaterValidFileStillImports( string field, string tuple )
    {
        var payload = ReleasePayload( );
        var page = payload["boards"]![0]!["pages"]![0]!;
        if ( field == "view_offset" )
        {
            page[field] = JsonNode.Parse( tuple );
        }
        else
        {
            var shape = new JsonObject { ["points"] = JsonNode.Parse( tuple ) };
            page["shapes"] = new JsonArray( new JsonObject { ["shape"] = new JsonObject { [field] = shape } } );
        }

        var malformed = Path.Combine( Source, "a-malformed.wayscriber-session" );
        var valid = Path.Combine( Source, "z-valid.wayscriber-session" );
        File.WriteAllText( malformed, payload.ToJsonString( ) );
        File.Copy( ReleaseFixture( "v0.9.25.json" ), valid );

        var result = WayscriberImport.Run( Destination, Path.Combine( Source, "absent.toml" ), [Source], false );

        Assert.Contains( result.Entries, entry => entry.Source.StartsWith( malformed, StringComparison.Ordinal ) &&
                                                 entry.Disposition == ImportDisposition.Invalid );
        Assert.Contains( result.Entries, entry => entry.Source == valid && entry.Disposition == ImportDisposition.Mapped );
        Assert.True( result.ImportedShapes >= 1 );
    }

    [Fact]
    public void InvalidTextIsRejectedBeforeAllocatingNativeLayoutStructures( )
    {
        _ = ReadReleaseShape( "Text", TextValue( ) );
        (string Field, double Value)[] geometry =
        [
            ("size", 0),
            ("size", 500),
            ("wrap_width", 0),
            ("wrap_width", 1e10),
            ("wrap_width", double.MaxValue),
            ("x", 1e10),
            ("y", 1e10),
            ("x", double.MaxValue)
        ];

        var oversized = TextValue( );
        oversized["text"] = new string( 'm', TextLimits.MaximumCharacters + 1 );
        AssertTextRejectedBeforeLayout( oversized );
        foreach ( var (field, value) in geometry )
        {
            var label = TextValue( );
            label["text"] = new string( 'm', TextLimits.MaximumCharacters );
            label[field] = value;
            AssertTextRejectedBeforeLayout( label );
        }
    }

    [Fact]
    public void TextWrapWidthMustBeNumericOrNull( )
    {
        JsonNode[] invalid = [JsonValue.Create( true )!, JsonValue.Create( "120" )!, new JsonObject( )];
        foreach ( var width in invalid )
        {
            var value = TextValue( );
            value["wrap_width"] = width;
            var result = ReadReleaseShape( "Text", value );

            Assert.Equal( 0, result.Shapes );
            Assert.Contains( result.Entries, entry => entry.Source == "Text" && entry.Disposition == ImportDisposition.Invalid );
        }
    }

    private static void AssertTextRejectedBeforeLayout( JsonNode text )
    {
        var root = ReleasePayload( );
        root["boards"]![0]!["pages"]![0]!["shapes"] = new JsonArray( new JsonObject { ["Text"] = text } );
        var bytes = Encoding.UTF8.GetBytes( root.ToJsonString( ) );
        var before = GC.GetAllocatedBytesForCurrentThread( );

        var result = WayscriberSession.Read( bytes, "oversized-label" );
        var allocated = GC.GetAllocatedBytesForCurrentThread( ) - before;

        Assert.Equal( 0, result.Shapes );
        Assert.Contains( result.Entries, entry => entry.Source == "Text" && entry.Disposition == ImportDisposition.Invalid );
        Assert.True( allocated < MaximumTextAdmissionAllocationBytes, $"An invalid label must not build glyph/caret arrays; allocated {allocated} bytes." );
    }

    [Fact]
    [Trait( "Category", "MacKnownFailure" )]
    public void LinkedSourceDirectoriesAreReportedBeforeEnumeration( )
    {
        var target = Path.Combine( _root, "real-empty-source" );
        Directory.CreateDirectory( target );
        var link = Path.Combine( _root, "source-link" );
        Directory.CreateSymbolicLink( link, target );

        var result = WayscriberImport.Run( Destination, Path.Combine( Source, "absent.toml" ), [link], true );

        Assert.Contains( result.Entries, entry => entry.Source == link && entry.Disposition == ImportDisposition.Invalid );
    }
}
