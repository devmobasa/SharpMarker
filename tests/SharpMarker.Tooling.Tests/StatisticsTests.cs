using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class StatisticsTests
{
    [Theory]
    [InlineData( 2.675, 2, 2.67 )]
    [InlineData( 1.23455, 4, 1.2346 )]
    [InlineData( .005, 2, .01 )]
    [InlineData( 2.5, 0, 2 )]
    [InlineData( 3.5, 0, 4 )]
    [InlineData( -2.675, 2, -2.67 )]
    public void RoundingMatchesPythonForTheExactBinaryValue( double value, int digits, double expected ) =>
        Assert.Equal( expected, TraceStatistics.Rounded( value, digits ) );

    [Theory]
    [InlineData( 0 )]
    [InlineData( -1 )]
    [InlineData( double.NaN )]
    [InlineData( double.PositiveInfinity )]
    public void InvalidRefreshCannotCreateAnUnboundedVblankLoop( double period ) =>
        Assert.Throws<ArgumentOutOfRangeException>( ( ) => TraceStatistics.Slots( [], 1, period ) );

    [Theory]
    [InlineData( 2304, 200, 3840 )]
    [InlineData( 1296, 200, 2160 )]
    [InlineData( 101, 150, 126 )]
    [InlineData( 101, 160, 135 )]
    [InlineData( 1, 60, 1 )]
    [InlineData( 1, 59, 0 )]
    [InlineData( -1, 60, -1 )]
    [InlineData( -101, 150, -126 )]
    public void FractionalBufferDimensionsUseIntegerRoundHalfAwayFromZero( long logical, long units, long expected ) =>
        Assert.Equal( expected, FractionalScale.Dimension( logical, units ) );

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task FractionalRoundingAlsoMatchesTheRetainedCInputHelperHeader( )
    {
        using var work = new Workspace( );
        var source = work.Write( "round.c", """
                                            #include <stdio.h>
                                            #include "scale.h"
                                            int main(void) {
                                                printf("%d\n", buffer_dimension(2304,200));
                                                printf("%d\n", buffer_dimension(1296,200));
                                                printf("%d\n", buffer_dimension(101,150));
                                                printf("%d\n", buffer_dimension(101,160));
                                                printf("%d\n", buffer_dimension(1,60));
                                                printf("%d\n", buffer_dimension(1,59));
                                                printf("%d\n", buffer_dimension(-1,60));
                                                printf("%d\n", buffer_dimension(-101,150));
                                                return 0;
                                            }
                                            """ );

        var binary = Path.Combine( work.Root, "round" );
        var compilation = await ToolProcess.Run( "gcc",
            ["-Wall", "-Wextra", "-Werror", "-I" + Path.Combine( Workspace.Repository, "tools/SharpMarker.Proofs/Fractional" ), source, "-o", binary],
            cancellation: TestContext.Current.CancellationToken );

        Assert.Equal( 0, compilation.ExitCode );
        var result = await ToolProcess.Run( binary, [], cancellation: TestContext.Current.CancellationToken );

        Assert.Equal( 0, result.ExitCode );
        Assert.Equal( "3840\n2160\n126\n135\n1\n0\n-1\n-126\n", result.Output );
    }
}
