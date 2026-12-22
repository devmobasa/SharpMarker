using System.Text.RegularExpressions;

namespace SharpMarker.Proofs.Tests;

/// <summary>The proofs that CI runs under a headless Sway, read from the workflow, are ones that smproof still has.</summary>
public sealed partial class HostedProofTests
{
    [Fact]
    public void EveryProofTheWorkflowRunsIsInTheCatalogue( )
    {
        var workflow = File.ReadAllText( Path.Combine( Repository( ), ".github/workflows/validate.yml" ) );
        var list = HostedProofs( ).Match( workflow );
        Assert.True( list.Success, "validate.yml runs no compositor proof." );

        var proofs = list.Groups["proof"].Captures.Select( capture => capture.Value ).ToArray( );

        Assert.Contains( "spike compositor", proofs );
        Assert.Contains( proofs, proof => proof.StartsWith( "demo ", StringComparison.Ordinal ) );
        Assert.All( proofs, proof => Assert.Contains( ProofCatalog.All, known => $"{known.Group} {known.Name}" == proof ) );
    }

    [Fact]
    public void TheSwayImageIsBuiltFromAFixedBaseAndAFixedPackageArchive( )
    {
        var recipe = File.ReadAllText( Path.Combine( Repository( ), "tools/SharpMarker.Proofs/Compositors/sway.Containerfile" ) );

        Assert.Matches( "ARG ARCH_BASE=docker\\.io/library/archlinux@sha256:[0-9a-f]{64}\n", recipe );
        Assert.Matches( "https://archive\\.archlinux\\.org/repos/[0-9]{4}/[0-9]{2}/[0-9]{2}/", recipe );
    }

    private static string Repository( )
    {
        for ( var directory = new DirectoryInfo( AppContext.BaseDirectory ); directory is not null; directory = directory.Parent )
        {
            if ( File.Exists( Path.Combine( directory.FullName, "SharpMarker.slnx" ) ) )
            {
                return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException( "Run the proof tests in the repository checkout." );
    }

    [GeneratedRegex( "for proof in(?: '(?<proof>[a-z0-9 -]+)')+\n" )]
    private static partial Regex HostedProofs( );
}
