using System.Xml.Linq;

// Checks one test lane's TRX results: every test assembly the lane expects ran at least one test, and no assembly the lane leaves out
// ran any. A filter can remove every test of an assembly without failing the run, so a count of zero is the signal this looks for.

if ( args is not [var folder, var expectedList, var excludedList] )
{
    Console.Error.WriteLine( "Usage: dotnet run --file tools/CheckLaneResults.cs -- RESULTS_FOLDER EXPECTED EXCLUDED" );
    Console.Error.WriteLine( "EXPECTED and EXCLUDED are comma-separated test assembly names without .dll." );

    return 2;
}

var ran = TestsRanPerAssembly( folder );
foreach ( var (assembly, count) in ran.OrderBy( pair => pair.Key, StringComparer.OrdinalIgnoreCase ) )
{
    Console.WriteLine( $"{assembly}: {count} tests ran" );
}

var problems = new List<string>( );
foreach ( var assembly in Names( expectedList ) )
{
    if ( ran.GetValueOrDefault( assembly ) == 0 )
    {
        problems.Add( $"{assembly} ran no tests on this lane." );
    }
}

foreach ( var assembly in Names( excludedList ) )
{
    if ( ran.GetValueOrDefault( assembly ) is var count and > 0 )
    {
        problems.Add( $"{assembly} ran {count} tests, but this lane leaves it out." );
    }
}

foreach ( var problem in problems )
{
    Console.Error.WriteLine( problem );
}

return problems.Count == 0 ? 0 : 1;

static string[] Names( string list ) => list.Split( ',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries );

// A test counts when it passed or failed; one the filter or a skip kept from running does not.
static Dictionary<string, int> TestsRanPerAssembly( string folder )
{
    var ran = new Dictionary<string, int>( StringComparer.OrdinalIgnoreCase );
    foreach ( var path in Directory.EnumerateFiles( folder, "*.trx", SearchOption.AllDirectories ) )
    {
        var document = XDocument.Load( path );
        var assemblies = AssemblyOfEachTest( document );
        foreach ( var result in document.Descendants( Trx.Namespace + "UnitTestResult" ) )
        {
            if ( AssemblyThatRan( result, assemblies ) is { } assembly )
            {
                ran[assembly] = ran.GetValueOrDefault( assembly ) + 1;
            }
        }
    }

    return ran;
}

static string? AssemblyThatRan( XElement result, Dictionary<string, string> assemblies )
{
    if ( result.Attribute( "outcome" )?.Value is not ("Passed" or "Failed") )
    {
        return null;
    }

    return assemblies.GetValueOrDefault( result.Attribute( "testId" )?.Value ?? "" );
}

static Dictionary<string, string> AssemblyOfEachTest( XDocument document )
{
    var assemblies = new Dictionary<string, string>( StringComparer.Ordinal );
    foreach ( var test in document.Descendants( Trx.Namespace + "UnitTest" ) )
    {
        var id = test.Attribute( "id" )?.Value;
        var storage = test.Attribute( "storage" )?.Value;
        if ( id is not null && storage is not null )
        {
            assemblies[id] = Path.GetFileNameWithoutExtension( storage.Replace( '\\', '/' ) );
        }
    }

    return assemblies;
}

file static class Trx
{
    internal static readonly XNamespace Namespace = "http://microsoft.com/schemas/VisualStudio/TeamTest/2010";
}
