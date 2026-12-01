using System.Runtime.CompilerServices;
using System.Text;
using SharpMarker.Config;
using SharpMarker.Domain;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Why each command is refused, or "-" where it may run, in the situations its specification decides: idle with the Pen and with the
/// Select tool, the toolbar disabled with and without a chrome mode holding it, typing, cropping an image and Presenter mode's locked tool.
/// The table was captured before the catalogue read the specifications directly and before command names stopped deciding behaviour.
/// </summary>
[Trait( "Category", "WindowsKnownFailure" )]
public sealed class CommandAvailabilityTableTests
{
    private const string Header = "command\tpen\tselect\ttoolbar-off\tchrome-holds-toolbar\ttyping\tcropping\ttool-locked";

    [Fact]
    public void EveryCommandIsRefusedForTheSameReasonInEachSituation( )
    {
        var catalog = new CommandCatalog( new AppConfig( ), UiText.English.Commands, UiText.English.Drag );
        var situations = Situations( );
        var rows = new StringBuilder( );
        rows.AppendLine( Header );
        foreach ( var command in catalog.All )
        {
            var reasons = situations.Select( context => Reason( command.CanRun( context ) ) );
            rows.AppendLine( command.Name + '\t' + string.Join( '\t', reasons ) );
        }

        Verify( rows.ToString( ) );
    }

    /// <summary>The situations in the order of <see cref="Header"/>, each with nothing selected.</summary>
    private static CommandContext[] Situations( )
    {
        var pen = new CommandContext( Session.Create( ), [], ( _, _ ) => Outcome.Consumed ) { UiText = UiText.English };
        var tools = pen.Session.Tools with { CurrentTool = Tool.Select };
        var select = pen with { Session = pen.Session with { Tools = tools } };

        return
        [
            pen, select, pen with { ToolbarEnabled = false }, pen with { ToolbarEnabled = false, ChromeTakesToolbar = true }, pen with { TextInput = true },
            pen with { Cropping = true }, pen with { ToolLocked = true }
        ];
    }

    private static string Reason( Availability availability ) => availability.Available ? "-" : availability.Reason.ToString( );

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
