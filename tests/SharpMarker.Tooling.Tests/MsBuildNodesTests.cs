using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

/// <summary>Builds the tooling starts stay in one MSBuild process only inside a nested PID namespace, such as a sandbox's.</summary>
public sealed class MsBuildNodesTests
{
    [Theory]
    [InlineData( "pid:[4026531836]", false )]
    [InlineData( "pid:[4026534162]", true )]
    [InlineData( null, false )]
    public void OnlyANestedPidNamespaceLimitsTheBuildToOneProcess( string? link, bool nested ) => Assert.Equal( nested, MsBuildNodes.IsNested( link ) );

    [Fact]
    public void ThisProcessGetsTheLimitExactlyWhenItRunsInANestedPidNamespace( )
    {
        var link = new FileInfo( "/proc/self/ns/pid" ).LinkTarget;

        string[] expected = MsBuildNodes.IsNested( link ) ? ["-m:1"] : [];

        Assert.Equal( expected, MsBuildNodes.Arguments );
    }
}
