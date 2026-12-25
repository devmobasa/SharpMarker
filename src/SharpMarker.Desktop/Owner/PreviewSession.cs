using System.Collections.Immutable;
using Avalonia.Platform;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Rendering;
using SkiaSharp;

namespace SharpMarker.Desktop;

internal sealed partial class PreviewSession : IDisposable
{
    private readonly SkiaTextLayoutEngine _text = new( );

    private PreviewOutputPresentation _presentation;

    private Session _saved;

    private Session _lastSnapshot;

    private bool _restoredChanges;

    private readonly TimeProvider _time;

    private readonly Queue<Effect> _effects = new( );

    private readonly PreviewEffectExecutor _executor;

    private readonly PreviewOperationRunner _operations;

    private readonly PreviewImageCodec _imageCodec;

    private readonly PreviewImageDecodes _decodes;

    internal readonly PreviewSessionLinks Links;

    internal readonly SessionDiagnostics Diagnostics;

    internal readonly SessionClipboard Clipboard;

    private readonly SessionExports _exports;

    internal readonly SessionRecording Recording;

    internal readonly SessionFrozenDesktop Frozen;

    internal readonly SessionCapture Capture;

    private bool _applying;

    private bool _disposed;

    private readonly int _owner = Environment.CurrentManagedThreadId;

    internal PreviewSession( PreviewSessionServices? services = null )
    {
        _time = services?.Time ?? TimeProvider.System;
        Profile = new( this, services?.PlatformSettings, services?.ReadEnvironment ?? Environment.GetEnvironmentVariable );

        _imageCodec = services?.ImageCodec ?? new( );

        var memoryClipboard = new PreviewMemoryClipboard( );
        var imageClipboard = services?.ImageClipboard ?? memoryClipboard;
        var shapeTransport = services?.ShapeClipboard ?? memoryClipboard;
        Links = new( this, services?.Launcher ?? new PreviewLauncher( ), services?.LogFolder, services?.Failures ?? new( ) );
        Diagnostics = new( this, _time );
        var exportService = new PreviewExportService( imageClipboard, recents: services?.Recents, reportProfile: services?.ReportProfile,
            failures: Links.Failures );
        _exports = new( this, exportService, shapeTransport, _time );
        Recording = new( this, services?.ScreenRecording );
        Frozen = new( this );
        Capture = new( this, services?.ScreenCapture, services?.DisplayCapture, services?.DisplayTextRecognizer, Frozen, exportService, _time );

        Clipboard = new( this, shapeTransport, imageClipboard, _imageCodec );

        _executor = new( this );

        _operations = new( this, _time );

        _decodes = new( this, _imageCodec, _time );

        Controller = CreateController( Preferences, _time, _text, new( PreviewSizes.Width, PreviewSizes.Height ), null );
        _presentation = new( CreateComposer( Controller ) );

        _saved = Controller.State.Session;
        _lastSnapshot = _saved;
        Profile.FollowPlatformLanguage( );
    }

    internal InteractionController Controller { get; private set; }

    internal PreviewImageCodec ImageCodec => _imageCodec;

    internal void InvalidatePresentationImages( AssetId asset ) => _presentation.InvalidateImages( asset );

    internal Session Snapshot => Controller.DrawingBeforeTour ?? Controller.State.Session;

    internal bool HasChanges => _restoredChanges || HasDocumentChanges( );

    private bool HasDocumentChanges( ) => !ReferenceEquals( Snapshot.Document, _saved.Document ) || !ReferenceEquals( Snapshot.Histories, _saved.Histories );

    internal event Action? DrawingChanged;

    internal SKBitmap? Target => _presentation.Target;

    internal float Scale => _presentation.Scale;

    internal long Now => _time.GetTimestamp( );

    internal TimeSpan Elapsed( long start, long end ) => _time.GetElapsedTime( start, end );

    internal event Action? HideRequested;

    internal event Action<string>? CursorRequested;

    internal event Action<OperationRequest>? ClipboardRequested;

    internal string Notice { get; private set; } = "Save drawing to keep editable ink and undo history. PNG exports contain ink on transparency.";

    internal void MarkSaved( Session snapshot )
    {
        CheckOwner( );
        _saved = snapshot;
        _restoredChanges = false;
        DrawingChanged?.Invoke( );
    }

    internal void Restore( Session snapshot, bool hasChanges = false )
    {
        CheckOwner( );
        var preferences = Preferences with { Toolbar = Controller.State.Toolbar };
        var next = CreateController( preferences, _time, _text, Controller.State.Viewport.Size, snapshot );
        _replacing = true;
        try
        {
            Diagnostics.Cancel( );
            CancelInput( );
            _operations.CancelAll( );
            _ = Recording.ShutdownAsync( );
            Apply( Controller.PrepareShutdown( ) );
            Frozen.Clear( );
            var scale = Scale;
            _presentation.Dispose( );
            _decodes.Reset( );
            Controller = next;
            next.ShowRecoveryNotice( _recoveryNoticeCount );
            _presentation = new( CreateComposer( next ), scale );
            ImageAssets = ImageAssets.RemoveRange( ImageAssets.Keys.Except( snapshot.Document.Assets.Keys ) );
        }
        finally
        {
            _replacing = false;
        }

        _saved = snapshot;
        _lastSnapshot = snapshot;
        _restoredChanges = hasChanges;
        Recording.RestoreRecovery( );
        ObservePassthrough( );
        DrawingChanged?.Invoke( );
    }

    internal Outcome Handle( InputEvent input )
    {
        CheckOwner( );
        if ( input is Completed completed )
        {
            _decodes.Completed( completed );
        }

        var outcome = Controller.Handle( input );
        Apply( outcome );

        return outcome;
    }

    internal void Execute( string name, object? value = null )
    {
        CheckOwner( );
        Capture.RememberCaptureIntent( name );
        Apply( Controller.Execute( name, value ) );
    }

    internal void Apply( Outcome outcome )
    {
        CheckOwner( );
        foreach ( var effect in outcome.Effects )
        {
            _effects.Enqueue( effect );
        }

        if ( _applying )
        {
            return;
        }

        _applying = true;
        try
        {
            while ( _effects.TryDequeue( out var effect ) )
            {
                _executor.Execute( effect );
            }
        }
        finally
        {
            _applying = false;
        }

        _operations.Refresh( );
        ObservePassthrough( );
        StateApplied?.Invoke( );
        if ( !ReferenceEquals( Snapshot, _lastSnapshot ) )
        {
            _lastSnapshot = Snapshot;
            ImageAssets = ImageAssets.RemoveRange( ImageAssets.Keys.Except( Snapshot.Document.Assets.Keys ) );
            DrawingChanged?.Invoke( );
        }
    }

    internal void Resize( Size2 size, float scale )
    {
        CheckOwner( );
        if ( _presentation.MatchesRaster( size, scale ) && Controller.State.Viewport.Size == size )
        {
            return;
        }

        _presentation.InvalidateRaster( scale );
        Apply( Controller.ResizeViewport( size ) );
        _presentation.Resize( size, scale );
    }

    internal FrameResult Render( )
    {
        CheckOwner( );
        _ = _presentation.RequireTarget( );
        _decodes.Active = true;
        _decodes.BeginFrame( );
        var result = _presentation.Render( Controller.Build( ), Controller.State.Viewport );
        _decodes.Schedule( );

        return result;
    }

    internal void CancelInput( bool cancelClipboard = true )
    {
        Handle( new PointerCanceled( Now ) );
        Handle( new FocusChanged( Now, true, true, false ) );
        if ( cancelClipboard )
        {
            Controller.State.Operations.Cancel( OperationSlot.TextPaste );
            Controller.State.Operations.Cancel( OperationSlot.TextCopy );
            _operations.Refresh( );
        }
    }

    /// <summary>Asks the host to hide the ink; hiding finishes and keeps typed text.</summary>
    internal void RequestHide( )
    {
        CheckOwner( );
        HideRequested?.Invoke( );
    }

    internal void Suspend( )
    {
        CheckOwner( );
        Capture.AdvancePermissionEpoch( );
        PauseImageDecodes( );
        Apply( Controller.Suspend( ) );
    }

    internal void AddTestScene( )
    {
        Execute( CommandNames.EnterRectangleMode );
        Handle( new PointerButton( Now, new( 160, 160 ), MouseButton.Left, true, Modifiers.None ) );
        Handle( new PointerMoved( Now, new( 360, 300 ), PointerButtons.Left, Modifiers.None ) );
        Handle( new PointerButton( Now, new( 360, 300 ), MouseButton.Left, false, Modifiers.None ) );
        Execute( CommandNames.EnterPenMode );
        Controller.Tell( $"{BuildInfo.ProductName} — real composer and system-font text" );
    }

    public void Dispose( )
    {
        CheckOwner( );
        if ( _disposed )
        {
            return;
        }

        _disposed = true;
        Profile.StopFollowingPlatformLanguage( );
        Diagnostics.Cancel( );
        Links.Dispose( );
        _operations.Dispose( );
        _ = Recording.ShutdownAsync( );
        _decodes.Dispose( );
        Apply( Controller.PrepareShutdown( ) );
        Controller.State.Operations.Cancel( OperationSlot.ZoomFreeze );
        Frozen.Clear( );
        _presentation.Dispose( );
        _text.Dispose( );
    }

    private void Refuse( HostFeature feature )
    {
        Notice = MacFeatureUnavailable.Describe( feature, Controller.UiText );
        Controller.Tell( Notice );
        Console.WriteLine( Notice );
    }

    internal void CheckOwner( )
    {
        if ( _owner != Environment.CurrentManagedThreadId )
        {
            throw new InvalidOperationException( "Preview state belongs to its creating UI thread." );
        }
    }
}

internal static class PreviewSizes
{
    internal const int Width = 960;

    internal const int Height = 640;

    internal const int BytesPerPixel = 4;
}
