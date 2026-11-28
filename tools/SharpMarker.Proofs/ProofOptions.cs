using SharpMarker.Tooling;

namespace SharpMarker.Proofs;

/// <summary>
/// What every proof needs: the checkout, the folder its evidence goes to, the application under test, how to run a managed build
/// of it, and the library folder a nested Hyprland needs on this machine.
/// </summary>
internal sealed class ProofOptions
{
    internal const string OutputOption = "--output";

    internal const string AppOption = "--app";

    internal const string DotnetOption = "--dotnet";

    internal const string AquamarineOption = "--aquamarine";

    internal const string CompositorOption = "--compositor";

    internal const string PodmanStorageOption = "--podman-storage";

    internal const string PodmanRunrootOption = "--podman-runroot";

    public ProofOptions( CommandArguments arguments, string root )
    {
        Arguments = arguments;
        Root = Path.GetFullPath( root );
        Output = Path.GetFullPath( arguments.Require( OutputOption ) );
        Application = arguments.Optional( AppOption ) is { } app ? Path.GetFullPath( app ) : null;
        Dotnet = arguments.Optional( DotnetOption ) ?? "dotnet";
        Aquamarine = arguments.Optional( AquamarineOption ) is { } aquamarine ? Path.GetFullPath( aquamarine ) : null;
        Compositor = arguments.Optional( CompositorOption ) ?? "hyprland";
        PodmanStorage = PathOption( PodmanStorageOption );
        PodmanRunroot = PathOption( PodmanRunrootOption );
        if ( Compositor is not ("hyprland" or "sway" or "kwin") )
        {
            throw new ArgumentException( "--compositor must be hyprland, sway or kwin." );
        }
    }

    public CommandArguments Arguments { get; }

    public string Root { get; }

    public string Output { get; }

    public string? Application { get; }

    public string Dotnet { get; }

    public string? Aquamarine { get; }

    public string Compositor { get; }

    public string? PodmanStorage { get; }

    public string? PodmanRunroot { get; }

    /// <summary>The command that starts an application build: a managed assembly runs through dotnet, a native one directly.</summary>
    public IReadOnlyList<string> Command( string? application = null )
    {
        var path = application ?? Application ?? throw new ArgumentException( "Required option: " + AppOption );

        return path.EndsWith( StorageNames.Dll, StringComparison.Ordinal ) ? [Dotnet, path] : [path];
    }

    /// <summary>A path option of this proof, made absolute, or null when it was not given.</summary>
    public string? PathOption( string name ) => Arguments.Optional( name ) is { } value ? Path.GetFullPath( value ) : null;
}
