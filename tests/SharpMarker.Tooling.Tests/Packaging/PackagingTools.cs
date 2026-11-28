using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

/// <summary>Runs <c>smtool package</c> operations in process and the distribution tools that inspect their output.</summary>
internal static class PackagingTools
{
    /// <summary>Whether <paramref name="program"/> is on PATH, so a test that needs it can skip explicitly without it.</summary>
    internal static bool Exist( string program ) => (Environment.GetEnvironmentVariable( "PATH" ) ?? "")
        .Split( Path.PathSeparator )
        .Any( directory => File.Exists( Path.Combine( directory, program ) ) );

    internal static Task<int> Package( ToolOperation operation, params string[] arguments )
    {
        var invocation = new ToolInvocation( ToolCommand.Package, operation );

        return PackageCommands.Run( operation, CliCommands.Options( invocation, arguments ) );
    }

    /// <summary>The standard output of a command that must succeed.</summary>
    internal static async Task<string> Output( string program, params string[] arguments )
    {
        var result = await ToolProcess.Run( program, arguments, cancellation: TestContext.Current.CancellationToken );
        Assert.True( result.ExitCode == 0, $"{program} exited {result.ExitCode}: {result.Error}" );

        return result.Output;
    }
}
