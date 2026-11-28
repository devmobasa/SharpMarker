using System.Text;
using SharpMarker.Config;
using SharpMarker.Config.Storage;

namespace SharpMarker.Services.Persistence;

/// <summary>A small durable admission record lets an unfinished copy prove its identity after restart.</summary>
internal static class PendingCopy
{
    internal const string CreateSource = "new";

    /// <summary>The journal's fields after its header: the source, the source's id, the copy's id and the destination's file name.</summary>
    private const int FieldCount = 4;

    internal static Guid? Begin( string destination, string source, Guid sourceId, Guid? requested, FileOperations files )
    {
        var names = new SessionFiles( destination );
        using var lease = NativeFiles.TryLock( names.WriterLock );
        if ( lease is null )
        {
            return null;
        }

        if ( names.RootOrBackupExists( ) )
        {
            throw new IOException( "Copy destination already exists." );
        }

        var journal = names.CopyJournal;
        if ( NativeFiles.Exists( journal ) )
        {
            var record = LineRecord.Fields( ReadJournal( journal ), LocalNames.WayscriberCopyV1, FieldCount );
            if ( record is not [var recordedSource, var recordedSourceId, var recordedId, var recordedName] ||
                 recordedSource != Encode( source ) ||
                 recordedSourceId != sourceId.ToString( GuidFormats.Hyphenated ) ||
                 recordedName != Encode( Path.GetFileName( destination ) ) ||
                 !Guid.TryParse( recordedId, out var id ) ||
                 id == Guid.Empty ||
                 requested is { } expected && expected != id )
            {
                throw new IOException( "Copy admission belongs to another operation." );
            }

            return id;
        }

        var created = requested ?? Guid.CreateVersion7( );
        var payload = LineRecord.Write( LocalNames.WayscriberCopyV1, Encode( source ), sourceId.ToString( GuidFormats.Hyphenated ),
            created.ToString( GuidFormats.Hyphenated ), Encode( Path.GetFileName( destination ) ) );

        files.Publish( journal, Encoding.UTF8.GetBytes( payload ), replace: false );

        return created;
    }

    private static string Encode( string value ) => Convert.ToBase64String( Encoding.UTF8.GetBytes( value ) );

    private static string ReadJournal( string journal ) => Encoding.UTF8.GetString( NativeFiles.ReadRegular( journal, StorageLimits.JournalBytes ) );

    /// <summary>Reads the admitted create's identity before its failed publication is removed; null for another kind of admission.</summary>
    internal static Guid? ReadCreateId( string destination )
    {
        var record = LineRecord.Fields( ReadJournal( new SessionFiles( destination ).CopyJournal ), LocalNames.WayscriberCopyV1, FieldCount );
        if ( record is not [var recordedSource, var recordedSourceId, var recordedId, var recordedName] ||
             recordedSource != Encode( CreateSource ) ||
             recordedSourceId != Guid.Empty.ToString( GuidFormats.Hyphenated ) ||
             recordedName != Encode( Path.GetFileName( destination ) ) ||
             !Guid.TryParse( recordedId, out var id ) )
        {
            return null;
        }

        return id;
    }

    internal static bool Complete( string destination, FileOperations files )
    {
        try
        {
            files.Delete( new SessionFiles( destination ).CopyJournal );
            files.FlushDirectory( Path.GetDirectoryName( destination )! );

            return true;
        }
        catch ( IOException )
        {
            return false;
        }
        catch ( UnauthorizedAccessException )
        {
            return false;
        }
    }
}

file static class LocalNames
{
    internal const string WayscriberCopyV1 = "wayscriber.copy.v1";
}
