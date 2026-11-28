using System.Collections.Immutable;
using System.Diagnostics;
using System.Security.Cryptography;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Services.Tests;

public sealed partial class SessionStoreTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sharp-next-store-" ).FullName;
}
