using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Localization;
namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>
/// The interface text and the commands as the runtime holds them now, and whether a command may run. A language or configuration change
/// replaces the text and the catalogue, so what reads them asks each time instead of keeping them.
/// </summary>
internal interface ICommandQueries
{
    UiText UiText { get; }

    CommandCatalog Commands { get; }

    Availability Availability( string name, object? value = null ) => Availability( name, value, UiText );

    Availability Availability( string name, object? value, UiText text );
}
