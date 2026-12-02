namespace SharpMarker.Tooling.Tests;

public sealed class DotnetHostTests : IDisposable
{
    private readonly Workspace _work = new( );

    private string Host( string folder ) => _work.Write( folder + "/dotnet", "#!/bin/sh\n" );

    private static string? Read( Dictionary<string, string> values, string name ) => values.GetValueOrDefault( name );

    [Fact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public void AnExplicitDotnetVariableWinsAndIsResolvedToAnAbsolutePath( )
    {
        var pinned = Host( "pinned" );
        var other = Host( "other" );
        var values = new Dictionary<string, string> { ["DOTNET"] = pinned, ["DOTNET_HOST_PATH"] = other, ["PATH"] = Path.GetDirectoryName( other )! };

        Assert.Equal( pinned, ToolProcess.ResolveDotnet( name => Read( values, name ), null ) );

        values["DOTNET"] = "dotnet";
        values["PATH"] = Path.GetDirectoryName( pinned )!;
        Assert.Equal( pinned, ToolProcess.ResolveDotnet( name => Read( values, name ), null ) );
    }

    [Fact]
    public void WithoutDotnetTheTestHostPathIsUsedBeforePath( )
    {
        var testHost = Host( "test-host" );
        var onPath = Host( "on-path" );
        var values = new Dictionary<string, string> { ["DOTNET_HOST_PATH"] = testHost, ["PATH"] = Path.GetDirectoryName( onPath )! };

        Assert.Equal( testHost, ToolProcess.ResolveDotnet( name => Read( values, name ), null ) );
    }

    [Fact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public void ARunningDotnetHostOrTheFirstPathEntryGivesAnAbsoluteHostNeverTheBareName( )
    {
        var running = Host( "running" );
        var first = Host( "first" );
        var second = Host( "second" );
        var values = new Dictionary<string, string> { ["PATH"] = Path.GetDirectoryName( first )! + ":" + Path.GetDirectoryName( second )! };

        Assert.Equal( running, ToolProcess.ResolveDotnet( name => Read( values, name ), running ) );
        Assert.Equal( first, ToolProcess.ResolveDotnet( name => Read( values, name ), "/usr/lib/other-app" ) );
    }

    [Fact]
    public void TheResolvedHostForThisTestRunIsAbsolute( ) => Assert.True( Path.IsPathFullyQualified( ToolProcess.Dotnet ), ToolProcess.Dotnet );

    public void Dispose( ) => _work.Dispose( );
}
