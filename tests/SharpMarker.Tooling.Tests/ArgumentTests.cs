using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class ArgumentTests
{
    [Fact]
    public void ValuesSupportSeparateAndEqualsFormsWithoutLosingAnEmptyArgument( )
    {
        var arguments = new CommandArguments( ["--root=/tmp/a=b", "--number", "-1", "--empty=", "--flag"], ["--root", "--number", "--empty"], ["--flag"] );

        Assert.Equal( "/tmp/a=b", arguments.Require( "--root" ) );
        Assert.Equal( "-1", arguments.Require( "--number" ) );
        Assert.Equal( "", arguments.Require( "--empty" ) );
        Assert.True( arguments.Has( "--flag" ) );
    }

    [Theory]
    [InlineData( "--root", "--unknown" )]
    [InlineData( "--root=a", "--root=b" )]
    [InlineData( "--flag=true", "" )]
    [InlineData( "--flag", "--flag" )]
    public void MisspelledRepeatedOrIncompleteSafetyOptionsAreRefused( string first, string second ) =>
        Assert.Throws<ArgumentException>( ( ) => new CommandArguments( second.Length == 0 ? [first] : [first, second], ["--root"], ["--flag"] ) );
}
