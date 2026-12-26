using System.Collections.Immutable;
using System.Diagnostics;
using System.Security.Cryptography;
using Wayscriber.Config.Storage;
using Wayscriber.Domain;
using Wayscriber.Domain.Kinds;
using Wayscriber.Services.Persistence;

namespace Wayscriber.Services.Tests;

public sealed partial class SessionStoreTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sharp-next-store-" ).FullName;
}
