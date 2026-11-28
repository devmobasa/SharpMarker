using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using SharpMarker.Domain;

namespace SharpMarker.Architecture.Tests;

public sealed class InteractionOwnershipTests
{
    [Theory]
    [InlineData( "context.Session = session;", "CS0200" )]
    [InlineData( "var surface = new WidgetSurface(controller, \"bad\", new Button(\"b\",\"undo\"), default);", "CS1503" )]
    [InlineData( "var state = context.State;", "CS1061" )]
    public void PanelsCannotAssignSessionsOrReceiveTheController( string statement, string error )
    {
        var references = (( string ) AppContext.GetData( "TRUSTED_PLATFORM_ASSEMBLIES" )!)
            .Split( Path.PathSeparator )
            .Concat( new[]
            {
                typeof( Session ).Assembly.Location, typeof( WidgetContext ).Assembly.Location, typeof( SharpMarker.Config.AppConfig ).Assembly.Location
            } )
            .Distinct( )
            .Select( path => MetadataReference.CreateFromFile( path ) );

        var source = "using SharpMarker.Interaction.Runtime.Host; using SharpMarker.Interaction.Widgets; using SharpMarker.Domain; " +
                     "class Fixture { void Bad(WidgetContext context, InteractionController controller, Session session) { " +
                     statement +
                     " } }";

        var compilation = CSharpCompilation.Create( "OwnershipFixture",
            [CSharpSyntaxTree.ParseText( source, cancellationToken: TestContext.Current.CancellationToken )], references,
            new( OutputKind.DynamicallyLinkedLibrary ) );

        Assert.Contains( compilation.GetDiagnostics( TestContext.Current.CancellationToken ), diagnostic => diagnostic.Id == error );
    }

    [Fact]
    public void DurableSessionHasNoPublicSetterAndSurfacesHaveOnlyCapabilityFields( )
    {
        Assert.Null( typeof( AppState ).GetProperty( nameof( AppState.Session ) )!.SetMethod );
        var forbidden = new[]
        {
            typeof( AppState ), typeof( InteractionController ),
            typeof( InteractionController ).Assembly.GetType( "SharpMarker.Interaction.Runtime.Host.InteractionRuntime" )!
        };

        foreach ( var surface in typeof( ISurface )
                     .Assembly.GetTypes( )
                     .Where( type => typeof( ISurface ).IsAssignableFrom( type ) ) )
        {
            Assert.DoesNotContain( surface.GetFields( System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic ),
                field => forbidden.Contains( field.FieldType ) );
        }
    }
}
