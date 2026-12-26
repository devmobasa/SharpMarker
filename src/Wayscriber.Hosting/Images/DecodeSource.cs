using System.Collections.Immutable;
using Wayscriber.Domain;
using Wayscriber.Services.Persistence;

namespace Wayscriber.Hosting;

/// <summary>
/// The images a decode reads: those the session file holds and those not saved yet, taken together on the owner thread. The worker
/// releases <paramref name="Retained"/> when the decode ends.
/// </summary>
public sealed record DecodeSource( StoredSession? Retained, ImmutableDictionary<AssetId, byte[]> Pending );
