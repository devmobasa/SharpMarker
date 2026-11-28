using SharpMarker.Foundation;

namespace SharpMarker.Foundation.Tests;

public sealed class ResultTests
{
    [Fact]
    public void AValueMatchesItsCase( )
    {
        Result<int, string> result = Result.Ok( 41 );

        Assert.Equal( "ok 41", Describe( result ) );
    }

    [Fact]
    public void AFailureMatchesItsCase( )
    {
        Result<int, string> result = Result.Err( "busy" );

        Assert.Equal( "err busy", Describe( result ) );
    }

    [Fact]
    public void AnEmptyResultMatchesNullAndHasNoValue( )
    {
        Result<int, string> result = default;

        Assert.Equal( "empty", Describe( result ) );
        Assert.False( result.HasValue );
        Assert.Null( result.Value );
    }

    [Fact]
    public void TheSameTypeOnBothSidesKeepsTheCasesApart( )
    {
        Result<int, int> ok = Result.Ok( 1 );
        Result<int, int> err = Result.Err( 1 );

        Assert.True( ok.TryGetOk( out _, out _ ) );
        Assert.False( err.TryGetOk( out _, out _ ) );
    }

    [Fact]
    public void TryGetOkGivesTheValueOrTheFailure( )
    {
        Result<int, string> ok = Result.Ok( 41 );
        Result<int, string> err = Result.Err( "busy" );

        Assert.True( ok.TryGetOk( out var value, out _ ) );
        Assert.Equal( 41, value );
        Assert.False( err.TryGetOk( out _, out var failure ) );
        Assert.Equal( "busy", failure );
    }

    [Fact]
    public void ADefaultCaseIsRefusedRatherThanReadAsAMadeOne( )
    {
        Assert.Throws<ArgumentException>( ( ) => new Result<string, string>( default( Ok<string> ) ) );
        Assert.Throws<ArgumentException>( ( ) => new Result<string, string>( default( Err<string> ) ) );
    }

    // A failed extraction used to hand out a made case with a null payload, which a result then took.
    [Fact]
    public void AFailedExtractionHandsOutNoCaseAResultWouldTake( )
    {
        Result<string, string> empty = default;
        Result<string, string> success = Result.Ok( "kept" );

        Assert.False( empty.TryGetValue( out Ok<string> ok ) );
        Assert.False( success.TryGetValue( out Err<string> err ) );
        Assert.Throws<ArgumentException>( ( ) => new Result<string, string>( ok ) );
        Assert.Throws<ArgumentException>( ( ) => new Result<string, string>( err ) );
    }

    [Fact]
    public void APayloadThatMayBeNullStaysAllowed( )
    {
        Result<string?, string> result = Result.Ok<string?>( null );

        Assert.True( result.TryGetOk( out var value, out _ ) );
        Assert.Null( value );
    }

    [Fact]
    public void TryGetOkRefusesAnEmptyResult( )
    {
        Result<int, string> empty = default;

        Assert.Throws<InvalidOperationException>( ( ) => empty.TryGetOk( out _, out _ ) );
    }

    [Fact]
    public void ValueBoxesTheActiveCaseForTheCompilerOnly( )
    {
        Result<int, string> ok = Result.Ok( 41 );
        Result<int, string> err = Result.Err( "busy" );

        Assert.Equal( new Ok<int>( 41 ), ok.Value );
        Assert.Equal( new Err<string>( "busy" ), err.Value );
    }

    [Fact]
    public void AnEarlyReturnWidensAFailureIntoANamedUnion( )
    {
        var loaded = Load( "lost" );

        var text = loaded switch
        {
            Ok<int> => "ok",
            Err<LoadProblem> { Error: Missing missing } => "missing " + missing.Name,
            Err<LoadProblem> { Error: Corrupt corrupt } => "corrupt " + corrupt.Name,
            Err<LoadProblem> { Error: null } => "no problem",
            null => "empty"
        };

        Assert.Equal( "missing lost", text );
        Assert.True( Load( "kept" ).TryGetOk( out var value, out _ ) );
        Assert.Equal( 2, value );
    }

    private static string Describe( Result<int, string> result ) => result switch
    {
        Ok<int> ok => "ok " + ok.Value,
        Err<string> err => "err " + err.Error,
        null => "empty"
    };

    private static Result<int, Missing> Find( string name ) => name == "kept" ? Result.Ok( 1 ) : Result.Err( new Missing( name ) );

    private static Result<int, LoadProblem> Load( string name )
    {
        if ( !Find( name ).TryGetOk( out var found, out var missing ) )
        {
            return Result.Err<LoadProblem>( missing );
        }

        return Result.Ok( found + 1 );
    }

    private sealed record Missing( string Name );

    private sealed record Corrupt( string Name );

    private union LoadProblem( Missing, Corrupt );
}
