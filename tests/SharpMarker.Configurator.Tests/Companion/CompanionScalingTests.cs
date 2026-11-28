namespace SharpMarker.Configurator.Tests;

public sealed class CompanionScalingTests
{
    private static (double? Applied, Dictionary<string, string> Written) Run( params (string Name, string Value)[] environment )
    {
        var values = environment.ToDictionary( entry => entry.Name, entry => entry.Value );
        var written = new Dictionary<string, string>( );
        var applied = CompanionScaling.Apply( name => values.GetValueOrDefault( name ), ( name, value ) => written[name] = value );

        return (applied, written);
    }

    [Fact]
    public void TheDesktopsGdkScaleBecomesAvaloniasScale( )
    {
        var (applied, written) = Run( ("GDK_SCALE", "1.75") );

        Assert.Equal( 1.75, applied );
        Assert.Equal( "1.75", written[CompanionScaling.AvaloniaGlobal] );
    }

    [Theory]
    [InlineData( "AVALONIA_GLOBAL_SCALE_FACTOR" )]
    [InlineData( "AVALONIA_SCREEN_SCALE_FACTORS" )]
    [InlineData( "QT_SCALE_FACTOR" )]
    [InlineData( "QT_SCREEN_SCALE_FACTORS" )]
    public void AnExplicitAvaloniaOrQtSettingIsNeverOverridden( string name )
    {
        var (applied, written) = Run( ("GDK_SCALE", "2"), (name, "1.5") );

        Assert.Null( applied );
        Assert.Empty( written );
    }

    [Theory]
    [InlineData( "" )]
    [InlineData( "1" )]
    [InlineData( "0.5" )]
    [InlineData( "8" )]
    [InlineData( "NaN" )]
    [InlineData( "two" )]
    public void MissingUnitOrImplausibleScalesChangeNothing( string value )
    {
        var (applied, written) = Run( ("GDK_SCALE", value) );

        Assert.Null( applied );
        Assert.Empty( written );
    }
}
