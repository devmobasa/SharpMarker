using SharpMarker.Foundation;
using SharpMarker.TestSupport;

namespace SharpMarker.Foundation.Tests;

/// <summary>A result is read on paths that must not allocate, so matching it and returning early allocate nothing.</summary>
[Collection( HotPathMeasurement.CollectionName )]
public sealed class ResultAllocationTests
{
    [Fact]
    public void MatchingAResultAllocatesNothing( )
    {
        Result<int, string> result = Result.Ok( 41 );
        var total = 0;

        var bytes = HotPathMeasurement.AllocatedBytes( ( ) => total += Read( result ) );

        Assert.Equal( 0, bytes );
    }

    [Fact]
    public void ReturningEarlyAllocatesNothing( )
    {
        Result<int, string> result = Result.Ok( 41 );
        var total = 0;

        var bytes = HotPathMeasurement.AllocatedBytes( ( ) => total += Doubled( result ) );

        Assert.Equal( 0, bytes );
    }

    [Fact]
    public void MatchingAndReturningAFailureAllocateNothing( )
    {
        Result<int, string> result = Result.Err( "busy" );
        var total = 0;

        var bytes = HotPathMeasurement.AllocatedBytes( ( ) => total += Read( result ) + Doubled( result ) );

        Assert.Equal( 0, bytes );
    }

    // A value-type failure would box if passing it on went through object: the measurement covers making the new failure result.
    [Fact]
    public void PassingAValueTypeFailureOnAllocatesNothing( )
    {
        Result<string, int> result = Result.Err( 7 );
        var total = 0;

        var bytes = HotPathMeasurement.AllocatedBytes( ( ) => total += Code( Forward( result ) ) );

        Assert.Equal( 0, bytes );
    }

    private static Result<string, int> Forward( Result<string, int> result )
    {
        if ( !result.TryGetOk( out var value, out var code ) )
        {
            return Result.Err( code );
        }

        return Result.Ok( value );
    }

    private static int Code( Result<string, int> result ) => result switch
    {
        Ok<string> => 0,
        Err<int> err => err.Error,
        null => -1
    };

    private static int Read( Result<int, string> result ) => result switch
    {
        Ok<int> ok => ok.Value,
        Err<string> => -1,
        null => -2
    };

    private static int Doubled( Result<int, string> result )
    {
        if ( !result.TryGetOk( out var value, out _ ) )
        {
            return -1;
        }

        return value * 2;
    }
}
