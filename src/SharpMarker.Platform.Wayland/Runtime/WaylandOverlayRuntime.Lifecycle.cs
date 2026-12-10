using System.Diagnostics;
using FractionalScale;
using global::Wayland;
using Microsoft.Extensions.Logging;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Rendering;
using Viewporter;

namespace SharpMarker.Platform.Wayland;

public sealed partial class WaylandOverlayRuntime
{
    /// <summary>
    /// Marks a restoring commit that shows frozen pixels ready to draw, so the capture measurement can tell a freeze restored with its pixels
    /// from one restored live.
    /// </summary>
    [Conditional( EnvironmentNames.WAYSCRIBERDIAGNOSTICS )]
    private void TraceRestored( OperationId operation )
    {
        if ( _controller.State.Viewport.Frozen is { } frozen && _backgroundPending?.Invoke( frozen.Asset ) != true )
        {
            TraceCapture( LocalNames.RestoreFrozen, operation );
        }
    }

    /// <summary>Every monitor paints again with its next turn.</summary>
    public void RequestFrame( )
    {
        foreach ( var host in _monitors.Hosts )
        {
            host.Dirty = true;
        }
    }

    public void RefreshAssets( AssetId? asset = null )
    {
        foreach ( var host in _monitors.Hosts )
        {
            // Another monitor may already hold the image; new pixels for it change nothing there, and dropping it would ask for them again.
            if ( !_monitors.Across || asset is not { } image || !host.Composer.HoldsImage( image ) )
            {
                host.Composer.InvalidateImages( asset );
            }
        }

        RequestFrame( );
    }

    public void SetCursor( string shape ) => _seat.SetCursor( shape );

    public void SynchronizeTextOwner( ) => SynchronizeText( );

    /// <summary>
    /// Carries out an outcome's effects: the seat's cursor here, a capture or export once a sharp frame shows, and the rest by the owner.
    /// Input and a resized output both bring them.
    /// </summary>
    private void Perform( Outcome outcome )
    {
        foreach ( var effect in outcome.Effects )
        {
            switch ( effect )
            {
                case FocusOutput focus:
                    FocusOutput( focus.Next );

                    break;
                case SetCursor cursor:
                    _seat.SetCursor( cursor.Shape );

                    break;
                case EnableTextInput:
                    break; // Synchronize from the router's current text owner after the effects.

                // A region the picker chose is cropped from the frozen frame in order, before the freeze it took ends; nothing new is shown.
                case CaptureScreen { Region: null } or ExportCanvas or StartReviewPreparation:
                    RequireSharpFrame( effect );

                    break;
                case CancelOperation cancel:
                    _sharpEffects.RemoveAll( pending => SharpOperation( pending ) == cancel.Operation );
                    _effects( effect );

                    break;
                case Exit:
                    RequestExit( OverlayExitReason.Requested );
                    _effects( effect );

                    break;
                default:
                    _effects( effect );

                    break;
            }
        }
    }

    private void SynchronizeText( )
    {
        var text = _controller.Router.TextInput;
        _seat?.EnableText( text?.CursorRect, text?.Text ?? "", text?.Caret ?? -1, text?.Anchor ?? -1 );
    }

    public void Step<T>( OwnerCompletionQueue<T> completions, Action<T> handle, TimeSpan? externalDelay = null )
    {
        ObjectDisposedException.ThrowIf( _disposed, this );
        SafeDispatch( this, static owner => owner.DispatchPending( ) );
        RefreshOutputs( );
        SafeDispatch( _seat, static seat => seat.Flush( ) );
        SafeDispatch( this, static owner => owner.MoveOutput( ) );
        var prepared = false;
        try
        {
            while ( _connection.Display.PrepareRead( ) != 0 )
            {
                SafeDispatch( this, static owner => owner.DispatchPending( ) );
                SafeDispatch( _seat, static seat => seat.Flush( ) );
            }

            prepared = true;
            var flushed = _connection.Display.TryFlush( );
            if ( flushed is { Succeeded: false, WouldBlock: false } )
            {
                throw new IOException( "Wayland flush failed." );
            }

            var wait = NextPoll( externalDelay );
            LastPollMilliseconds = wait.Milliseconds;
            TracePhase( LocalNames.PollBegin );
            var ready = PosixInterop.Poll( _connection.Display.GetFileDescriptor( ), completions.FileDescriptor, flushed.WouldBlock, wait );
            TracePhase( LocalNames.PollReturn );
            if ( ready is { WaylandFailed: true } or { WakeFailed: true } )
            {
                throw new IOException( "The display or completion channel closed." );
            }

            if ( ready.WaylandReadable )
            {
                prepared = false;
                if ( _connection.Display.ReadEvents( ) < 0 )
                {
                    throw new IOException( "Wayland read failed." );
                }
            }
            else
            {
                _connection.Display.CancelRead( );
                prepared = false;
            }

            if ( ready.WaylandWritable )
            {
                var retry = _connection.Display.TryFlush( );
                if ( retry is { Succeeded: false, WouldBlock: false } )
                {
                    throw new IOException( "Wayland flush retry failed." );
                }
            }

            TracePhase( LocalNames.EventsRead );

            // Protocol input (including focus/removal) must precede every completion.
            SafeDispatch( this, static owner => owner.DispatchPending( ) );
            RefreshOutputs( );
            SafeDispatch( _seat, static seat => seat.Flush( ) );
            SafeDispatch( this, static owner => owner._monitors.FollowPointer( ) );
            if ( ready.WakeReadable )
            {
                completions.Acknowledge( );
            }

            SafeDispatch( (completions, handle), static state => state.completions.Drain( state.handle ) );

            SafeDispatch( Toolbar.Surface, static surface => surface.Tick( ) );
            SafeDispatch( this, static owner => owner.RecoverDialogRemaps( ) );
            SafeDispatch( this, static owner => owner.MoveOutput( ) );
            SafeDispatch( _seat, static seat => seat.Tick( ) );
            if ( _controller.NextDelay( ) is { } due && due <= TimeSpan.Zero )
            {
                SafeDispatch( this, static owner => owner.Dispatch( new Tick( owner._time.GetTimestamp( ) ) ) );
                RequestFrame( );
            }

            _capture.Tick( );

            if ( _options.HoldDrawingKeyboardUnderPointer )
            {
                SafeDispatch( this, static owner => owner.Toolbar.Surface.FollowPointerKeyboard( owner.KeyboardMode( ) ) );
            }

            SafeDispatch( this, static owner => owner.SynchronizeText( ) );
            if ( !_monitors.DepartClosed( ) && Toolbar.Surface.CloseReason is { } closed )
            {
                RequestExit( closed );
            }

            SafeDispatch( this, static owner => owner.DeliverSharpEffects( ) );
            _passNodes = null;
            SafeDispatch( this, static owner => owner.Paint( ) );
            SafeDispatch( this, static owner => owner.PaintMirrors( ) );
            _activated |= !_controller.QuestionChipOnly && Toolbar.Mapped && Toolbar.Surface.AcceptsInput;
            var final = _connection.Display.TryFlush( );
            TracePhase( "flush" );
            if ( final is { Succeeded: false, WouldBlock: false } )
            {
                throw new IOException( "Wayland frame flush failed." );
            }
        }
        finally
        {
            if ( prepared )
            {
                _connection.Display.CancelRead( );
            }
        }
    }

    /// <summary>A host can paint at once, so the loop polls without waiting.</summary>
    private bool CanPaintNow => _toolbarPresenter.PaintsNow( Toolbar, CanPaint ) || MirrorsCanPaint;

    private void DispatchPending( )
    {
        if ( _connection.Display.DispatchPending( ) < 0 )
        {
            throw new TransportFailure( "Wayland dispatch failed." );
        }
    }

    private void SafeDispatch<T>( T state, Action<T> dispatch )
    {
        try
        {
            dispatch( state );
        }
        catch ( Exception error ) when ( error is not TransportFailure && !ContainsOutOfMemory( error ) )
        {
            RecordFailure( error );
        }
    }

    private void RecordFailure( Exception error )
    {
        var now = _time.GetTimestamp( );
        while ( _failures.TryPeek( out var first ) && _time.GetElapsedTime( first, now ) > TimeSpan.FromSeconds( 10 ) )
        {
            _failures.Dequeue( );
        }

        var count = error is AggregateException aggregate
            ? aggregate.Flatten( )
                .InnerExceptions.Count
            : 1;

        for ( var index = 0; index < count; index++ )
        {
            _failures.Enqueue( now );
        }

        _logger.LogError( error, "Overlay handler failed." );
        RequestFrame( );
        if ( _failures.Count >= 20 )
        {
            RequestExit( OverlayExitReason.HandlerFailures );
        }
    }

    private static bool IsOrdinaryEnding( OverlayExitReason reason ) =>
        reason is OverlayExitReason.Requested or OverlayExitReason.HiddenAfterFocusLoss;

    /// <summary>Keeps the first reason, except that a failure replaces an ordinary ending so the run still reports it.</summary>
    private void RequestExit( OverlayExitReason reason )
    {
        if ( !ExitRequested || IsOrdinaryEnding( ExitReason ) && !IsOrdinaryEnding( reason ) )
        {
            ExitReason = reason;
        }
    }

    /// <summary>
    /// Runs <paramref name="action"/> each time sizing resets the viewport until the overlay first shows a frame: the size is known and the
    /// viewport set, and what the action starts, such as a capture's suppression, decides the frame about to be drawn. A configure that
    /// resizes or rescales the overlay while it is still unseen resets the viewport again, so the action runs again for the new size.
    /// </summary>
    public void BeforeShown( Action action ) => _beforeShown = _seen ? null : action;

    public void UnmapForDialog( )
    {
        foreach ( var host in _monitors.Hosts )
        {
            host.Surface.UnmapForDialog( );
        }

        _connection.Display.TryFlush( );
    }

    public void RemapAfterDialog( )
    {
        foreach ( var host in _monitors.Hosts )
        {
            if ( _options.HoldDrawingKeyboardUnderPointer )
            {
                host.Surface.Keyboard( ReferenceEquals( host, Toolbar ) ? KeyboardMode( ) : OverlayKeyboard.None );
            }

            host.Surface.RemapAfterDialog( );
        }
    }

    internal static bool ContainsOutOfMemory( Exception error ) => error is OutOfMemoryException ||
                                                                  error is AggregateException aggregate && aggregate.InnerExceptions.Any( ContainsOutOfMemory );
}

file static class LocalNames
{
    internal const string EventsRead = "events_read";

    internal const string PollBegin = "poll_begin";

    internal const string PollReturn = "poll_return";

    internal const string RestoreFrozen = "restore_frozen";
}
