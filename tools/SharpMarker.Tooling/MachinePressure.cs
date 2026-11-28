using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using static SharpMarker.Tooling.ReceiptValues;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Tooling;

public static partial class MachinePressure
{
    public static JsonObject Sample( )
    {
        var pressure = new JsonObject( );
        foreach ( var kind in new[] { "cpu", "io", "memory" } )
        {
            var values = new JsonObject( );
            try
            {
                foreach ( var line in File.ReadLines( LocalNames.ProcPressure + kind ) )
                {
                    var fields = line.Split( ' ', StringSplitOptions.RemoveEmptyEntries );
                    var metrics = new JsonObject( );
                    foreach ( var field in fields.Skip( 1 ) )
                    {
                        var pair = field.Split( '=', 2 );
                        metrics[pair[0]] = double.Parse( pair[1], CultureInfo.InvariantCulture );
                    }

                    values[fields[0]] = metrics;
                }
            }
            catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
            {
                values[LocalNames.Unavailable] = true;
            }

            pressure[kind] = values;
        }

        return new( )
        {
            [LocalNames.AtUtc] = DateTimeOffset.UtcNow.ToString( LocalNames.YyyyMMDdTHHMmSsZ, CultureInfo.InvariantCulture ),
            [LocalNames.Load1] = double.Parse( File
                .ReadAllText( LocalNames.ProcLoadavg )
                .Split( ' ' )[0], CultureInfo.InvariantCulture ),
            [LocalNames.Cpus] = Math.Max( 1, GetProcessors( ) ),
            [LocalNames.Psi] = pressure
        };
    }

    public static async Task<JsonObject> WaitForQuiet( TimeSpan? timeout = null, Func<JsonObject>? sample = null, CancellationToken cancellation = default )
    {
        var budget = timeout ?? TimeSpan.FromSeconds( 180 );
        var start = Stopwatch.GetTimestamp( );
        var announced = false;
        while ( true )
        {
            cancellation.ThrowIfCancellationRequested( );
            var reading = (sample ?? Sample)( );
            var cpu = reading[LocalNames.Psi]?[LocalNames.Cpu]?[LocalNames.Some]?[LocalNames.Avg10];
            if ( Number( reading[LocalNames.Load1] ) < .5 * Number( reading[LocalNames.Cpus] ) && cpu is not null && Number( cpu ) < 5 )
            {
                return reading;
            }

            if ( !announced )
            {
                Console.WriteLine( "Waiting for a quiet machine: close other agents, builds and heavy apps " +
                $"(load1={Number( reading[LocalNames.Load1] ):F1}, CPU PSI={cpu}; limit {.5 * Number( reading[LocalNames.Cpus] ):F1} / 5)." );

                announced = true;
            }

            var remaining = budget - Stopwatch.GetElapsedTime( start );
            if ( remaining <= TimeSpan.Zero )
            {
                throw new IOException( "Machine did not become quiet within the bounded wait; no input sent. Close agents, builds and heavy apps." );
            }

            await Task
                .Delay( remaining < TimeSpan.FromSeconds( 2 ) ? remaining : TimeSpan.FromSeconds( 2 ), cancellation )
                .ConfigureAwait( false );
        }
    }

    [LibraryImport( ConfigTokens.NativeNames.Libc, EntryPoint = LocalNames.GetNprocs )]
    private static partial int GetProcessors( );
}

file static class LocalNames
{
    internal const string AtUtc = "at_utc";

    internal const string Avg10 = "avg10";

    internal const string Cpu = "cpu";

    internal const string Cpus = "cpus";

    internal const string GetNprocs = "get_nprocs";

    internal const string Load1 = "load1";

    internal const string ProcLoadavg = "/proc/loadavg";

    internal const string ProcPressure = "/proc/pressure/";

    internal const string Psi = "psi";

    internal const string Some = "some";

    internal const string Unavailable = "unavailable";

    internal const string YyyyMMDdTHHMmSsZ = "yyyy-MM-ddTHH:mm:ssZ";
}
