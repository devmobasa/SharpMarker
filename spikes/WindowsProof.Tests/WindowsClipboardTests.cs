using System.Runtime.InteropServices;
using SharpMarker.DesktopPreview;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.WindowsProof.Tests;

public sealed class WindowsClipboardTests
{
    [Fact]
    public async Task DelayedReadTimesOutAndOccupiesTheOnlyWorkerSlotUntilItReturns( )
    {
        var stop = TestContext.Current.CancellationToken;
        var entered = Signal( );
        var exited = Signal( );
        using var release = new ManualResetEventSlim( );
        var native = new TestClipboard
        {
            Read = _ =>
            {
                entered.TrySetResult( (Environment.CurrentManagedThreadId, Thread.CurrentThread.GetApartmentState( )) );
                release.Wait( TestDeadline );
                exited.TrySetResult( (0, ApartmentState.Unknown) );

                return "stale clipboard contents";
            }
        };
        using var clipboard = new WindowsClipboard( ( ) => native, RequestDeadline );

        var pending = clipboard.ReadAsync( stop );
        var (thread, apartment) = await entered.Task.WaitAsync( TestDeadline, stop );
        Assert.NotEqual( Environment.CurrentManagedThreadId, thread );
        if ( OperatingSystem.IsWindows( ) )
        {
            Assert.Equal( ApartmentState.STA, apartment );
        }

        try
        {
            await ExpectNotice( pending, WorkerNoticeId.OperationTimeout );
            await ExpectNotice( clipboard.WriteAsync( "must stay out", stop ), WorkerNoticeId.SystemClipboardBusy );
        }
        finally
        {
            release.Set( );
        }

        await exited.Task.WaitAsync( TestDeadline, stop );
        Assert.Equal( 0, native.Publications );
        Assert.True( pending.IsFaulted );
    }

    [Fact]
    public async Task AWriteCanceledBeforePublicationLeavesTheClipboardAlone( )
    {
        var stop = TestContext.Current.CancellationToken;
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource( stop );
        using var release = new ManualResetEventSlim( );
        var prepared = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var native = new TestClipboard
        {
            BeforePublication = ( ) =>
            {
                prepared.TrySetResult( );
                release.Wait( TestDeadline );
            }
        };
        using var clipboard = new WindowsClipboard( ( ) => native, TestDeadline );
        var pending = clipboard.WriteAsync( "must stay out", cancel.Token );
        await prepared.Task.WaitAsync( TestDeadline, stop );

        cancel.Cancel( );
        try
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => pending );
        }
        finally
        {
            release.Set( );
            clipboard.Dispose( );
        }

        await native.Stopped.Task.WaitAsync( TestDeadline, stop );
        Assert.Equal( 0, native.Publications );
    }

    [Fact]
    public async Task TimeoutDuringPublicationReportsUncertaintyWithoutRetrying( )
    {
        var stop = TestContext.Current.CancellationToken;
        using var release = new ManualResetEventSlim( );
        var publishing = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var native = new TestClipboard
        {
            DuringPublication = ( ) =>
            {
                publishing.TrySetResult( );
                release.Wait( TestDeadline );
            }
        };
        using var clipboard = new WindowsClipboard( ( ) => native, RequestDeadline );
        var pending = clipboard.WriteAsync( "may already have copied", stop );
        await publishing.Task.WaitAsync( TestDeadline, stop );

        try
        {
            await ExpectNotice( pending, WorkerNoticeId.ClipboardPublicationUncertain );
            await ExpectNotice( clipboard.ReadAsync( stop ), WorkerNoticeId.SystemClipboardBusy );
        }
        finally
        {
            release.Set( );
            clipboard.Dispose( );
        }

        await native.Stopped.Task.WaitAsync( TestDeadline, stop );
        Assert.Equal( 1, native.Publications );
    }

    [Fact]
    public async Task ShutdownDismissesAQueuedWriteBeforeTheNativeOwnerStarts( )
    {
        var stop = TestContext.Current.CancellationToken;
        using var start = new ManualResetEventSlim( );
        var native = new TestClipboard( );
        using var clipboard = new WindowsClipboard( ( ) =>
        {
            start.Wait( TestDeadline );

            return native;
        }, TestDeadline );
        var pending = clipboard.WriteAsync( "must stay out", stop );
        clipboard.Dispose( );

        try
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => pending );
        }
        finally
        {
            start.Set( );
        }

        await native.Stopped.Task.WaitAsync( TestDeadline, stop );
        Assert.Equal( 0, native.Publications );
    }

    [Fact]
    public void TextUsesTerminatedUnicodeAndWindowsLineEndings( )
    {
        const string mixed = "Å 👩‍💻\nHello\r\n再见\rEnd";
        const string expected = "Å 👩‍💻\r\nHello\r\n再见\r\nEnd";
        var prepared = WindowsClipboardText.Prepare( mixed );
        Assert.Equal( expected, prepared );
        var address = Marshal.StringToHGlobalUni( $"{prepared}\0padding" );
        try
        {
            Assert.Equal( expected, WindowsClipboardText.Decode( ( nuint ) ((prepared.Length + 9) * sizeof( char )), address ) );
            var unterminated = Assert.Throws<PreviewClipboardException>(
                ( ) => WindowsClipboardText.Decode( ( nuint ) (prepared.Length * sizeof( char )), address ) );
            Assert.Equal( WorkerNoticeId.ClipboardReadFailed, unterminated.Notice );
        }
        finally
        {
            Marshal.FreeHGlobal( address );
        }
    }

    [Fact]
    public void OversizedTextIsRefusedBeforeReadingNativeMemory( )
    {
        var oversized = Assert.Throws<PreviewClipboardException>( ( ) => WindowsClipboardText.Decode( WindowsClipboardText.MaximumBytes + 2, 0 ) );
        Assert.Equal( WorkerNoticeId.ClipboardTextTooLarge, oversized.Notice );
        var text = new string( '\n', WindowsClipboardText.MaximumBytes / 4 );
        var overAfterConversion = Assert.Throws<PreviewClipboardException>( ( ) => WindowsClipboardText.Prepare( text ) );
        Assert.Equal( WorkerNoticeId.ClipboardTextTooLarge, overAfterConversion.Notice );
    }

    private static async Task ExpectNotice( Task task, WorkerNoticeId notice )
    {
        var error = await Assert.ThrowsAsync<PreviewClipboardException>( ( ) => task );
        Assert.Equal( notice, error.Notice );
    }

    private static TaskCompletionSource<(int Thread, ApartmentState Apartment)> Signal( ) => new( TaskCreationOptions.RunContinuationsAsynchronously );

    private static readonly TimeSpan RequestDeadline = TimeSpan.FromSeconds( 1 );

    private static readonly TimeSpan TestDeadline = TimeSpan.FromSeconds( 10 );

    private sealed class TestClipboard : IWindowsClipboard
    {
        internal Func<ClipboardTransfer, string?>? Read { get; init; }

        internal Action? BeforePublication { get; init; }

        internal Action? DuringPublication { get; init; }

        internal int Publications { get; private set; }

        internal TaskCompletionSource Stopped { get; } = new( TaskCreationOptions.RunContinuationsAsynchronously );

        public void WaitForWork( AutoResetEvent ready ) => ready.WaitOne( );

        public string? ReadText( ClipboardTransfer transfer ) => Read?.Invoke( transfer );

        public void WriteText( string text, ClipboardTransfer transfer )
        {
            BeforePublication?.Invoke( );
            transfer.BeginPublication( );
            DuringPublication?.Invoke( );
            Publications++;
        }

        public byte[]? ReadShapes( ClipboardTransfer transfer ) => throw new NotSupportedException( );

        public byte[]? ReadPng( ClipboardTransfer transfer ) => throw new NotSupportedException( );

        public void WriteShapes( byte[] bytes, ClipboardTransfer transfer ) => throw new NotSupportedException( );

        public void Dispose( ) => Stopped.SetResult( );
    }
}
