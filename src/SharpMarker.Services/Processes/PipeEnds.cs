using System.IO.Pipes;
using SharpMarker.Config.Native;

namespace SharpMarker.Services.Processes;

/// <summary>Whether a helper's output pipe has ended for good, so that reading it reaches its end without waiting for any process.</summary>
internal static class PipeEnds
{
    /// <summary>
    /// True when no process can write to the pipe any more, whatever is still buffered in it. A pipe that a detached child still holds open,
    /// or a stream that is not a pipe, reports false.
    /// </summary>
    internal static bool AllWritersClosed( Stream stream ) => stream is PipeStream pipe && NativeSystem.IsPipeHungUp( pipe.SafePipeHandle );
}
