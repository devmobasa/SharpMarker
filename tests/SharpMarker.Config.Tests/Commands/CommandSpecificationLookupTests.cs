namespace SharpMarker.Config.Tests;

/// <summary>
/// Settings diagnoses the bindings on every field edit, and the reader resolves each binding's name: both look commands up in the
/// specifications' own dictionaries instead of building one or scanning the list each time.
/// </summary>
public sealed class CommandSpecificationLookupTests( ITestOutputHelper output )
{
    /// <summary>What diagnosing the default bindings may allocate: the chord owners and the parsed chords, not a dictionary of every command.</summary>
    private const long DiagnoseBudget = 98_304;

    [Fact]
    public void EveryCommandIsFoundByItsIdAndItsName( )
    {
        Assert.Equal( CommandSpecifications.All.Length, CommandSpecifications.ById.Count );
        Assert.Equal( CommandSpecifications.All.Length, CommandSpecifications.ByName.Count );
        foreach ( var command in CommandSpecifications.All )
        {
            Assert.Same( command, CommandSpecifications.ById[command.Id] );
            Assert.Same( command, CommandSpecifications.ByName[command.Name] );
            Assert.True( ConfigReader.BindingId( command.Name, out var id ) );
            Assert.Equal( command.Id, id );
        }

        Assert.False( ConfigReader.BindingId( "no_such_command", out _ ) );
    }

    [Fact]
    public void ResolvingABindingsNameAllocatesNoMoreThanParsingIt( )
    {
        var names = CommandSpecifications
            .All.Select( command => command.Name )
            .ToArray( );

        Resolve( names );
        Parse( names );
        var before = GC.GetAllocatedBytesForCurrentThread( );
        Parse( names );
        var parsing = GC.GetAllocatedBytesForCurrentThread( ) - before;
        before = GC.GetAllocatedBytesForCurrentThread( );
        Resolve( names );
        var resolving = GC.GetAllocatedBytesForCurrentThread( ) - before;

        output.WriteLine( $"{names.Length} names: parsing {parsing} bytes, resolving {resolving} bytes" );
        Assert.Equal( parsing, resolving );
    }

    [Fact]
    public void DiagnosingTheDefaultBindingsHasABudget( )
    {
        var config = new AppConfig( );
        BindingValidation.Diagnose( config );
        var before = GC.GetAllocatedBytesForCurrentThread( );
        var issues = BindingValidation.Diagnose( config );
        var bytes = GC.GetAllocatedBytesForCurrentThread( ) - before;

        output.WriteLine( $"diagnosing the default bindings: {bytes} bytes" );
        Assert.Empty( issues );
        Assert.True( bytes <= DiagnoseBudget, $"{bytes} bytes" );
    }

    private static void Resolve( string[] names )
    {
        foreach ( var name in names )
        {
            _ = ConfigReader.BindingId( name, out _ );
        }
    }

    private static void Parse( string[] names )
    {
        foreach ( var name in names )
        {
            _ = CommandId.TryParse( name, out _ );
        }
    }
}
