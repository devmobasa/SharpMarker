using System.Diagnostics;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Tooling;

public enum HarnessSignal
{
    Hangup = 1,
    Interrupt = 2,
    Activate = 10,
    Terminate = 15
}

/// <summary>Owns direct-file logging and private child sessions; archives traces only after writers have stopped.</summary>
public sealed class HarnessProcesses : IDisposable
{
    private readonly List<Process> _children = [];

    private readonly OwnedSessions _sessions;

    private readonly Dictionary<string, string> _destinations = new( StringComparer.Ordinal );

    private readonly Dictionary<string, string> _parentOwnership = new( StringComparer.Ordinal );

    private TmpfsTraces? _traces;

    private bool _disposed;

    public HarnessProcesses( string root, string output, IReadOnlyDictionary<string, string>? parentEnvironment = null )
    {
        Output = Path.GetFullPath( output );
        Directory.CreateDirectory( Output );
        _sessions = new( Path.Combine( root, PathNames.ProcessesJsonl ), Guid
            .NewGuid( )
            .ToString( ConfigTokens.GuidFormats.Compact ) );

        foreach ( var key in new[] { OwnedSessions.TokenVariable, OwnedSessions.RegistryVariable, OwnedSessions.AncestorsVariable } )
        {
            if ( parentEnvironment?.TryGetValue( key, out var value ) == true )
            {
                _parentOwnership[key] = value;
            }
        }
    }

    public Dictionary<string, string> OwnedEnvironment( IReadOnlyDictionary<string, string> environment )
    {
        var combined = new Dictionary<string, string>( _parentOwnership, StringComparer.Ordinal );
        foreach ( var (key, value) in environment )
        {
            combined[key] = value;
        }

        return _sessions.EnvironmentFor( combined );
    }

    public string Output { get; }

    public string TracePath( string name, bool wire = false )
    {
        var file = name + (wire ? LocalNames.WireTrace : LocalNames.Trace);

        return _destinations.GetValueOrDefault( file, Path.Combine( Output, file ) );
    }

    public Process Spawn( IReadOnlyList<string> command, string name, IReadOnlyDictionary<string, string> environment, bool input = false, bool wire = false,
        bool memoryLog = false )
    {
        ObjectDisposedException.ThrowIf( _disposed, this );
        if ( command.Count == 0 ||
             name is ConfigTokens.StorageNames.CurrentDirectory or StorageNames.ParentDirectory ||
             string.IsNullOrEmpty( name ) ||
             Path.GetFileName( name ) != name )
        {
            throw new ArgumentException( "Invalid helper command or log name." );
        }

        if ( wire || memoryLog )
        {
            _traces ??= new TmpfsTraces( Output );
        }

        var output = wire || memoryLog ? _traces!.PathFor( name + LocalNames.Trace ) : Path.Combine( Output, name + PathNames.Trace );
        var error = wire ? _traces!.PathFor( name + LocalNames.WireTrace ) : output;
        _destinations[name + LocalNames.Trace] = output;
        if ( wire )
        {
            _destinations[name + LocalNames.WireTrace] = error;
        }

        var child = _sessions.StartLogged( command[0], command.Skip( 1 ), Output, OwnedEnvironment( environment ), output, error,
            input );

        _children.Add( child );

        return child;
    }

    public void Signal( Process child, HarnessSignal signal = HarnessSignal.Terminate )
    {
        if ( !_children.Contains( child ) )
        {
            throw new ArgumentException( "Can signal only this harness's child." );
        }

        if ( !child.HasExited )
        {
            using var identity = ProcessSignal.Open( child.Id );
            if ( !identity.Exited )
            {
                ProcessSignal.Signal( identity, ( int ) signal );
            }
        }
    }

    /// <summary>
    /// Signals the application inside a confined child rather than bubblewrap's monitor, which would end the sandbox without letting
    /// the application shut down. An unconfined child is signalled itself.
    /// </summary>
    public void SignalApplication( Process child, HarnessSignal signal )
    {
        if ( !_children.Contains( child ) )
        {
            throw new ArgumentException( "Can signal only this harness's child." );
        }

        if ( child.HasExited )
        {
            return;
        }

        using var identity = ProcessSignal.Open( ApplicationPid( child.Id ) );
        if ( !identity.Exited )
        {
            ProcessSignal.Signal( identity, ( int ) signal );
        }
    }

    /// <summary>The process a confined child runs: bubblewrap's monitor has exactly one child, the sandboxed command.</summary>
    internal static int ApplicationPid( int pid )
    {
        for ( var hop = 0; hop < 4; hop++ )
        {
            if ( File
                     .ReadAllText( $"/proc/{pid}/comm" )
                     .Trim( ) !=
                 LocalNames.Bwrap )
            {
                return pid;
            }

            var children = File
                .ReadAllText( $"/proc/{pid}/task/{pid}/children" )
                .Split( ' ', StringSplitOptions.RemoveEmptyEntries );

            if ( children.Length != 1 )
            {
                throw new IOException( "Owned application process is ambiguous: " + pid );
            }

            pid = int.Parse( children[0], System.Globalization.CultureInfo.InvariantCulture );
        }

        throw new IOException( "Owned application did not leave the sandbox wrapper: " + pid );
    }

    public void Stop( Process child )
    {
        Signal( child );
        if ( !child.WaitForExit( 3000 ) )
        {
            // Token-authorized groups cover detached clipboard owners too; never signal a numeric PID alone.
            _sessions.Kill( );
            if ( !child.WaitForExit( 3000 ) )
            {
                throw new IOException( "Owned helper did not stop: " + child.Id );
            }
        }

        child.StandardInput.Close( );
    }

    /// <summary>Stops every child, the last one started first. What a child left running of its own stays until this is disposed.</summary>
    public void StopChildren( )
    {
        foreach ( var child in _children
                     .AsEnumerable( )
                     .Reverse( ) )
        {
            Stop( child );
        }
    }

    public void Dispose( )
    {
        if ( _disposed )
        {
            return;
        }

        try
        {
            StopChildren( );
        }
        finally
        {
            _sessions.Kill( );
            foreach ( var child in _children )
            {
                child.WaitForExit( 3000 );
                child.Dispose( );
            }

            _traces?.Archive( );
            _disposed = true;
        }
    }
}

file static class LocalNames
{
    internal const string Bwrap = "bwrap";

    internal const string Trace = ".trace";

    internal const string WireTrace = ".wire.trace";
}
