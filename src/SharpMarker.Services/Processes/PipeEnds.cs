using System.IO.Pipes;
using System.Runtime.InteropServices;
using SharpMarker.Config;

namespace SharpMarker.Services.Processes;

/// <summary>Whether a helper's output pipe has ended for good, so that reading it reaches its end without waiting for any process.</summary>
internal static partial class PipeEnds
{
    private const short PollIn = 0x1;

    private const short PollHangUp = 0x10;

    /// <summary>
    /// True when no process can write to the pipe any more, whatever is still buffered in it. A pipe that a detached child still holds open,
    /// or a stream that is not a pipe, reports false.
    /// </summary>
    internal static bool AllWritersClosed( Stream stream )
    {
        if ( stream is not PipeStream pipe )
        {
            return false;
        }

        var probe = new PollDescriptor { Descriptor = ( int ) pipe.SafePipeHandle.DangerousGetHandle( ), Events = PollIn };

        return Poll( ref probe, 1, 0 ) == 1 && (probe.Returned & PollHangUp) != 0;
    }

    [StructLayout( LayoutKind.Sequential )]
    private struct PollDescriptor
    {
        public int Descriptor;

        public short Events;

        public short Returned;
    }

    [LibraryImport( NativeNames.Libc, EntryPoint = NativeNames.Poll, SetLastError = true )]
    private static partial int Poll( ref PollDescriptor descriptors, nuint count, int timeout );
}
