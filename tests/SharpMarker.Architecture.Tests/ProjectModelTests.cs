namespace SharpMarker.Architecture.Tests;

/// <summary>Negative controls: an architecture model that does not compile like the real build must stop the checks.</summary>
public sealed class ProjectModelTests
{
    private static readonly string CoreLibrary = "/reference:" + typeof( object ).Assembly.Location;

    // Each case drops one recorded input the reconstructed models used to omit: generator output, an option or the references.
    [Theory]
    [InlineData( "Platform.Wayland", "/readable-generated/", "CS0246" )]
    [InlineData( "Platform.Wayland", "/unsafe+", "CS0227" )]
    [InlineData( "Interaction", "/reference:", "CS0246" )]
    public void ModelMissingARecordedInputFailsSetupNamingTheProject( string project, string removed, string expected )
    {
        var root = ProjectModel.RepositoryRoot( );
        var arguments = ProjectModel
            .RecordedArguments( root, project )
            .Where( argument => !argument.Contains( removed, StringComparison.Ordinal ) )
            .ToArray( );

        var failure =
            Assert.Throws<InvalidOperationException>( ( ) => ProjectModel.Create( project, ProjectModel.ProjectDirectory( root, project ), arguments ) );

        Assert.StartsWith( project + ": the architecture model has ", failure.Message, StringComparison.Ordinal );
        Assert.Contains( expected, failure.Message, StringComparison.Ordinal );
    }

    [Fact]
    public void BrokenSourceFailsSetupNamingTheProjectAndError( )
    {
        var directory = Directory.CreateTempSubdirectory( "architecture-broken-model-" );
        try
        {
            File.WriteAllText( Path.Combine( directory.FullName, "Probe.cs" ), "class Probe { Missing Value; }" );

            var failure = Assert.Throws<InvalidOperationException>( ( ) =>
                ProjectModel.Create( "Domain", directory.FullName, ["/target:library", "/nostdlib+", "Probe.cs", CoreLibrary] ) );

            Assert.StartsWith( "Domain: the architecture model has ", failure.Message, StringComparison.Ordinal );
            Assert.Contains( "CS0246", failure.Message, StringComparison.Ordinal );
        }
        finally
        {
            directory.Delete( true );
        }
    }

    [Fact]
    public void StaleArgumentsThatMissAHandwrittenSourceFailSetup( )
    {
        var root = Directory.CreateTempSubdirectory( "architecture-stale-model-" );
        try
        {
            var project = Directory.CreateDirectory( Path.Combine( root.FullName, "src", "SharpMarker.Domain" ) );
            var output = Directory.CreateDirectory( Path.Combine( project.FullName, "obj", ProjectModel.Configuration, "net11.0" ) );
            File.WriteAllText( Path.Combine( project.FullName, "Recorded.cs" ), "class Recorded { }" );
            File.WriteAllText( Path.Combine( project.FullName, "Added.cs" ), "class Added { }" );
            File.WriteAllLines( Path.Combine( output.FullName, "SharpMarker.Domain.CompilerArguments.rsp" ),
                ["/target:library", "/nostdlib+", "Recorded.cs", CoreLibrary] );

            var failure = Assert.Throws<InvalidOperationException>( ( ) => ProjectModel.LoadUncached( root.FullName, "Domain" ) );

            Assert.Contains( "stale", failure.Message, StringComparison.Ordinal );
            Assert.Contains( "Added.cs", failure.Message, StringComparison.Ordinal );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void LoadCachesCompilationsAndLoadUncachedCreatesAFreshInstance( )
    {
        var root = ProjectModel.RepositoryRoot( );
        var first = ProjectModel.Load( root, "Domain" );
        var second = ProjectModel.Load( root, "Domain" );
        var fresh = ProjectModel.LoadUncached( root, "Domain" );

        Assert.Same( first, second );
        Assert.NotSame( first, fresh );
    }
}
