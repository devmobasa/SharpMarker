using System.Runtime.InteropServices;
using Avalonia.Threading;

namespace SharpMarker.DesktopPreview;

/// <summary>Public AppKit workspace notifications only. The center owns copied blocks until removal and in-flight delivery finish.</summary>
internal sealed unsafe partial class MacWorkspaceNotifications : IMacWorkspaceNotifications
{
    private static readonly Lazy<nint> AppKitLibrary = new( ( ) => NativeLibrary.Load( NativeNames.AppKit ) );

    private readonly List<nint> _observers = [];

    private nint _center;

    private bool _registered;

    private bool _disposed;

    internal int RegisteredCount => _observers.Count;

    public void Register( Action<PreviewLifecycleSignal> publish )
    {
        ArgumentNullException.ThrowIfNull( publish );

        Dispatcher.UIThread.VerifyAccess( );
        ObjectDisposedException.ThrowIf( _disposed, this );
        if ( _registered )
        {
            throw new InvalidOperationException( "Workspace observers are registered once per preview lifetime." );
        }

        _registered = true;

        // Load AppKit before looking up its Objective-C classes, including in the windowless native test.
        var appKit = AppKitLibrary.Value;
        var workspace = GetPointer( GetClass( "NSWorkspace" ), Selector( "sharedWorkspace" ) );
        _center = GetPointer( workspace, Selector( "notificationCenter" ) );
        if ( _center == 0 )
        {
            throw new InvalidOperationException( "NSWorkspace did not supply its notification center." );
        }

        foreach ( var notification in Notifications )
        {
            RegisterNotification( appKit, notification.Name, notification.Signal, publish );
        }
    }

    public void Dispose( )
    {
        Dispatcher.UIThread.VerifyAccess( );
        if ( _disposed )
        {
            return;
        }

        _disposed = true;
        foreach ( var observer in _observers )
        {
            RemoveObserver( _center, Selector( "removeObserver:" ), observer );
            Send( observer, Selector( "release" ) );
        }

        _observers.Clear( );
        _center = 0;
    }

    private void RegisterNotification( nint appKit, string name, PreviewLifecycleSignal signal, Action<PreviewLifecycleSignal> publish )
    {
        var context = GCHandle.Alloc( new WorkspaceCallback( publish, signal ) );
        var block = CreateBlock( GCHandle.ToIntPtr( context ) );

        try
        {
            var nativeName = Marshal.ReadIntPtr( NativeLibrary.GetExport( appKit, name ) );
            var observer = AddObserver( _center, Selector( "addObserverForName:object:queue:usingBlock:" ), nativeName, 0, 0, &block );
            if ( observer == 0 )
            {
                throw new InvalidOperationException( "AppKit refused a workspace notification observer: " + name );
            }

            // addObserver returns a borrowed token. Keep our own reference until after removal.
            GetPointer( observer, Selector( "retain" ) );
            _observers.Add( observer );
        }
        finally
        {
            // AppKit copied the stack block. Its copy helper owns a separate context, including during concurrent delivery.
            context.Free( );
        }
    }

    private static nint Selector( string name ) => RegisterSelector( name );

    // Exact public names from NSWorkspace.h. No application/default or distributed center is observed.
    private static readonly (string Name, PreviewLifecycleSignal Signal)[] Notifications =
    [
        ("NSWorkspaceWillSleepNotification", PreviewLifecycleSignal.MachineSleep),
        ("NSWorkspaceDidWakeNotification", PreviewLifecycleSignal.MachineWake),
        ("NSWorkspaceScreensDidSleepNotification", PreviewLifecycleSignal.DisplaysSleep),
        ("NSWorkspaceScreensDidWakeNotification", PreviewLifecycleSignal.DisplaysWake),
        ("NSWorkspaceSessionDidResignActiveNotification", PreviewLifecycleSignal.SessionInactive),
        ("NSWorkspaceSessionDidBecomeActiveNotification", PreviewLifecycleSignal.SessionActive),
        ("NSWorkspaceActiveSpaceDidChangeNotification", PreviewLifecycleSignal.SpaceChanged)
    ];

    private sealed record WorkspaceCallback( Action<PreviewLifecycleSignal> Publish, PreviewLifecycleSignal Signal );

    private static class NativeNames
    {
        internal const string ObjectiveC = "/usr/lib/libobjc.A.dylib";

        internal const string AppKit = "/System/Library/Frameworks/AppKit.framework/AppKit";

        internal const string System = "/usr/lib/libSystem.B.dylib";

        internal const int BlockHasCopyDispose = 1 << 25;
    }

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_getClass", StringMarshalling = StringMarshalling.Utf8 )]
    private static partial nint GetClass( string name );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "sel_registerName", StringMarshalling = StringMarshalling.Utf8 )]
    private static partial nint RegisterSelector( string name );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial nint GetPointer( nint receiver, nint selector );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial nint AddObserver( nint receiver, nint selector, nint name, nint observedObject, nint queue, NativeBlock* block );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial void RemoveObserver( nint receiver, nint selector, nint observer );

    [LibraryImport( NativeNames.ObjectiveC, EntryPoint = "objc_msgSend" )]
    private static partial void Send( nint receiver, nint selector );
}
