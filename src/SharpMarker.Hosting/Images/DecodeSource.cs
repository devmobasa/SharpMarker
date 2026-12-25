using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Hosting;

/// <summary>
/// The images a decode reads: those the session file holds and those not saved yet, taken together on the owner thread. The worker
/// releases <paramref name="Retained"/> when the decode ends.
/// </summary>
public sealed record DecodeSource( StoredSession? Retained, ImmutableDictionary<AssetId, byte[]> Pending );
