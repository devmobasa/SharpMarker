using System.Runtime.CompilerServices;
using System.Text;
using SharpMarker.Config.Storage;
using SharpMarker.Services.Capture;
using SharpMarker.Services.Persistence;
using SharpMarker.Services.Processes;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

/// <summary>
/// Every member of every service error enum a worker notice carries, with its English and Simplified Chinese caption. The file was
/// captured while the captions were still looked up by the member's spelling, so the typed lookup cannot change a word. A member
/// without a caption fails here, and the pseudo locale must transform each English caption exactly once.
/// </summary>
public sealed class WorkerCodeCaptionsGoldenTests
{
    [Fact]
    public void EveryServiceErrorCodeKeepsItsCaptionInBothLanguages( )
    {
        var rows = new StringBuilder( );
        Rows<SaveError>( rows, SessionErrorNotices.Save );
        Rows<SessionOperationError>( rows, SessionErrorNotices.Operation );
        Rows<StorageFailureCause>( rows, StorageNotice );
        Rows<ProcessFailure>( rows, ProcessNotices.Failure );
        Rows<AnnotatedCaptureBlock>( rows, AnnotatedCaptureNotices.Refusal );

        Verify( rows.ToString( ) );
    }

    /// <summary>A save's plain I/O error, narrowed to the cause its storage failure names.</summary>
    private static WorkerNotice StorageNotice( StorageFailureCause cause ) =>
        SessionErrorNotices.Save( SaveError.Io, new StorageFailure( cause, "/profile/default.wayscriber", new IOException( ) ) );

    private static void Rows<TCode>( StringBuilder rows, Func<TCode, WorkerNotice> notices ) where TCode : struct, Enum
    {
        foreach ( var code in Enum.GetValues<TCode>( ) )
        {
            var notice = notices( code );
            var english = notice.Format( UiText.English );
            var chinese = notice.Format( UiText.SimplifiedChinese );

            Assert.Equal( PseudoLocale.Expand( english ), notice.Format( PseudoLocale.Text ) );
            rows.Append( typeof( TCode ).Name ).Append( '.' ).Append( code ).Append( '\t' ).Append( english ).Append( '\t' ).Append( chinese ).Append( '\n' );
        }
    }

    private static void Verify( string actual, [CallerFilePath] string source = "" )
    {
        var path = Path.ChangeExtension( source, ".verified.txt" );
        var expected = File.Exists( path ) ? File.ReadAllText( path ) : "";
        if ( expected != actual )
        {
            File.WriteAllText( Path.ChangeExtension( source, ".received.txt" ), actual );
        }

        Assert.Equal( expected, actual );
    }
}
