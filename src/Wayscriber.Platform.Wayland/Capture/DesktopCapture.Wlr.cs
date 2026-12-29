using global::Wayland;
using Wayscriber.Interaction.Operations;
using WlrScreencopyUnstable;

namespace Wayscriber.Platform.Wayland;

internal sealed partial class DesktopCapture
{
    /// <summary>
    /// wlr-screencopy of a whole output, without the cursor. The compositor describes each buffer type it can fill, then, from version 3,
    /// ends the list with buffer_done; earlier versions describe one shm buffer. The buffer holds the output in its hardware orientation,
    /// possibly bottom row first: the output's transform and the y-invert flag turn it upright.
    /// </summary>
    private sealed class WlrAttempt( DesktopCapture owner, WlOutput output, OutputTransform? transform, long deadline )
        : Attempt( owner, deadline ), ZwlrScreencopyFrameV1.IEvents
    {
        private readonly List<(WlShm.FormatEnum Format, int Width, int Height, int Stride)> _offers = [];

        private ZwlrScreencopyFrameV1? _frame;

        private bool _yInvert;

        internal override string Name => "wlr";

        internal override void Begin( )
        {
            if ( transform is null )
            {
                throw new WaylandException( "The output's transform is unknown." );
            }

            _frame = Owner.Connection.Screencopy!.CaptureBoundOutput( output );
            _frame.Events = this;
        }

        internal override void Close( )
        {
            _frame?.Destroy( );
            _frame = null;
        }

        public void OnBuffer( WlShm.FormatEnum format, uint width, uint height, uint stride )
        {
            _offers.Add( (format, ( int ) Math.Min( width, int.MaxValue ), ( int ) Math.Min( height, int.MaxValue ),
                ( int ) Math.Min( stride, int.MaxValue )) );

            if ( _frame is { Version: < 3 } )
            {
                Copy( );
            }
        }

        public void OnFlags( ZwlrScreencopyFrameV1.FlagsEnum flags ) => _yInvert = flags.HasFlag( ZwlrScreencopyFrameV1.FlagsEnum.YInvert );

        public void OnReady( uint tvSecHi, uint tvSecLo, uint tvNsec )
        {
            if ( Storage is not { } storage )
            {
                Owner.Failed( this, WorkerNoticeId.NativeFrameFailed );

                return;
            }

            Owner.Ready( this, storage, transform!.Value, _yInvert );
        }

        public void OnFailed( ) => Owner.Failed( this, WorkerNoticeId.NativeFrameFailed );

        public void OnDamage( uint x, uint y, uint width, uint height )
        {
        }

        public void OnLinuxDmabuf( uint format, uint width, uint height )
        {
        }

        public void OnBufferDone( ) => Copy( );

        private void Copy( )
        {
            if ( Storage is not null || _frame is null )
            {
                return;
            }

            if ( Choose( _offers.Select( offer => offer.Format ) ) is not { } format )
            {
                Owner.Failed( this, WorkerNoticeId.NativeShmUnsupported );

                return;
            }

            var offer = _offers.First( candidate => candidate.Format == format );
            if ( !CaptureStorage.Valid( offer.Width, offer.Height, offer.Stride ) )
            {
                Owner.Failed( this, WorkerNoticeId.NativeBufferStrideInvalid );

                return;
            }

            Storage = Owner.Storage( offer.Width, offer.Height, offer.Stride, format );
            _frame.Copy( Storage.Buffer! );
            Owner.Trace?.Invoke( LocalNames.WlrCopy );
        }
    }
}

file static class LocalNames
{
    internal const string WlrCopy = "wlr_copy";
}
