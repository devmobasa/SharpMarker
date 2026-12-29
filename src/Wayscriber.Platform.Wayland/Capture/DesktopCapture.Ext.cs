using ExtImageCaptureSource;
using ExtImageCopyCapture;
using global::Wayland;
using Wayscriber.Interaction.Operations;

namespace Wayscriber.Platform.Wayland;

internal sealed partial class DesktopCapture
{
    /// <summary>
    /// ext-image-copy-capture with a fresh session for each capture: only a session's first frame is exempt from waiting for the source
    /// to change. The session's constraints arrive in batches that end with done; a later batch replaces the earlier one whole. A frame
    /// failed because the constraints changed is retried once, after the new batch, in new storage.
    /// </summary>
    private sealed class ExtAttempt( DesktopCapture owner, WlOutput output, long deadline ) : Attempt( owner, deadline ),
        ExtImageCopyCaptureSessionV1.IEvents, ExtImageCopyCaptureFrameV1.IEvents
    {
        private readonly List<WlShm.FormatEnum> _offered = [];

        private ExtImageCaptureSourceV1? _source;

        private ExtImageCopyCaptureSessionV1? _session;

        private ExtImageCopyCaptureFrameV1? _frame;

        private (int Width, int Height)? _pendingSize;

        private readonly List<WlShm.FormatEnum> _pendingFormats = [];

        private (int Width, int Height)? _size;

        private OutputTransform _transform = OutputTransform.Normal;

        private bool _retried;

        private bool _awaitingConstraints = true;

        /// <summary>A batch arrived while a frame was pending: a constraints failure can retry at once, with no further batch to wait for.</summary>
        private bool _changed;

        internal override string Name => "ext";

        internal override void Begin( )
        {
            _source = Owner.Connection.OutputCaptureSources!.CreateSource( output );
            _session = Owner.Connection.CopyCapture!.CreateSession( _source, 0 );
            _session.Events = this;
        }

        internal override void Close( )
        {
            _frame?.Destroy( );
            _frame = null;
            _session?.Destroy( );
            _session = null;
            _source?.Destroy( );
            _source = null;
        }

        public void OnBufferSize( uint width, uint height ) =>
            _pendingSize = (( int ) Math.Min( width, int.MaxValue ), ( int ) Math.Min( height, int.MaxValue ));

        public void OnShmFormat( WlShm.FormatEnum format ) => _pendingFormats.Add( format );

        public void OnDmabufDevice( ReadOnlySpan<byte> device )
        {
        }

        public void OnDmabufFormat( uint format, ReadOnlySpan<byte> modifiers )
        {
        }

        public void OnDone( )
        {
            _size = _pendingSize;
            _offered.Clear( );
            _offered.AddRange( _pendingFormats );
            _pendingSize = null;
            _pendingFormats.Clear( );
            if ( _awaitingConstraints )
            {
                _awaitingConstraints = false;
                Capture( );
            }
            else
            {
                _changed = true;
            }
        }

        public void OnStopped( ) => Owner.Failed( this, WorkerNoticeId.NativeSessionStopped );

        public void OnTransform( WlOutput.TransformEnum transform )
        {
            if ( OutputGeometryTracker.MapTransform( transform ) is { } known )
            {
                _transform = known;
            }
            else
            {
                Owner.Failed( this, WorkerNoticeId.NativeTransformUnknown );
            }
        }

        public void OnDamage( int x, int y, int width, int height )
        {
        }

        public void OnPresentationTime( uint tvSecHi, uint tvSecLo, uint tvNsec )
        {
        }

        public void OnReady( )
        {
            if ( Storage is not { } storage )
            {
                Owner.Failed( this, WorkerNoticeId.NativeFrameFailed );

                return;
            }

            Owner.Ready( this, storage, _transform, false );
        }

        public void OnFailed( ExtImageCopyCaptureFrameV1.FailureReasonEnum reason )
        {
            if ( reason != ExtImageCopyCaptureFrameV1.FailureReasonEnum.BufferConstraints || _retried )
            {
                var failure = reason == ExtImageCopyCaptureFrameV1.FailureReasonEnum.Stopped
                    ? WorkerNoticeId.NativeSessionStopped
                    : WorkerNoticeId.NativeFrameFailed;
                Owner.Failed( this, failure );

                return;
            }

            _retried = true;
            _frame?.Destroy( );
            _frame = null;
            if ( Storage is { } storage )
            {
                Owner.Retire( storage );
                Storage = null;
            }

            if ( _changed )
            {
                Capture( );
            }
            else
            {
                _awaitingConstraints = true;
            }
        }

        private void Capture( )
        {
            _changed = false;
            if ( _size is not { } size || !CaptureStorage.Valid( size.Width, size.Height, size.Width * 4 ) )
            {
                Owner.Failed( this, WorkerNoticeId.NativeBufferSizeInvalid );

                return;
            }

            if ( Choose( _offered ) is not { } format )
            {
                Owner.Failed( this, WorkerNoticeId.NativeShmUnsupported );

                return;
            }

            Storage = Owner.Storage( size.Width, size.Height, size.Width * 4, format );
            _frame = _session!.CreateFrame( );
            _frame.Events = this;
            _frame.AttachBuffer( Storage.Buffer! );
            _frame.DamageBuffer( 0, 0, size.Width, size.Height );
            _frame.Capture( );
            Owner.Trace?.Invoke( LocalNames.ExtCapture );
        }
    }
}

file static class LocalNames
{
    internal const string ExtCapture = "ext_capture";
}
