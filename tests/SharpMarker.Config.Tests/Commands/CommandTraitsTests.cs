using System.Runtime.CompilerServices;
using System.Text;

namespace SharpMarker.Config.Tests;

/// <summary>
/// What each command row declares besides its text and keys: where it shows, the traits it has, and the keys Help names instead of its own.
/// The table was captured from the rows before they named their traits, so a row that names one wrongly, or forgets one, fails here.
/// NeedsToolbar and NeedsSelection joined it when they replaced rules that read the command's name; the interaction availability table
/// shows that no refusal changed with them. Forwarded joined it when it replaced the runtime's list of the seven commands a forwarding
/// panel runs without closing. NeedsSettledInput joined it when it replaced the three command names in the runtime and availability check
/// that wait for settled input.
/// </summary>
public sealed class CommandTraitsTests
{
    [Fact]
    public void EveryCommandKeepsWhereItShowsAndItsTraits( )
    {
        var rows = new StringBuilder( );
        foreach ( var command in CommandSpecifications.All )
        {
            rows.Append( Row( command ) + '\n' );
        }

        Verify( rows.ToString( ) );
    }

    /// <summary>The id, the name, where it shows, the traits it has (or "-") and the keys Help names instead (or "-"), tab-separated.</summary>
    private static string Row( CommandSpecification command ) =>
        string.Join( '\t', command.Id.Value, command.Name, command.Exposure, Traits( command ), command.HelpBindingOverride ?? "-" );

    private static string Traits( CommandSpecification command )
    {
        var traits = new List<string>( );
        AddWhen( traits, command.AllowDuringTextInput, nameof( command.AllowDuringTextInput ) );
        AddWhen( traits, command.TextEditingShortcut, nameof( command.TextEditingShortcut ) );
        AddWhen( traits, command.AllowWhenHelpVisible, nameof( command.AllowWhenHelpVisible ) );
        AddWhen( traits, command.Bindable, nameof( command.Bindable ) );
        AddWhen( traits, command.Repeatable, nameof( command.Repeatable ) );
        AddWhen( traits, command.ShowInHelpWithoutBinding, nameof( command.ShowInHelpWithoutBinding ) );
        AddWhen( traits, command.RequiresValue, nameof( command.RequiresValue ) );
        AddWhen( traits, command.NeedsToolbar, nameof( command.NeedsToolbar ) );
        AddWhen( traits, command.NeedsSelection, nameof( command.NeedsSelection ) );
        AddWhen( traits, command.Forwarded, nameof( command.Forwarded ) );
        AddWhen( traits, command.NeedsSettledInput, nameof( command.NeedsSettledInput ) );

        return traits.Count == 0 ? "-" : string.Join( ' ', traits );
    }

    private static void AddWhen( List<string> traits, bool present, string name )
    {
        if ( present )
        {
            traits.Add( name );
        }
    }

    private static void Verify( string actual, [CallerFilePath] string source = "" )
    {
        var path = Path.ChangeExtension( source, ".verified.txt" );
        var expected = File.Exists( path ) ? File.ReadAllText( path ) : "";
        if ( expected != actual )
        {
            File.WriteAllText( Path.ChangeExtension( source, ".received.txt" ), actual );
        }

        Assert.Equal( expected, actual );
    }
}
