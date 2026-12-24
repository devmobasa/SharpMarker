using SharpMarker.Config;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Commands;

/// <summary>
/// What a command that leads to others asks of the runtime: run a command, apply a changed configuration and remember an overlay choice.
/// Each is the runtime's own member, with its defaults for what it is not given.
/// </summary>
internal interface ICommandRunner : ICommandQueries
{
    Outcome Execute( string name, object? value = null );

    Outcome ApplyConfiguration( AppConfig config );

    Outcome RememberOverlay<T>( OverlayPreference<T> preference, T value ) where T : notnull;
}
