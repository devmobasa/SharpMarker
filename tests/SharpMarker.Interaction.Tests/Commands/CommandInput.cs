using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Invokes a command the way a user does: by a default chord through the real input router, or, for a command without a
/// default chord, by its id through the execution path that the palette and menu rows use.
/// </summary>
internal static class CommandInput
{
    public static Scenario PressDefaultKey( this Scenario s, string command, string chord )
    {
        var definition = s.App.Commands.Get( command );
        Assert.True( KeyChordParser.TryParse( chord, out var parsed, out var error ), error );

        var bindings = s.App.Commands.Bindings( definition.Id );
        Assert.Contains( bindings, binding => binding.Chord == parsed.Chord );

        return s.Key( chord );
    }

    /// <summary>Presses the default chord, or runs a command that has none by its id; a null chord means it has none.</summary>
    public static Scenario PressDefaultKeyOrRun( this Scenario s, string command, string? chord ) =>
        chord is null ? s.RunById( command ) : s.PressDefaultKey( command, chord );

    public static Scenario RunById( this Scenario s, string command, object? value = null )
    {
        var definition = s.App.Commands.Get( command );
        Assert.Empty( definition.Specification.DefaultBindings );

        return s.Command( command, value );
    }
}
