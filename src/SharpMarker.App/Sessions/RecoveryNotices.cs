using System.Collections.Immutable;
using Microsoft.Extensions.Logging;
using SharpMarker.Config.Storage;
using SharpMarker.Foundation;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App;

/// <summary>
/// The independent shutdown recovery copies found at startup and each opening, until their notice is dismissed. Shutdown waits for the
/// startup scan, opening refreshes and acknowledgements. Revision stamps keep an older refresh from reviving a dismissed condition.
/// </summary>
internal sealed class RecoveryNotices( Task startup, ILogger logger )
{
    private const int MaximumNotices = 20;

    private CatalogueEntry[] _entries = [];

    private readonly ConditionRefresh _refresh = new( startup );

    /// <summary>The startup scan, opening refreshes and acknowledgements; shutdown waits for them.</summary>
    internal Task Work => _refresh.Work;

    /// <summary>The recovery copies whose notice shows.</summary>
    internal IReadOnlyList<CatalogueEntry> Entries => _entries;

    internal bool Found( ImmutableArray<CatalogueEntry> entries, long? revision = null )
    {
        if ( revision is { } expected && !_refresh.Complete( expected ) )
        {
            return false;
        }

        _entries = entries.ToArray( );

        return true;
    }

    internal void Refresh( SessionCatalogue catalogue, string directory, string stateDirectory, Action<RecoveriesFound> post )
    {
        _refresh.Request( revision =>
        {
            ImmutableArray<CatalogueEntry>? entries = null;
            try
            {
                var observation = Observe( catalogue, directory, stateDirectory );
                if ( observation.Complete )
                {
                    entries = observation.Entries;
                }
            }
            catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
            {
                logger.LogWarning( error, "Could not refresh recovery copies." );
            }
            finally
            {
                post( new RecoveriesFound( entries, revision ) );
            }

            return Task.CompletedTask;
        } );
    }

    internal void Failed( long revision ) => _refresh.Complete( revision );

    internal void Clear( )
    {
        _refresh.Invalidate( );
        _entries = [];
    }

    internal void Close( ) => _refresh.Close( );

    /// <summary>Acknowledges the dismissed recovery copies on a worker.</summary>
    internal void Dismiss( )
    {
        if ( _entries.Length == 0 )
        {
            return;
        }

        var dismissed = _entries;
        Clear( );
        var acknowledging = Task.Run( ( ) => Acknowledge( dismissed ) );
        _refresh.Join( acknowledging );
    }

    private void Acknowledge( CatalogueEntry[] dismissed )
    {
        foreach ( var entry in dismissed )
        {
            try
            {
                RecoverySessions.Acknowledge( entry.Path );
            }
            catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or ArgumentException )
            {
                logger.LogWarning( error, "Could not acknowledge the recovery notice." );
            }
        }
    }

    /// <summary>The recovery copies in <paramref name="directories"/>, at most 20, each directory scanned once whatever path names it.</summary>
    internal static ImmutableArray<CatalogueEntry> Find( SessionCatalogue catalogue, params string[] directories ) => Observe( catalogue, directories ).Entries;

    private static RecoveryObservation Observe( SessionCatalogue catalogue, params string[] directories )
    {
        var found = ImmutableArray.CreateBuilder<CatalogueEntry>( );
        var complete = true;
        var scanned = new HashSet<string>( StringComparer.Ordinal );
        foreach ( var directory in directories.Distinct( StringComparer.Ordinal ) )
        {
            try
            {
                var canonical = NativeFiles.ResolvePath( directory );
                if ( !scanned.Add( canonical ) )
                {
                    continue;
                }

                var observation = RecoverySessions.Observe( canonical, catalogue );
                found.AddRange( observation.Entries );
                complete &= observation.Complete;
            }
            catch ( Exception error ) when ( error is ArgumentException or IOException or UnauthorizedAccessException )
            {
                // One unavailable folder must not hide recovery copies from the other folders.
                complete = false;
            }
        }

        var entries = found
            .DistinctBy( entry => entry.Path )
            .Take( MaximumNotices )
            .ToImmutableArray( );

        return new( entries, complete );
    }
}
