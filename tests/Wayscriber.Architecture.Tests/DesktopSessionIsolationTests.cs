using System.Collections.Concurrent;
using System.Xml.Linq;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Wayscriber.Architecture.Tests;

public sealed class DesktopSessionIsolationTests
{
    [Fact]
    public void EveryTestAssemblyStartsWithADeadSessionBus( ) =>
        Assert.Equal( "unix:path=/nonexistent/wayscriber-test-session-bus", Environment.GetEnvironmentVariable( "DBUS_SESSION_BUS_ADDRESS" ) );

    [Fact]
    public void TestStartupDisconnectsInheritedCompositorAddresses( )
    {
        Assert.Equal( "/nonexistent/wayscriber-test-wayland", Environment.GetEnvironmentVariable( "WAYLAND_DISPLAY" ) );
        Assert.Equal( "/nonexistent/wayscriber-test-runtime", Environment.GetEnvironmentVariable( "XDG_RUNTIME_DIR" ) );
        Assert.Null( Environment.GetEnvironmentVariable( "WAYLAND_SOCKET" ) );
        Assert.Null( Environment.GetEnvironmentVariable( "DISPLAY" ) );
        Assert.Null( Environment.GetEnvironmentVariable( "HYPRLAND_INSTANCE_SIGNATURE" ) );
        Assert.Null( Environment.GetEnvironmentVariable( "SWAYSOCK" ) );
    }

    [Fact]
    public void EveryTestProjectCompilesItsOwnStartupGuard( )
    {
        var root = ProjectModel.RepositoryRoot( );
        var guard = Path.Combine( root, "tests", "Wayscriber.TestSupport", "DesktopSessionIsolation.cs" );
        var solution = XDocument.Load( Path.Combine( root, ProjectModel.SolutionFile ) );
        foreach ( var project in solution.Descendants( "Project" ) )
        {
            var path = Path.Combine( root, ( string ) project.Attribute( "Path" )! );
            if ( !IsTestProject( path ) )
            {
                continue;
            }

            var arguments = Path.Combine( Path.GetDirectoryName( path )!, "obj", ProjectModel.Configuration, TargetFramework( root, path ),
                Path.GetFileNameWithoutExtension( path ) + ".CompilerArguments.rsp" );
            Assert.Contains( guard, File.ReadAllText( arguments ), StringComparison.Ordinal );
        }

        var library = Path.Combine( root, "tests", "Wayscriber.TestSupport", "Wayscriber.TestSupport.csproj" );
        var libraryArguments = Path.Combine( root, "tests", "Wayscriber.TestSupport", "obj", ProjectModel.Configuration, TargetFramework( root, library ),
            "Wayscriber.TestSupport.CompilerArguments.rsp" );
        Assert.DoesNotContain( guard, File.ReadAllText( libraryArguments ), StringComparison.Ordinal );
    }

    /// <summary>The project's own target framework, such as the Windows tests' Windows SDK target, or the repository default.</summary>
    private static string TargetFramework( string root, string project ) =>
        DeclaredFramework( project ) ?? DeclaredFramework( Path.Combine( root, "Directory.Build.props" ) )!;

    private static string? DeclaredFramework( string file ) =>
        XDocument.Load( file ).Descendants( "TargetFramework" ).Select( element => element.Value ).SingleOrDefault( );

    [Fact]
    public void TestsNeverConstructToolsFromTheOwnersProcess( )
    {
        var root = ProjectModel.RepositoryRoot( );
        var files = Directory
            .EnumerateFiles( Path.Combine( root, "tests" ), "*.cs", SearchOption.AllDirectories )
            .Where( file => !IsBuildOutput( file ) )
            .ToArray( );

        var cancellation = TestContext.Current.CancellationToken;
        var unsafeCalls = new ConcurrentBag<string>( );
        Parallel.ForEach( files, file =>
        {
            var tree = CSharpSyntaxTree.ParseText( File.ReadAllText( file ), cancellationToken: cancellation );
            foreach ( var call in Invocations( tree, cancellation ) )
            {
                if ( call.Expression is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "ForThisProcess" } member &&
                     member.Expression.ToString( ).EndsWith( "DesktopTools", StringComparison.Ordinal ) )
                {
                    unsafeCalls.Add( Path.GetRelativePath( root, file ) );
                }
            }
        } );

        Assert.Empty( unsafeCalls.Order( StringComparer.Ordinal ) );
    }

    private static bool IsTestProject( string path ) => XDocument
        .Load( path )
        .Descendants( "IsTestProject" )
        .SingleOrDefault( )?.Value == "true";

    private static bool IsBuildOutput( string path ) => path
        .Split( Path.DirectorySeparatorChar )
        .Any( part => part is "obj" or "bin" );

    private static IEnumerable<InvocationExpressionSyntax> Invocations( Microsoft.CodeAnalysis.SyntaxTree tree, CancellationToken cancellation ) => tree
        .GetRoot( cancellation )
        .DescendantNodes( )
        .OfType<InvocationExpressionSyntax>( );
}
