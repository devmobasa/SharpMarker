using System.Collections.Immutable;
using System.Reflection;
using System.Text.Json;

namespace SharpMarker.Config.Tests;

/// <summary>
/// Normalizing keeps every section an edit left alone as the same instance, so what Settings derived from a section still holds, and the
/// records compared by value compare their lists by content, so the same settings read twice are equal.
/// </summary>
public sealed class SectionIdentityTests
{
    [Fact]
    public void NormalizingAnEditKeepsEverySectionItLeftAloneAsTheSameInstance( )
    {
        var config = Populated( );

        var edited = (config with { Capture = config.Capture with { Format = "jpg" } }).Normalize( );

        Assert.Equal( "jpg", edited.Capture.Format );
        foreach ( var section in Sections( ).Where( section => section.Name != nameof( AppConfig.Capture ) ) )
        {
            Assert.True( ReferenceEquals( section.GetValue( config ), section.GetValue( edited ) ), section.Name );
        }

        Assert.True( config.KeybindingOrder == edited.KeybindingOrder );
    }

    [Fact]
    public void NormalizingAgainChangesNoSection( )
    {
        var config = Populated( );

        var again = config.Normalize( );

        foreach ( var section in Sections( ) )
        {
            Assert.True( ReferenceEquals( section.GetValue( config ), section.GetValue( again ) ), section.Name );
        }
    }

    [Fact]
    public void TheSameSettingsReadTwiceAreEqualThoughTheirListsAreNot( )
    {
        var first = Read( Populated( ) );
        var second = Read( Populated( ) );

        Assert.False( first.Toolbar.HiddenItems == second.Toolbar.HiddenItems );
        Assert.Equal( first.Toolbar, second.Toolbar );
        Assert.Equal( first.Toolbar.GetHashCode( ), second.Toolbar.GetHashCode( ) );
        Assert.Equal( first.Toolbar.LayoutOverrides!.Simple, second.Toolbar.LayoutOverrides!.Simple );
        Assert.Equal( first.Overlay.Monitors, second.Overlay.Monitors );
        Assert.Equal( first.Overlay.Monitors.GetHashCode( ), second.Overlay.Monitors.GetHashCode( ) );
    }

    [Theory]
    [InlineData( typeof( MonitorsConfig ) )]
    [InlineData( typeof( ToolbarConfig ) )]
    [InlineData( typeof( ToolbarLayoutOverride ) )]
    public void EverySettingOfARecordComparedByValueTakesPartInItsEquality( Type type )
    {
        var original = Activator.CreateInstance( type )!;
        foreach ( var property in type
                     .GetProperties( BindingFlags.Public | BindingFlags.Instance )
                     .Where( property => property.CanWrite ) )
        {
            var changed = Clone( original );
            property.SetValue( changed, Other( property.PropertyType, property.GetValue( original ) ) );

            Assert.False( original.Equals( changed ), type.Name + "." + property.Name );
        }
    }

    [Fact]
    public void ReconfiguringWithTheSameToolbarReadAgainNeedsNoSave( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-section-identity-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var authored = Read( Populated( ) ).Toolbar with { RememberState = false };
            var store = new UiPreferencesStore( paths, authored );
            store.Load( );
            store.Reconfigure( new AppConfig { Toolbar = authored } );

            var again = store.Reconfigure( new AppConfig { Toolbar = Read( Populated( ) ).Toolbar with { RememberState = false } } );

            Assert.False( again.NeedsSave );
        }
        finally
        {
            root.Delete( true );
        }
    }

    /// <summary>
    /// A list never set is not an empty list, though both hold no items: normalizing makes it empty, the section it is in is the normalized
    /// one rather than the original kept as equal, and the configuration saves with the list written empty.
    /// </summary>
    [Theory]
    [InlineData( UnsetList.HiddenItems )]
    [InlineData( UnsetList.ItemOrder )]
    [InlineData( UnsetList.Roles )]
    [InlineData( UnsetList.LayoutHiddenItems )]
    public void AListNeverSetIsNormalizedToAnEmptyListThatSaves( UnsetList list )
    {
        var config = list switch
        {
            UnsetList.HiddenItems => new AppConfig { Toolbar = new( ) { HiddenItems = default } },
            UnsetList.ItemOrder => new AppConfig { Toolbar = new( ) { ItemOrder = default } },
            UnsetList.LayoutHiddenItems => new AppConfig
            {
                Toolbar = new( ) { LayoutOverrides = new( ) { Simple = new( ) { HiddenItems = default( ImmutableArray<string> ) } } }
            },
            _ => new AppConfig { Overlay = new( ) { Monitors = new( ) { Roles = default } } }
        };

        var normalized = config.Normalize( );

        Assert.Equal( 0, ListOf( normalized, list ) );
        var root = Directory.CreateTempSubdirectory( "sm-section-identity-" );
        try
        {
            var store = new ConfigurationStore( new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName ) );
            Assert.True( store.Save( config ).Success );
            Assert.Equal( 0, ListOf( store.Load( ).Config, list ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    public enum UnsetList
    {
        HiddenItems,
        ItemOrder,
        Roles,
        LayoutHiddenItems
    }

    /// <summary>How many items the list holds; reading the length of a list never set throws, as writing it does.</summary>
    private static int ListOf( AppConfig config, UnsetList list ) => list switch
    {
        UnsetList.HiddenItems => config.Toolbar.HiddenItems.Length,
        UnsetList.ItemOrder => config.Toolbar.ItemOrder.Length,
        UnsetList.LayoutHiddenItems => config.Toolbar.LayoutOverrides!.Simple!.HiddenItems!.Value.Length,
        _ => config.Overlay.Monitors.Roles.Length
    };

    /// <summary>A configuration with something in every list a section normalizes, normalized as a loaded file is.</summary>
    private static AppConfig Populated( ) => new AppConfig
    {
        Toolbar = new( )
        {
            HiddenItems = ["pen"],
            ItemOrder = ["pen", "eraser"],
            LayoutOverrides = new( ) { Simple = new( ) { HiddenItems = ["text"] } }
        },
        Overlay = new( ) { Monitors = new( ) { Roles = [new( ) { Name = "left", Output = "DP-1" }] } },
        Boards = new( ) { Templates = [new( ) { Id = "kanban", Name = "Kanban" }] },
        RenderProfiles = new( ) { Profiles = [new( ) { Id = "ocean", Name = "Ocean", Mappings = [new( ) { From = "#FF0000", To = "#0000FF" }] }] },
        Drawing = new( ) { FontCycle = ["Sans", "Serif"] },
        Keybindings = ImmutableDictionary<CommandId, ImmutableArray<string>>.Empty.Add( new CommandId( CommandIds.ToolPen ), ["Ctrl+9"] )
    }.Normalize( );

    private static AppConfig Read( AppConfig config ) =>
        JsonSerializer.Deserialize( JsonSerializer.Serialize( config, ConfigJson.Default.AppConfig ), ConfigJson.Default.AppConfig )!.Normalize( );

    /// <summary>The configuration's sections: every property it writes but its schema version.</summary>
    private static IEnumerable<PropertyInfo> Sections( ) => typeof( AppConfig )
        .GetProperties( BindingFlags.Public | BindingFlags.Instance )
        .Where( property => property.Name is not (nameof( AppConfig.SchemaVersion ) or nameof( AppConfig.KeybindingOrder )) );

    private static object Clone( object record ) => record
        .GetType( )
        .GetMethod( "<Clone>$" )!
        .Invoke( record, null )!;

    /// <summary>A value of the property's type that differs from <paramref name="value"/>; a new kind of setting needs a case here.</summary>
    private static object? Other( Type type, object? value )
    {
        if ( type.IsEnum )
        {
            return Enum
                .GetValues( type )
                .Cast<object>( )
                .First( candidate => !candidate.Equals( value ) );
        }

        return type switch
        {
            _ when type == typeof( bool ) => !( bool ) value!,
            _ when type == typeof( bool? ) => value is not true,
            _ when type == typeof( float ) => ( float ) value! + 1,
            _ when type == typeof( string ) => value + "x",
            _ when type == typeof( ImmutableArray<string> ) => (( ImmutableArray<string> ) value!).Add( "x" ),
            _ when type == typeof( ImmutableArray<string>? ) => ImmutableArray.Create( "x" ),
            _ when type == typeof( ImmutableArray<MonitorRole> ) => ImmutableArray.Create( new MonitorRole { Name = "x", Output = "DP-9" } ),
            _ when type == typeof( ToolbarLayoutOverrides ) => new ToolbarLayoutOverrides { Simple = new( ) { Presets = true } },
            _ => throw new InvalidOperationException( "Give the test a different value of " + type )
        };
    }
}
