using System.Collections.Immutable;
using System.Security.Cryptography;
using Wayscriber.Config.Storage;
using Wayscriber.Domain;
using Wayscriber.Services.Persistence;

namespace Wayscriber.Services.Tests;

[Collection( "Asset descriptor capacity" )]
public sealed partial class AssetDescriptorLifetimeTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sm-assets-closing-" ).FullName;

    public AssetDescriptorLifetimeTests( )
    {
        // Other fixtures can abandon leases to their finalizer fallback. Clear those owners before testing the global capacity.
        // No collection occurs inside the descriptor release or admission scenarios below.
        GC.Collect( );
        GC.WaitForPendingFinalizers( );
        GC.Collect( );
    }
}
