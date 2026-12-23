using System.Collections.Immutable;
using System.Runtime.InteropServices;
using System.Text;
using SharpMarker.Foundation;

namespace SharpMarker.Platform.Mac;

/// <summary>Public Vision recognition. Each invocation owns its request, autorelease pool and image data on one worker.</summary>
public sealed partial class MacVisionTextRecognizer : IMacTextRecognizer
{
    public Task<MacTextRecognitionResult> RecognizeAsync( ImmutableArray<byte> png, string languages, CancellationToken stop )
    {
        return Task.Run( ( ) => Recognize( png, languages, stop ), stop );
    }

    private static MacTextRecognitionResult Recognize( ImmutableArray<byte> png, string languages, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );

        if ( !MacRecognitionLanguages.TryMap( languages, out var mapped ) )
        {
            return new( Failure: MacTextRecognitionFailure.LanguageUnavailable );
        }

        if ( !OperatingSystem.IsMacOSVersionAtLeast( NativeNames.MinimumMacMajorVersion ) )
        {
            return new( Failure: MacTextRecognitionFailure.Unavailable );
        }

        try
        {
            _ = Framework.Value;
            var pool = Get( Get( Class( "NSAutoreleasePool" ), Sel( "alloc" ) ), Sel( "init" ) );
            try
            {
                return RecognizeImage( png, mapped, stop );
            }
            finally
            {
                Send( pool, Sel( "drain" ) );
            }
        }
        catch ( OperationCanceledException )
        {
            throw;
        }
        catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
        {
            // Never include native error descriptions or recognized content in engine feedback or logs.
            return new( Failure: MacTextRecognitionFailure.Failed );
        }
    }

    private static MacTextRecognitionResult RecognizeImage( ImmutableArray<byte> png, ImmutableArray<string> languages, CancellationToken stop )
    {
        var request = Get( Class( "VNRecognizeTextRequest" ), Sel( "new" ) );
        try
        {
            SetInteger( request, Sel( "setRecognitionLevel:" ), NativeNames.AccurateRecognition );
            SetBoolean( request, Sel( "setUsesLanguageCorrection:" ), true );
            SetBoolean( request, Sel( "setAutomaticallyDetectsLanguage:" ), false );

            if ( !MacRecognitionLanguages.AreSupported( languages, SupportedLanguages( request ) ) )
            {
                return new( Failure: MacTextRecognitionFailure.LanguageUnavailable );
            }

            var nativeLanguages = Get( Class( "NSMutableArray" ), Sel( "array" ) );
            foreach ( var language in languages )
            {
                var value = GetString( Class( "NSString" ), Sel( "stringWithUTF8String:" ), language );
                SetObject( nativeLanguages, Sel( "addObject:" ), value );
            }

            SetObject( request, Sel( "setRecognitionLanguages:" ), nativeLanguages );

            return Perform( request, png, stop );
        }
        finally
        {
            Send( request, Sel( "release" ) );
        }
    }

    private static ImmutableArray<string> SupportedLanguages( nint request )
    {
        var supported = GetWithError( request, Sel( "supportedRecognitionLanguagesAndReturnError:" ), out var error );
        if ( error != 0 || supported == 0 )
        {
            throw new InvalidOperationException( "Vision language discovery failed." );
        }

        var languages = ImmutableArray.CreateBuilder<string>( );
        var count = GetInteger( supported, Sel( "count" ) );
        for ( nint index = 0; index < count; index++ )
        {
            var value = GetAt( supported, Sel( "objectAtIndex:" ), index );
            var text = Marshal.PtrToStringUTF8( Get( value, Sel( "UTF8String" ) ) );
            if ( text is not null )
            {
                languages.Add( text );
            }
        }

        return languages.ToImmutable( );
    }

    private static unsafe MacTextRecognitionResult Perform( nint request, ImmutableArray<byte> png, CancellationToken stop )
    {
        nint data;
        fixed ( byte* bytes = png.AsSpan( ) )
        {
            // NSData copies the encoded crop; the managed buffer need not stay pinned during recognition.
            data = GetData( Class( "NSData" ), Sel( "dataWithBytes:length:" ), ( nint ) bytes, png.Length );
        }

        var options = Get( Class( "NSDictionary" ), Sel( "dictionary" ) );
        var handler = InitImage( Get( Class( "VNImageRequestHandler" ), Sel( "alloc" ) ), Sel( "initWithData:options:" ), data, options );
        try
        {
            var requests = GetAt( Class( "NSArray" ), Sel( "arrayWithObject:" ), request );
            using var cancellation = stop.Register( ( ) => Send( request, Sel( "cancel" ) ) );
            stop.ThrowIfCancellationRequested( );
            var success = PerformRequests( handler, Sel( "performRequests:error:" ), requests, out var error );
            stop.ThrowIfCancellationRequested( );
            if ( !success || error != 0 || Get( request, Sel( "results" ) ) == 0 )
            {
                return new( Failure: MacTextRecognitionFailure.Failed );
            }

            return ReadResults( request, stop );
        }
        finally
        {
            Send( handler, Sel( "release" ) );
        }
    }

    private static MacTextRecognitionResult ReadResults( nint request, CancellationToken stop )
    {
        var observations = Get( request, Sel( "results" ) );
        var count = GetInteger( observations, Sel( "count" ) );
        var text = new StringBuilder( );
        var bytes = 0L;
        for ( nint index = 0; index < count; index++ )
        {
            stop.ThrowIfCancellationRequested( );
            var observation = GetAt( observations, Sel( "objectAtIndex:" ), index );
            var candidates = GetAt( observation, Sel( "topCandidates:" ), NativeNames.BestCandidateCount );
            if ( GetInteger( candidates, Sel( "count" ) ) == 0 )
            {
                continue;
            }

            var candidate = GetAt( candidates, Sel( "objectAtIndex:" ), 0 );
            var value = Get( candidate, Sel( "string" ) );
            var lineBytes = GetAt( value, Sel( "lengthOfBytesUsingEncoding:" ), NativeNames.Utf8Encoding );
            bytes += lineBytes + NativeNames.LineSeparatorUtf8Bytes;
            if ( bytes > MacTextRecognitionLimits.MaximumTextBytes )
            {
                return new( Failure: MacTextRecognitionFailure.TooMuchText );
            }

            var line = Marshal.PtrToStringUTF8( Get( value, Sel( "UTF8String" ) ) );
            if ( line is null )
            {
                return new( Failure: MacTextRecognitionFailure.Failed );
            }

            if ( text.Length > 0 )
            {
                text.Append( NativeNames.LineSeparator );
            }

            text.Append( line );
        }

        var recognized = text
            .ToString( )
            .Trim( );

        return new( recognized );
    }
}
