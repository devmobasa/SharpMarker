using System.Runtime.InteropServices;

namespace SharpMarker.Platform.Mac;

public sealed partial class MacScreenCaptureBackend
{
    private static readonly Lazy<nint> MediaFramework = new( ( ) => NativeLibrary.Load( NativeNames.AVFoundation ) );

    private static nint MediaSymbol( string name ) => Marshal.ReadIntPtr( NativeLibrary.GetExport( MediaFramework.Value, name ) );

    private static nint NativeString( string text ) => StringObject( Class( "NSString" ), Sel( "stringWithUTF8String:" ), text );

    private static nint FileUrl( string path ) => GetAt( Class( "NSURL" ), Sel( "fileURLWithPath:" ), NativeString( path ) );

    private static IOException MediaFailure( nint owner )
    {
        var error = Get( owner, Sel( "error" ) );
        var description = Get( error, Sel( "localizedDescription" ) );
        var text = Marshal.PtrToStringUTF8( Get( description, Sel( "UTF8String" ) ) );

        return new IOException( text ?? "The native video encoder or media file is unavailable." );
    }

    [StructLayout( LayoutKind.Sequential )]
    private readonly record struct MediaTime( long Value, int Scale, uint Flags = 1, long Epoch = 0 );

    [StructLayout( LayoutKind.Sequential )]
    private readonly record struct SampleTiming( MediaTime Duration, MediaTime Presentation, MediaTime Decode );

    private static partial class NativeNames
    {
        internal const string AVFoundation = "/System/Library/Frameworks/AVFoundation.framework/AVFoundation";

        internal const string CoreMedia = "/System/Library/Frameworks/CoreMedia.framework/CoreMedia";

        internal const string CoreVideo = "/System/Library/Frameworks/CoreVideo.framework/CoreVideo";

        internal const string CoreFoundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";

        internal const string RecordingObserver = "WayscriberRecordingObserver";

        internal const string RecordingQueue = "cs.wayscriber.recording";

        internal const uint TimeValidityMask = 1 | 4 | 8 | 16;

        internal const int FramesPerSecond = 30;

        internal const int FragmentSeconds = 1;

        internal const int StaticFrameSeconds = 1;

        internal const int KeyFrameIntervalFrames = FramesPerSecond * FragmentSeconds;

        internal const int QueueFrames = 3;

        internal const uint Bgra = 0x42475241;

        internal const int WriterWriting = 1;

        internal const int WriterCompleted = 2;

        internal const int ExportCompleted = 3;

        internal const int FrameComplete = 0;

        internal const int ScreenOutput = 0;

    }

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend", StringMarshalling = StringMarshalling.Utf8 )]
    private static partial nint StringObject( nint receiver, nint selector, string text );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial nint InitWriter( nint receiver, nint selector, nint url, nint type, out nint error );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial nint InitInput( nint receiver, nint selector, nint mediaType, nint settings );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial nint InitExport( nint receiver, nint selector, nint asset, nint preset );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial void SetDictionary( nint receiver, nint selector, nint value, nint key );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial void SetTime( nint receiver, nint selector, MediaTime value );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    [return: MarshalAs( UnmanagedType.I1 )]
    private static partial bool GetBoolean( nint receiver, nint selector );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    [return: MarshalAs( UnmanagedType.I1 )]
    private static partial bool BooleanArgument( nint receiver, nint selector, nint argument );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    [return: MarshalAs( UnmanagedType.I1 )]
    private static partial bool AddStreamOutput( nint receiver, nint selector, nint output, nint type, nint queue, out nint error );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    [return: MarshalAs( UnmanagedType.I1 )]
    private static partial bool RemoveStreamOutput( nint receiver, nint selector, nint output, nint type, out nint error );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_allocateClassPair", StringMarshalling = StringMarshalling.Utf8 )]
    private static partial nint AllocateClass( nint superclass, string name, nuint extraBytes );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "class_addMethod", StringMarshalling = StringMarshalling.Utf8 )]
    [return: MarshalAs( UnmanagedType.I1 )]
    private static partial bool AddMethod( nint type, nint selector, nint implementation, string encoding );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_registerClassPair" )]
    private static partial void RegisterClass( nint type );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_getProtocol", StringMarshalling = StringMarshalling.Utf8 )]
    private static partial nint GetProtocol( string name );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "class_addProtocol" )]
    [return: MarshalAs( UnmanagedType.I1 )]
    private static partial bool AddProtocol( nint type, nint protocol );

    [LibraryImport( NativeNames.System, EntryPoint = "dispatch_queue_create", StringMarshalling = StringMarshalling.Utf8 )]
    private static partial nint CreateQueue( string name, nint attributes );

    [LibraryImport( NativeNames.System, EntryPoint = "dispatch_release" )]
    private static partial void ReleaseQueue( nint queue );

    [LibraryImport( NativeNames.System, EntryPoint = "dispatch_async" )]
    private static partial void DispatchAsync( nint queue, nint block );

    [LibraryImport( NativeNames.CoreMedia, EntryPoint = "CMSampleBufferGetPresentationTimeStamp" )]
    private static partial MediaTime SampleTimestamp( nint sample );

    [LibraryImport( NativeNames.CoreMedia, EntryPoint = "CMSampleBufferGetImageBuffer" )]
    private static partial nint SampleImage( nint sample );

    [LibraryImport( NativeNames.CoreMedia, EntryPoint = "CMSampleBufferDataIsReady" )]
    [return: MarshalAs( UnmanagedType.I1 )]
    private static partial bool SampleIsReady( nint sample );

    [LibraryImport( NativeNames.CoreMedia, EntryPoint = "CMSampleBufferGetSampleAttachmentsArray" )]
    private static partial nint SampleAttachments( nint sample, [MarshalAs( UnmanagedType.I1 )] bool create );

    [LibraryImport( NativeNames.CoreVideo, EntryPoint = "CVPixelBufferGetWidth" )]
    private static partial nuint PixelWidth( nint pixel );

    [LibraryImport( NativeNames.CoreVideo, EntryPoint = "CVPixelBufferGetHeight" )]
    private static partial nuint PixelHeight( nint pixel );

    [LibraryImport( NativeNames.Quartz, EntryPoint = "CGDisplayCreateUUIDFromDisplayID" )]
    private static partial nint DisplayUuid( uint display );

    [LibraryImport( NativeNames.Quartz, EntryPoint = "CGDisplayGetDisplayIDFromUUID" )]
    private static partial uint DisplayFromUuid( nint uuid );

    [LibraryImport( NativeNames.CoreFoundation, EntryPoint = "CFUUIDCreateString" )]
    private static partial nint UuidString( nint allocator, nint uuid );

    [LibraryImport( NativeNames.CoreFoundation, EntryPoint = "CFUUIDCreateFromString" )]
    private static partial nint ParseUuid( nint allocator, nint text );

    [LibraryImport( NativeNames.CoreFoundation, EntryPoint = "CFRelease" )]
    private static partial void ReleaseCf( nint value );

    [LibraryImport( NativeNames.CoreFoundation, EntryPoint = "CFRetain" )]
    private static partial nint RetainCf( nint value );

    [LibraryImport( NativeNames.CoreMedia, EntryPoint = "CMTimeCompare" )]
    private static partial int CompareTime( MediaTime left, MediaTime right );

    [LibraryImport( NativeNames.CoreMedia, EntryPoint = "CMTimeAdd" )]
    private static partial MediaTime AddTime( MediaTime left, MediaTime right );

    [LibraryImport( NativeNames.CoreMedia, EntryPoint = "CMTimeSubtract" )]
    private static partial MediaTime SubtractTime( MediaTime left, MediaTime right );

    [LibraryImport( NativeNames.CoreMedia, EntryPoint = "CMClockGetHostTimeClock" )]
    private static partial nint HostClock( );

    [LibraryImport( NativeNames.CoreMedia, EntryPoint = "CMClockGetTime" )]
    private static partial MediaTime HostTime( nint clock );

    [LibraryImport( NativeNames.CoreMedia, EntryPoint = "CMSampleBufferCreateCopyWithNewTiming" )]
    private static partial int CopySampleTiming( nint allocator, nint sample, nint count, in SampleTiming timing, out nint copy );
}
