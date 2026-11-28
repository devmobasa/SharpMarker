using System.Diagnostics;

namespace SharpMarker.Tooling;

public static partial class MacPreviewBundle
{
    internal static async Task RequireArm64( string directory, string path )
    {
        var description = await Run( directory, "/usr/bin/file", "-b", path )
            .ConfigureAwait( false );
        if ( !description.StandardOutput.Contains( "arm64", StringComparison.Ordinal ) )
        {
            throw new InvalidOperationException( "Native code lacks arm64: " + path );
        }
    }

    internal static async Task RunToFile( string directory, string executable, string destination, params string[] arguments )
    {
        await using var output = File.Create( destination );
        await RunToStream( directory, executable, output, arguments )
            .ConfigureAwait( false );
    }

    // Preserve stdout byte for byte. Diagnostics stay on stderr and the potentially large patch never reaches the console.
    // A failed write stops the command, which would otherwise wait forever on a full pipe.
    internal static async Task RunToStream( string directory, string executable, Stream output, params string[] arguments )
    {
        using var process = StartProcess( directory, executable, arguments );
        var stderr = process.StandardError.ReadToEndAsync( );
        try
        {
            await process.StandardOutput.BaseStream
                .CopyToAsync( output )
                .ConfigureAwait( false );
        }
        catch
        {
            process.Kill( entireProcessTree: true );
            await process.WaitForExitAsync( )
                .ConfigureAwait( false );

            throw;
        }

        await process.WaitForExitAsync( )
            .ConfigureAwait( false );

        var errors = await stderr.ConfigureAwait( false );
        Console.Error.Write( errors );
        RequireSuccess( process, errors );
    }

    private static async Task<CommandOutput> Run( string directory, string executable, params string[] arguments )
    {
        using var process = StartProcess( directory, executable, arguments );
        var stdout = process.StandardOutput.ReadToEndAsync( );
        var stderr = process.StandardError.ReadToEndAsync( );
        await process.WaitForExitAsync( )
            .ConfigureAwait( false );

        var output = new CommandOutput( await stdout.ConfigureAwait( false ), await stderr.ConfigureAwait( false ) );
        Console.Write( output.StandardOutput );
        Console.Error.Write( output.StandardError );
        RequireSuccess( process, output.StandardOutput + output.StandardError );

        return output;
    }

    /// <summary>Runs a command and returns what it printed and its exit status without failing; the caller judges the outcome.</summary>
    private static async Task<CapturedOutput> Capture( string directory, string executable, params string[] arguments )
    {
        using var process = StartProcess( directory, executable, arguments );
        var stdout = process.StandardOutput.ReadToEndAsync( );
        var stderr = process.StandardError.ReadToEndAsync( );
        await process.WaitForExitAsync( )
            .ConfigureAwait( false );

        var output = new CapturedOutput( process.ExitCode, await stdout.ConfigureAwait( false ), await stderr.ConfigureAwait( false ) );
        Console.Write( output.StandardOutput );
        Console.Error.Write( output.StandardError );

        return output;
    }

    private static Process StartProcess( string directory, string executable, string[] arguments )
    {
        var start = new ProcessStartInfo( executable ) { WorkingDirectory = directory, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach ( var argument in arguments )
        {
            start.ArgumentList.Add( argument );
        }

        var process = Process.Start( start );
        if ( process is null )
        {
            throw new InvalidOperationException( "Could not start " + executable );
        }

        return process;
    }

    private static void RequireSuccess( Process process, string output )
    {
        if ( process.ExitCode != 0 )
        {
            throw new InvalidOperationException( $"{process.StartInfo.FileName} exited with {process.ExitCode}.\n{output}" );
        }
    }

    private sealed record CommandOutput( string StandardOutput, string StandardError );

    private sealed record CapturedOutput( int ExitCode, string StandardOutput, string StandardError );
}
