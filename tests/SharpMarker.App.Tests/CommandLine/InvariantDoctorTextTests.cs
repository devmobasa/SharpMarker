using System.Collections;
using SharpMarker.App;
using SharpMarker.Services.Diagnostics;
using SharpMarker.Services.Integration;

namespace SharpMarker.App.Tests;

/// <summary>The command line's invariant wording and the English catalogue Settings and the overlay show say the same.</summary>
public sealed class InvariantDoctorTextTests
{
    [Fact]
    public void EveryCaptionAndTableMatchesTheEnglishCatalogue( )
    {
        DoctorText invariant = new InvariantDoctorText( );
        DoctorText english = new EnglishDoctorText( );

        foreach ( var property in typeof( DoctorText ).GetProperties( ) )
        {
            var expected = property.GetValue( english );
            var actual = property.GetValue( invariant );
            if ( expected is IEnumerable table and not string )
            {
                Assert.Equal( table.Cast<object>( ), (( IEnumerable ) actual!).Cast<object>( ) );

                continue;
            }

            Assert.Equal( expected, actual );
        }
    }

    [Fact]
    public void EveryFormattedPhraseMatchesTheEnglishCatalogue( )
    {
        DoctorText invariant = new InvariantDoctorText( );
        DoctorText english = new EnglishDoctorText( );

        Assert.Equal( Phrases( english ), Phrases( invariant ) );
    }

    private static string[] Phrases( DoctorText text ) =>
    [
        text.Generated( "t" ), text.ProtocolVersion( 4 ), text.Failed( "d" ), text.Running( 7, "u" ), text.Running( null, null ), text.Hours( 2, 5 ),
        text.Minutes( 3 ), text.Seconds( 9 ), text.Size( "1.5", DoctorSizeUnit.Bytes ), text.Size( "1.5", DoctorSizeUnit.KiB ),
        text.Size( "1.5", DoctorSizeUnit.MiB ), text.Modified( "m" ), text.Languages( "l" ), text.MissingLanguages( "x" ), text.MissingEncoders( "e" ),
        text.Compositor( DoctorCompositorKind.Hyprland, null ), text.Compositor( DoctorCompositorKind.Sway, "1.10" ),
        text.FileStates[SetupFileState.Changed], text.CommandLabel( "present.toggle-help" ), text.CommandLabel( "no.such-command" )
    ];
}
