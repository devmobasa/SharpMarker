using System.Runtime.InteropServices;

namespace SharpMarker.Platform.Mac;

public sealed partial class MacScreenCaptureBackend : IMacRecordingBackend
{
    public bool RequestAccessExplicit( ) => Preflight( ) || (Request( ) && Preflight( ));

    public string DisplayKey( uint display )
    {
        string? key = null;
        WithPool( ( ) =>
        {
            var uuid = DisplayUuid( display );
            if ( uuid == 0 )
            {
                throw new IOException( "The recording display has no stable identity." );
            }

            var text = UuidString( 0, uuid );
            try
            {
                key = Marshal.PtrToStringUTF8( Get( text, Sel( "UTF8String" ) ) );
            }
            finally
            {
                Release( text );
                ReleaseCf( uuid );
            }
        } );
        if ( key is null )
        {
            throw new IOException( "The recording display identity could not be read." );
        }

        return key;
    }

    public uint ResolveDisplay( string key )
    {
        if ( !Guid.TryParse( key, out _ ) )
        {
            return 0;
        }

        uint display = 0;
        WithPool( ( ) =>
        {
            var uuid = ParseUuid( 0, NativeString( key ) );
            if ( uuid != 0 )
            {
                display = DisplayFromUuid( uuid );
                ReleaseCf( uuid );
            }
        } );

        return DisplayIsActive( display ) != 0 ? display : 0;
    }

    public Task<IMacRecordingStream> StartAsync( MacCaptureTarget target, string path, Action ended, CancellationToken stop )
    {
        return Task.Run( ( ) => BeginStream( target, path, ended, stop ), stop );
    }

    private static async Task<IMacRecordingStream> BeginStream( MacCaptureTarget target, string path, Action ended, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );
        if ( !Preflight( ) )
        {
            throw new MacRecordingException( MacCaptureFailure.PermissionDenied, "Screen Recording access was revoked." );
        }

        if ( !MacScreenCapture.IsUsableSize( target ) || !target.IncludeApplication )
        {
            throw new IOException( "Screen recording access or display geometry is unavailable." );
        }

        _ = Framework.Value;
        using var pending = new MacRecordingStart( stop );
        WithPool( ( ) => WithBlock( ( content, error ) =>
        {
            pending.Create( ( ) =>
            {
                if ( content == 0 || error != 0 )
                {
                    throw new IOException( "The recording display could not be enumerated." );
                }

                RecordingStream? stream = null;
                WithPool( ( ) => stream = CreateRecordingStream( target, path, ended, content ) );
                if ( stream is null )
                {
                    throw new IOException( "The recording stream could not be created." );
                }

                return stream;
            } );
        }, block => EnumerateContent( Class( "SCShareableContent" ),
            Sel( "getShareableContentExcludingDesktopWindows:onScreenWindowsOnly:completionHandler:" ), 0, 0, block ),
            pending.Fail ) );

        return await pending.Task
            .ConfigureAwait( false );
    }

    private static RecordingStream CreateRecordingStream( MacCaptureTarget target, string path, Action ended, nint content )
    {
        var display = FindById( Get( content, Sel( "displays" ) ), "displayID", target.DisplayId );
        var geometry = ReadGeometry( target.DisplayId );
        if ( display == 0 || !MatchesTarget( geometry, target ) )
        {
            throw new IOException( "The recording display changed before capture began." );
        }

        var empty = Get( Class( "NSArray" ), Sel( "array" ) );
        var filter = InitFilter( Get( Class( "SCContentFilter" ), Sel( "alloc" ) ),
            Sel( "initWithDisplay:excludingApplications:exceptingWindows:" ), display, empty, empty );
        var configuration = Get( Class( "SCStreamConfiguration" ), Sel( "new" ) );
        try
        {
            if ( !IsExactFilter( target, GetRect( filter, Sel( "contentRect" ) ), GetFloat( filter, Sel( "pointPixelScale" ) ) ) )
            {
                throw new IOException( "The recording display scale changed." );
            }

            SetInteger( configuration, Sel( "setWidth:" ), target.PixelWidth );
            SetInteger( configuration, Sel( "setHeight:" ), target.PixelHeight );
            SetInteger( configuration, Sel( "setCaptureResolution:" ), NativeNames.BestResolution );
            SetInteger( configuration, Sel( "setPixelFormat:" ), ( nint ) NativeNames.Bgra );
            SetInteger( configuration, Sel( "setQueueDepth:" ), NativeNames.QueueFrames );
            SetTime( configuration, Sel( "setMinimumFrameInterval:" ), new( 1, NativeNames.FramesPerSecond ) );
            SendObject( configuration, Sel( "setColorSpaceName:" ), NativeNames.Srgb );
            SetBoolean( configuration, Sel( "setShowsCursor:" ), 0 );
            SetBoolean( configuration, Sel( "setScalesToFit:" ), 0 );
            SetBoolean( configuration, Sel( "setCapturesAudio:" ), 0 );

            return new( filter, configuration, target, geometry!, path, ended );
        }
        finally
        {
            Release( filter );
            Release( configuration );
        }
    }

    public Task RemuxAsync( string source, string destination, IMacRecordingFiles files, CancellationToken stop )
    {
        ArgumentNullException.ThrowIfNull( files );

        return Task.Run( ( ) => ExportRecording( source, destination, files, stop ), stop );
    }

    private static async Task ExportRecording( string source, string destination, IMacRecordingFiles files, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );
        var repaired = files.PrepareRecoveryCopy( source, stop );
        nint export = 0;
        try
        {
            var finished = Task.CompletedTask;
            WithPool( ( ) =>
            {
                _ = MediaFramework.Value;
                var asset = GetAt( Class( "AVURLAsset" ), Sel( "assetWithURL:" ), FileUrl( repaired ?? source ) );
                export = InitExport( Get( Class( "AVAssetExportSession" ), Sel( "alloc" ) ), Sel( "initWithAsset:presetName:" ), asset,
                    MediaSymbol( "AVAssetExportPresetPassthrough" ) );
                if ( export == 0 )
                {
                    throw new IOException( "The retained recording cannot be recovered." );
                }

                SendObject( export, Sel( "setOutputURL:" ), FileUrl( destination ) );
                SendObject( export, Sel( "setOutputFileType:" ), MediaSymbol( "AVFileTypeMPEG4" ) );
                SetBoolean( export, Sel( "setShouldOptimizeForNetworkUse:" ), 1 );
                finished = MediaCompletion( export, "exportAsynchronouslyWithCompletionHandler:", hasError: false );
            } );
            using var cancelled = stop.Register( ( ) => Send( export, Sel( "cancelExport" ) ) );
            await finished
                .ConfigureAwait( false );

            stop.ThrowIfCancellationRequested( );
            if ( GetInteger( export, Sel( "status" ) ) != NativeNames.ExportCompleted )
            {
                throw MediaFailure( export );
            }
        }
        finally
        {
            Release( export );
            if ( repaired is not null )
            {
                files.DeleteRecoveryCopy( repaired );
            }
        }
    }
}
