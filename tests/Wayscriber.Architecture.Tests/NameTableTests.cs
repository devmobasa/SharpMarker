namespace Wayscriber.Architecture.Tests;

/// <summary>
/// A constant string value is declared in the <c>Names</c> tables of one production project, unless <see cref="NameTableRules.Repeated"/>
/// says why several declare it. Real copies of one meaning keep one declaration in the lowest project their users may reference.
/// </summary>
public sealed class NameTableTests
{
    private static readonly Lazy<NameTableRules.Declaration[]> Production = new( LoadProduction );

    [Fact]
    public void EachNamesValueIsDeclaredInOneProjectUnlessListed( )
    {
        var unlisted = NameTableRules.Unlisted( Production.Value );
        const string advice = "Each string constant in a Names/ folder must have one owner in the lowest shared project. " +
                              "Reference the shared constant from the lower project, or add a justified entry to NameTableRules.Repeated in " +
                              "tests/Wayscriber.Architecture.Tests/NameTableRules.Repeated.cs and rebuild Wayscriber.slnx -c Release.";

        Assert.True( unlisted.Count == 0, string.Join( Environment.NewLine, unlisted.Append( advice ) ) );
    }

    // The list names only values still repeated, so an entry goes once its copies are merged or a project stops declaring it.
    [Fact]
    public void EveryListedValueIsStillDeclaredInTheProjectsItNames( )
    {
        var stale = NameTableRules.Stale( Production.Value );
        const string advice = "Update or remove these stale entries in NameTableRules.Repeated " +
                              "(tests/Wayscriber.Architecture.Tests/NameTableRules.Repeated.cs) and re-run Wayscriber.Architecture.Tests.";

        Assert.True( stale.Count == 0, string.Join( Environment.NewLine, stale.Append( advice ) ) );
    }

    [Fact]
    public void AValueThatTwoProjectsNamesTablesDeclareIsReported( )
    {
        var config = Declare( "Config", "src/Wayscriber.Config/Names/PathNames.cs", "static class PathNames { public const string Owner = \".own\"; }" );
        var services = Declare( "Services", "src/Wayscriber.Services/Names/StorageNames.cs",
            "static class StorageNames { const string Marker = \".o\" + \"wn\"; }" );

        Assert.Equal( ["\".own\": Config PathNames.Owner, Services StorageNames.Marker"], NameTableRules.Unlisted( [.. config, .. services] ) );
    }

    [Fact]
    public void AnAliasAndAConstantOutsideNamesDeclareNoValue( )
    {
        var aliased = Declare( "App", "src/Wayscriber.App/Names/CliOptions.cs",
            "namespace C { static class CommandLineNames { public const string Toggle = \"--toggle\"; } } " +
            "static class CliOptions { const string Toggle = C.CommandLineNames.Toggle; const string Local = Toggle; }" );

        var elsewhere = Declare( "Services", "src/Wayscriber.Services/Persistence/Store.cs", "static class Store { const string Toggle = \"--toggle\"; }" );

        Assert.Equal( ["CommandLineNames.Toggle"], aliased.Select( declaration => declaration.Name ) );
        Assert.Empty( elsewhere );
    }

    [Fact]
    public void AListedValueIsAcceptedOnlyInTheProjectsItsEntryNames( )
    {
        var entry = NameTableRules.Repeated[0];
        var listed = entry.Projects
            .Select( project => new NameTableRules.Declaration( entry.Value, project, "Names.Value" ) )
            .ToArray( );

        NameTableRules.Declaration[] another = [.. listed, new( entry.Value, "Elsewhere", "Names.Value" )];

        Assert.Empty( NameTableRules.Unlisted( listed ) );
        Assert.Single( NameTableRules.Unlisted( another ) );
    }

    private static NameTableRules.Declaration[] Declare( string project, string path, string source )
    {
        var (compilation, tree) = ArchitectureRuleTests.Compile( source, path );

        return NameTableRules
            .Declarations( project, compilation, tree )
            .ToArray( );
    }

    private static NameTableRules.Declaration[] LoadProduction( )
    {
        var root = ProjectModel.RepositoryRoot( );

        return ArchitectureRules.AllowedReferences.Keys
            .SelectMany( project => Declarations( root, project ) )
            .ToArray( );
    }

    private static IEnumerable<NameTableRules.Declaration> Declarations( string root, string project )
    {
        var directory = ProjectModel.ProjectDirectory( root, project );
        var compilation = ProjectModel.Load( root, project );

        return compilation
            .SyntaxTrees.Where( tree => ProjectModel.IsHandwritten( directory, tree.FilePath ) )
            .SelectMany( tree => NameTableRules.Declarations( project, compilation, tree ) );
    }
}
