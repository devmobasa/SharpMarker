using System.Diagnostics;

namespace SharpMarker.Architecture.Tests;

/// <summary>
/// The repository is C# with two small C helpers; tooling, tests and proofs are C# too. No Python file is tracked, and no PowerShell
/// file either: a standalone repository tool is a C# runfile. Names match in any case, as Windows reads Publish.PS1 as a script.
/// </summary>
public sealed class RepositoryLanguageTests
{
    [Fact]
    public void NoPythonIsTrackedAnywhereInTheRepository( ) => Assert.Empty( Tracked( ProjectModel.RepositoryRoot( ), PythonFiles ) );

    [Fact]
    public void NoPowerShellIsTrackedAnywhereInTheRepository( ) => Assert.Empty( Tracked( ProjectModel.RepositoryRoot( ), PowerShellFiles ) );

    [Fact]
    public void TheGuardsFindScriptsWhoseExtensionsAreInAnyCase( )
    {
        var repository = Directory.CreateTempSubdirectory( "sharpmarker-languages-" );
        try
        {
            Git( repository.FullName, "init", "-q" );
            foreach ( var name in new[] { "Publish.PS1", "Module.Psm1", "Tool.PY", "Program.cs" } )
            {
                File.WriteAllText( Path.Combine( repository.FullName, name ), "" );
            }

            Git( repository.FullName, "add", "--", "." );

            Assert.Equal( ["Module.Psm1", "Publish.PS1"], Tracked( repository.FullName, PowerShellFiles ).Order( StringComparer.Ordinal ) );
            Assert.Equal( ["Tool.PY"], Tracked( repository.FullName, PythonFiles ) );
        }
        finally
        {
            repository.Delete( recursive: true );
        }
    }

    private static readonly string[] PythonFiles = ["*.py", "*.pyw", "*.pyi", "*.ipynb", "requirements*.txt", "pyproject.toml"];

    private static readonly string[] PowerShellFiles = ["*.ps1", "*.psm1", "*.psd1"];

    /// <summary>Git's pathspec magic for a match in any case.</summary>
    private const string AnyCase = ":(icase)";

    private static string[] Tracked( string repository, string[] patterns ) =>
        Git( repository, ["ls-files", "-z", "--", .. patterns.Select( pattern => $"{AnyCase}{pattern}" )] )
            .Split( '\0', StringSplitOptions.RemoveEmptyEntries );

    /// <summary>Runs git in <paramref name="repository"/> alone: variables such as GIT_DIR from a calling hook would point it elsewhere.</summary>
    private static string Git( string repository, params string[] arguments )
    {
        var info = new ProcessStartInfo( "git" )
        {
            WorkingDirectory = repository,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        foreach ( var variable in info.Environment.Keys.Where( key => key.StartsWith( "GIT_", StringComparison.Ordinal ) ).ToArray( ) )
        {
            info.Environment.Remove( variable );
        }

        foreach ( var argument in arguments )
        {
            info.ArgumentList.Add( argument );
        }

        using var git = Process.Start( info ) ?? throw new InvalidOperationException( "git is required to list tracked files." );
        var errors = git.StandardError.ReadToEndAsync( );
        var output = git.StandardOutput.ReadToEnd( );
        git.WaitForExit( );

        Assert.True( git.ExitCode == 0, errors.Result );

        return output;
    }
}
