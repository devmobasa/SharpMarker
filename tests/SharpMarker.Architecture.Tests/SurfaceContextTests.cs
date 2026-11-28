using System.Reflection;
using SharpMarker.Domain;

namespace SharpMarker.Architecture.Tests;

/// <summary>
/// A surface reaches the runtime through its context, and a context gives it only what it uses: small interfaces, one per need, which a
/// surface's constructor lists. A context class a surface still takes whole is a baseline whose size may only fall; a class that meets the
/// limit leaves the baseline. No context interface hands out the application state or the runtime, as no surface may store them.
/// </summary>
public sealed class SurfaceContextTests
{
    private const int MemberLimit = 20;

    private const BindingFlags Declared =
        BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    /// <summary>Only the public widget engine constructor retains a whole context for the ownership fixture and public engine callers.</summary>
    private static readonly Dictionary<string, int> Baseline = new( StringComparer.Ordinal )
    {
        ["WidgetContext"] = 89
    };

    private static readonly Assembly Interaction = typeof( InteractionController ).Assembly;

    [Fact]
    public void SurfaceContextInterfacesDeclareAtMostTwentyMembers( )
    {
        var wide = ContextInterfaces( )
            .Where( type => MemberCount( type ) > Allowed( type ) )
            .Select( type => $"{type.Name}: {MemberCount( type )}" )
            .ToArray( );

        Assert.True( wide.Length == 0, string.Join( Environment.NewLine, wide ) );
    }

    [Fact]
    public void ContextClassesASurfaceTakesWholeOnlyShrink( )
    {
        var wide = ContextClassesTakenWhole( )
            .Where( type => MemberCount( type ) > Allowed( type ) )
            .Select( type => $"{type.Name}: {MemberCount( type )}" )
            .ToArray( );

        Assert.True( wide.Length == 0, string.Join( Environment.NewLine, wide ) );
    }

    [Fact]
    public void TheBaselineNamesOnlyContextsStillOverTheLimit( )
    {
        var taken = ContextClassesTakenWhole( )
            .ToDictionary( type => type.Name, MemberCount, StringComparer.Ordinal );

        var stale = Baseline
            .Where( entry => !taken.TryGetValue( entry.Key, out var count ) || count <= MemberLimit || count < entry.Value )
            .Select( entry => taken.TryGetValue( entry.Key, out var count ) ? $"{entry.Key}: {count}, baseline {entry.Value}" : entry.Key )
            .ToArray( );

        Assert.True( stale.Length == 0, string.Join( Environment.NewLine, stale ) );
    }

    [Fact]
    public void NoContextInterfaceHandsOutTheStateOrTheRuntime( )
    {
        var forbidden = new[]
        {
            typeof( AppState ), typeof( InteractionController ), Interaction.GetType( "SharpMarker.Interaction.Runtime.Host.InteractionRuntime" )!
        };

        var leaks = ContextInterfaces( )
            .SelectMany( type => type.GetMembers( Declared ) )
            .Where( member => MemberTypes( member ).Any( forbidden.Contains ) )
            .Select( member => $"{member.DeclaringType!.Name}.{member.Name}" )
            .ToArray( );

        Assert.True( leaks.Length == 0, string.Join( Environment.NewLine, leaks ) );
    }

    [Fact]
    public void AMemberCountTakesPropertiesMethodsAndEventsButNotTheirAccessors( )
    {
        Assert.Equal( 3, MemberCount( typeof( IProbe ) ) );
        Assert.Equal( 2, MemberCount( typeof( Probe ) ) );
    }

    [Fact]
    public void CanvasGesturesTakeAndStoreOnlyContextInterfaces( )
    {
        var gestures = Interaction
            .GetTypes( )
            .Where( type => type.IsClass && typeof( IEditSession ).IsAssignableFrom( type ) )
            .ToArray( );

        Assert.NotEmpty( gestures );
        Assert.Empty( gestures.SelectMany( WholeContextNeeds ) );
    }

    [Fact]
    public void OnlyThePublicWidgetEngineConstructorTakesTheWholeWidgetContext( )
    {
        var widgets = Interaction
            .GetTypes( )
            .Where( type => typeof( WidgetSurface ).IsAssignableFrom( type ) )
            .ToArray( );

        var constructors = widgets
            .SelectMany( type => type.GetConstructors( BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic ) )
            .Where( constructor => constructor.GetParameters( ).Any( parameter => parameter.ParameterType == typeof( WidgetContext ) ) );

        var allowed = Assert.Single( constructors );
        Assert.Equal( typeof( WidgetSurface ), allowed.DeclaringType );
        Assert.True( allowed.IsPublic );
        Assert.Empty( widgets.SelectMany( WholeContextFields ) );
    }

    private static IEnumerable<string> WholeContextNeeds( Type type )
    {
        var parameters = type
            .GetConstructors( BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic )
            .SelectMany( constructor => constructor.GetParameters( ) )
            .Where( parameter => IsContextClass( parameter.ParameterType ) )
            .Select( parameter => $"{type.Name}: {parameter.Name} ({parameter.ParameterType.Name})" );

        return parameters.Concat( WholeContextFields( type ) );
    }

    private static IEnumerable<string> WholeContextFields( Type type )
    {
        for ( var current = type; current is not null && current.Assembly == Interaction; current = current.BaseType )
        {
            foreach ( var field in current.GetFields( Declared ) )
            {
                if ( IsContextClass( field.FieldType ) )
                {
                    yield return $"{current.Name}.{field.Name}: {field.FieldType.Name}";
                }
            }
        }
    }

    private static int Allowed( Type type ) => Baseline.GetValueOrDefault( type.Name, MemberLimit );

    /// <summary>The interfaces a surface takes and every interface a surface context implements, the needs these list included.</summary>
    private static IEnumerable<Type> ContextInterfaces( ) => SurfaceParameters( )
        .Concat( Interaction.GetTypes( ).Where( IsContextClass ) )
        .SelectMany( InterfacesOf )
        .Where( type => type.Assembly == Interaction )
        .Distinct( );

    private static Type[] InterfacesOf( Type type ) => type.IsInterface ? [type, .. type.GetInterfaces( )] : type.GetInterfaces( );

    private static IEnumerable<Type> ContextClassesTakenWhole( ) => SurfaceParameters( )
        .Where( IsContextClass )
        .Distinct( );

    private static IEnumerable<Type> SurfaceParameters( ) => Interaction
        .GetTypes( )
        .Where( type => typeof( ISurface ).IsAssignableFrom( type ) && !type.IsInterface )
        .SelectMany( type => type.GetConstructors( BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic ) )
        .SelectMany( constructor => constructor.GetParameters( ) )
        .Select( parameter => parameter.ParameterType )
        .Where( type => type.Assembly == Interaction && type.Name.EndsWith( "Context", StringComparison.Ordinal ) );

    private static bool IsContextClass( Type type ) =>
        type is { IsClass: true, IsNested: false } && type.Assembly == Interaction && type.Name.EndsWith( "Context", StringComparison.Ordinal );

    /// <summary>
    /// What a type offers a holder: an interface's own properties, methods and events, or a class's members that are not private, the
    /// members of a base class from the same assembly included. Accessors, constructors and compiler-made members do not count.
    /// </summary>
    private static int MemberCount( Type type )
    {
        var count = 0;
        for ( var current = type; current is not null && current.Assembly == type.Assembly; current = current.BaseType )
        {
            count += current
                .GetMembers( Declared )
                .Count( member => Counts( member, type.IsInterface ) );

            if ( type.IsInterface )
            {
                break;
            }
        }

        return count;
    }

    private static bool Counts( MemberInfo member, bool contract )
    {
        if ( member.Name.Contains( '<' ) || member.IsDefined( typeof( System.Runtime.CompilerServices.CompilerGeneratedAttribute ) ) )
        {
            return false;
        }

        return member switch
        {
            MethodInfo { IsSpecialName: true } => false,
            MethodInfo method => contract || !method.IsPrivate,
            PropertyInfo property => contract || property.GetAccessors( nonPublic: true ).Any( accessor => !accessor.IsPrivate ),
            EventInfo => true,
            FieldInfo field => !contract && !field.IsPrivate,
            _ => false
        };
    }

    private static IEnumerable<Type> MemberTypes( MemberInfo member ) => member switch
    {
        PropertyInfo property => [property.PropertyType],
        MethodInfo method => [method.ReturnType, .. method.GetParameters( ).Select( parameter => parameter.ParameterType )],
        EventInfo @event => [@event.EventHandlerType!],
        _ => []
    };

    private interface IProbe
    {
        int Value { get; set; }

        void Run( );

        event Action Changed;
    }

    private sealed class Probe
    {
        private int _hidden;

        internal int Value => _hidden;

        internal void Run( ) => Step( );

        private void Step( ) => _hidden++;
    }
}
