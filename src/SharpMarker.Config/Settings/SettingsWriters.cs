using System.Collections.Concurrent;

namespace SharpMarker.Config;

/// <summary>FIFO admission shared by all settings writers for a resolved path in this process.</summary>
internal static class SettingsWriters
{
    private sealed class Queue
    {
        internal readonly object Gate = new( );

        internal long Next;

        internal long Serving;
    }

    private static readonly ConcurrentDictionary<string, Queue> Queues =
        new( OperatingSystem.IsWindows( ) ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal );

    internal static SettingsWriteResult Run( string path, Func<SettingsWriteResult> write, Action? waiting )
    {
        var queue = Queues.GetOrAdd( path, _ => new( ) );
        lock ( queue.Gate )
        {
            var ticket = queue.Next++;
            while ( ticket != queue.Serving )
            {
                waiting?.Invoke( );
                Monitor.Wait( queue.Gate );
            }

            try
            {
                // Release admission while doing I/O so later writers can receive their ordered tickets.
                Monitor.Exit( queue.Gate );
                try
                {
                    return write( );
                }
                finally
                {
                    Monitor.Enter( queue.Gate );
                }
            }
            finally
            {
                queue.Serving++;
                Monitor.PulseAll( queue.Gate );
            }
        }
    }
}
