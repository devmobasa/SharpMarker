using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

/// <summary>The copy of Tessera under vendor/ stays as its repository wrote it, and the vendor command copies, prunes and compares.</summary>
public sealed class VendorSyncTests
{
    // Vendored code is never edited here: a change belongs in Tessera's repository, copied again with `smtool vendor tessera`.
    [Fact]
    public void TheVendoredTesseraMatchesItsManifest( )
    {
        foreach ( var library in VendoredSource.TesseraLibraries )
        {
            var manifest = Path.Combine( library.Folder( Workspace.Repository ), VendorSync.Manifest );

            Assert.True( File.Exists( manifest ) );
            Assert.Empty( VendorSync.Edits( library, Workspace.Repository ) );
        }
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task OneCommandSyncsBothLibrariesAndTheirDistributedLicences( )
    {
        using var workspace = new Workspace( );
        var source = Checkout( workspace.Root );
        var tokens = Directory.CreateDirectory( Path.Combine( source, "src", "Tessera.Tokens" ) ).FullName;
        File.WriteAllText( Path.Combine( tokens, "Tessera.Tokens.csproj" ), "<Project />\n" );
        File.WriteAllText( Path.Combine( tokens, "ArgbColor.cs" ), "readonly record struct ArgbColor(byte A);\n" );
        var root = Directory.CreateDirectory( Path.Combine( workspace.Root, "repository" ) ).FullName;
        var cancellation = TestContext.Current.CancellationToken;

        Assert.Equal( 0, await VendorSync.Tessera( source, root, false, cancellation ) );
        Assert.Equal( 0, await VendorSync.Tessera( source, root, true, cancellation ) );
        foreach ( var library in VendoredSource.TesseraLibraries )
        {
            Assert.Empty( VendorSync.Edits( library, root ) );
            Assert.Equal( "MIT\n", File.ReadAllText( Path.Combine( root, "licenses", library.Name + "-MIT.txt" ) ) );
            Assert.Equal( "Tessera\n", File.ReadAllText( Path.Combine( root, "licenses", library.Name + "-NOTICE.txt" ) ) );
        }

        File.AppendAllText( Path.Combine( VendoredSource.TesseraTokens.Folder( root ), "ArgbColor.cs" ), "// stray edit\n" );

        Assert.Equal( 1, await VendorSync.Tessera( source, root, true, cancellation ) );
        Assert.Equal( 0, await VendorSync.Tessera( source, root, false, cancellation ) );
        File.Delete( Path.Combine( root, "licenses", "Tessera.Tokens-NOTICE.txt" ) );

        Assert.Equal( 1, await VendorSync.Tessera( source, root, true, cancellation ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task CopyingWritesTheFilesAndAManifestThatCatchesEditsAndStrays( )
    {
        using var workspace = new Workspace( );
        var source = Checkout( workspace.Root );
        var root = Directory.CreateDirectory( Path.Combine( workspace.Root, "repository" ) ).FullName;

        var copied = await VendorSync.Copy( VendoredSource.Tessera, source, root, TestContext.Current.CancellationToken );
        var folder = VendoredSource.Tessera.Folder( root );

        Assert.Equal( ["Kit/Kit.cs", "LICENSE", "NOTICE", "Tessera.csproj"], copied );
        Assert.False( File.Exists( Path.Combine( folder, "obj", "stale.cs" ) ) );
        Assert.Empty( VendorSync.Edits( VendoredSource.Tessera, root ) );
        Assert.Empty( VendorSync.Differences( VendoredSource.Tessera, source, root ) );

        File.AppendAllText( Path.Combine( folder, "Kit", "Kit.cs" ), "// edited here\n" );
        File.WriteAllText( Path.Combine( folder, "Kit", "Extra.cs" ), "class Extra { }\n" );

        Assert.Equal( ["Kit/Extra.cs", "Kit/Kit.cs"], VendorSync.Edits( VendoredSource.Tessera, root ) );
        Assert.Equal( ["Kit/Extra.cs", "Kit/Kit.cs"], VendorSync.Differences( VendoredSource.Tessera, source, root ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task CopyingAgainRemovesFilesTheCheckoutDroppedAndKeepsTheReadme( )
    {
        using var workspace = new Workspace( );
        var source = Checkout( workspace.Root );
        var root = Directory.CreateDirectory( Path.Combine( workspace.Root, "repository" ) ).FullName;
        await VendorSync.Copy( VendoredSource.Tessera, source, root, TestContext.Current.CancellationToken );
        var folder = VendoredSource.Tessera.Folder( root );
        File.WriteAllText( Path.Combine( folder, VendorSync.Readme ), "ours\n" );

        File.Delete( Path.Combine( source, "src", "Tessera", "Kit", "Kit.cs" ) );
        await VendorSync.Copy( VendoredSource.Tessera, source, root, TestContext.Current.CancellationToken );

        Assert.False( File.Exists( Path.Combine( folder, "Kit", "Kit.cs" ) ) );
        Assert.Equal( "ours\n", File.ReadAllText( Path.Combine( folder, VendorSync.Readme ) ) );
        Assert.Empty( VendorSync.Edits( VendoredSource.Tessera, root ) );
    }

    [Fact]
    public void AMissingCheckoutIsRefused( )
    {
        using var workspace = new Workspace( );

        var error = Assert.Throws<ArgumentException>( ( ) => VendorSync.Differences( VendoredSource.Tessera, workspace.Root, workspace.Root ) );

        Assert.Contains( "Tessera not found", error.Message, StringComparison.Ordinal );
    }

    /// <summary>A Tessera checkout with one source file, its licence files and build output that must not be copied.</summary>
    private static string Checkout( string root )
    {
        var source = Directory.CreateDirectory( Path.Combine( root, "tessera" ) ).FullName;
        var project = Directory.CreateDirectory( Path.Combine( source, "src", "Tessera", "Kit" ) ).FullName;
        Directory.CreateDirectory( Path.Combine( source, "src", "Tessera", "obj" ) );

        File.WriteAllText( Path.Combine( project, "Kit.cs" ), "class Kit { }\n" );
        File.WriteAllText( Path.Combine( source, "src", "Tessera", "Tessera.csproj" ), "<Project />\n" );
        File.WriteAllText( Path.Combine( source, "src", "Tessera", "obj", "stale.cs" ), "class Stale { }\n" );
        File.WriteAllText( Path.Combine( source, "LICENSE" ), "MIT\n" );
        File.WriteAllText( Path.Combine( source, "NOTICE" ), "Tessera\n" );

        return source;
    }
}
