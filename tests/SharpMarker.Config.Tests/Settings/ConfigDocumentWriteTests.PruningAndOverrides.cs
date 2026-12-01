using System.Globalization;
using System.Text.Json;
using SharpMarker.Config.Storage;

namespace SharpMarker.Config.Tests;

public sealed partial class ConfigDocumentWriteTests
{
    [Fact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public void RefusingALinkNeverPrunesItsPatternNamedTarget( )
    {
        const string original = "{\"drawing\":{\"fontSize\":20}}";
        Directory.CreateDirectory( Path.GetDirectoryName( Paths.Config )! );
        var target = Paths.Config + ".20000101_000000.bak";
        File.WriteAllText( target, original );
        File.CreateSymbolicLink( Paths.Config, Path.GetFileName( target ) );
        SeedOldBackups( );
        var store = new ConfigurationStore( Paths );
        var loaded = store.Load( );
        var saved = loaded.Config with { Drawing = loaded.Config.Drawing with { FontSize = 32 } };
        Assert.False( store.Save( saved, loaded.Version ).Success );
        Assert.True( File.Exists( target ) );
        Assert.Equal( original, File.ReadAllText( target ) );
        Assert.Equal( Path.GetFileName( target ), new FileInfo( Paths.Config ).LinkTarget );
        Assert.Equal( 5, Backups( ).Count( path => path != target ) );
    }

    [Theory]
    [InlineData( "config.json.bak" )]
    [InlineData( "config.json.x.bak" )]
    [InlineData( "config.json.2026.bak" )]
    public void BackupLookalikesNeverBlockChangingSavesOrLoseTheirBytes( string name )
    {
        var store = Authored( "{\"drawing\":{\"fontSize\":20}}" );
        var lookalike = Path.Combine( Path.GetDirectoryName( Paths.Config )!, name );
        File.WriteAllText( lookalike, "keep" );
        var loaded = store.Load( );
        var saved = loaded.Config with { Drawing = loaded.Config.Drawing with { FontSize = 32 } };
        Assert.True( store.Save( saved, loaded.Version ).Success );
        Assert.Equal( "keep", File.ReadAllText( lookalike ) );
        Assert.Equal( 32, store.Load( ).Config.Drawing.FontSize );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    [Trait( "Category", "WindowsKnownFailure" )]
    public void PatternNamedDirectoriesAndSymlinksAreNeverPruned( bool symbolicLink )
    {
        var store = Authored( "{\"drawing\":{\"fontSize\":20}}" );
        var entry = Paths.Config + ".20000101_000000.bak";
        var target = Path.Combine( _root, "keep.json" );
        File.WriteAllText( target, "keep" );
        if ( symbolicLink )
        {
            File.CreateSymbolicLink( entry, target );
        }
        else
        {
            Directory.CreateDirectory( entry );
        }

        SeedOldBackups( );
        var loaded = store.Load( );
        var saved = loaded.Config with { Drawing = loaded.Config.Drawing with { FontSize = 32 } };
        Assert.True( store.Save( saved, loaded.Version ).Success );
        Assert.Equal( "keep", File.ReadAllText( target ) );
        Assert.Equal( symbolicLink, new FileInfo( entry ).LinkTarget == target );
        Assert.True( symbolicLink ? File.Exists( entry ) : Directory.Exists( entry ) );
        Assert.Equal( 5, Backups( ).Count( path => path != entry ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AFailedPruneSkipsTheFileAndStillPublishes( bool accessDenied )
    {
        var attempted = new List<string>( );
        var durable = FileOperations.Durable;
        var files = durable with
        {
            Delete = path =>
            {
                attempted.Add( path );
                if ( attempted.Count == 1 )
                {
                    if ( accessDenied )
                    {
                        throw new UnauthorizedAccessException( "Prune denied." );
                    }

                    throw new IOException( "Prune failed." );
                }

                durable.Delete( path );
            }
        };
        var store = Authored( "{\"drawing\":{\"fontSize\":20}}", files );
        SeedOldBackups( count: 7 );
        var loaded = store.Load( );
        var saved = loaded.Config with { Drawing = loaded.Config.Drawing with { FontSize = 32 } };
        Assert.True( store.Save( saved, loaded.Version ).Success );
        Assert.Equal( 32, store.Load( ).Config.Drawing.FontSize );
        Assert.Equal( 3, attempted.Count );
        Assert.True( File.Exists( attempted[0] ) );
        Assert.All( attempted.Skip( 1 ), path => Assert.False( File.Exists( path ) ) );
        Assert.True( store.Save( loaded.Config, store.Load( ).Version ).Success );
        Assert.False( File.Exists( attempted[0] ) );
        Assert.Equal( 5, Backups( ).Length );
    }

    [Fact]
    public void AFailedPruneFlushStillPublishesTheConfiguration( )
    {
        var flushes = 0;
        var durable = FileOperations.Durable;
        var files = durable with
        {
            FlushDirectory = path =>
            {
                flushes++;
                if ( flushes == 2 )
                {
                    throw new IOException( "Prune flush failed." );
                }

                durable.FlushDirectory( path );
            }
        };
        var store = Authored( "{\"drawing\":{\"fontSize\":20}}", files );
        SeedOldBackups( );
        var loaded = store.Load( );
        var saved = loaded.Config with { Drawing = loaded.Config.Drawing with { FontSize = 32 } };
        Assert.True( store.Save( saved, loaded.Version ).Success );
        Assert.Equal( 32, store.Load( ).Config.Drawing.FontSize );
        Assert.Equal( 3, flushes );
    }

    [Theory]
    [InlineData( "", "17" )]
    [InlineData( "", "{\"nested\":17}" )]
    [InlineData( ",\"regular\":{\"presets\":false}", "17" )]
    [InlineData( ",\"simple\":false", "17" )]
    [InlineData( "", null )]
    public void ClearingTheLastKnownOverrideKeepsUnknownDescendantsAndTheirComments( string sibling, string? future )
    {
        var children = future is null ? "" : ",\"future\":" + future;
        var original = "{\"toolbar\":{\"layoutOverrides\":{\"simple\":{\"presets\":false /* keep */" + children + "}" + sibling + "}}}";
        var store = Authored( original );
        var loaded = store.Load( );
        var toolbar = loaded.Config.Toolbar.WithOverride( ToolbarLayout.Simple, ToolbarLayoutSetting.Presets, null );
        var saved = loaded.Config with { Toolbar = toolbar };
        Assert.True( store.Save( saved, loaded.Version ).Success );
        var text = File.ReadAllText( Paths.Config );
        Assert.Contains( "/* keep */", text );
        using var document = JsonDocument.Parse( text, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip } );
        var hasOverrides = document.RootElement.GetProperty( "toolbar" ).TryGetProperty( "layoutOverrides", out var overrides );
        Assert.Equal( future is not null, hasOverrides );
        if ( future is not null )
        {
            var simple = overrides.GetProperty( "simple" );
            Assert.Contains( "/* keep */", simple.GetRawText( ) );
            Assert.False( simple.TryGetProperty( "presets", out _ ) );
            Assert.Equal( future, simple.GetProperty( "future" ).GetRawText( ) );
        }

        Assert.Null( store.Load( ).Config.Toolbar.OverrideOf( ToolbarLayout.Simple, ToolbarLayoutSetting.Presets ) );
        Assert.Equal( ConfigurationStore.Format( saved ), ConfigurationStore.Format( store.Load( ).Config ) );
    }

    [Theory]
    [InlineData( "{\"presets\":\"bad\" /* keep */}", false )]
    [InlineData( "{\"presets\":\"bad\",\"future\":17 /* keep */}", true )]
    [InlineData( "{\"presets\":\"bad\",\"future\":17 /* keep */},\"simple\":false", true )]
    public void RepairingOmittedOverridesRemovesOnlyKnownMembers( string authored, bool unknown )
    {
        var store = Authored( "{\"toolbar\":{\"layoutOverrides\":{\"simple\":" + authored + "}}}" );
        var loaded = store.Load( );
        Assert.True( store.SaveSnapshot( loaded ).Success );
        var text = File.ReadAllText( Paths.Config );
        Assert.Contains( "/* keep */", text );
        Assert.DoesNotContain( "\"presets\"", text );
        Assert.Equal( unknown, text.Contains( "\"layoutOverrides\"", StringComparison.Ordinal ) );
        if ( unknown )
        {
            Assert.Contains( "\"future\":17", text );
        }

        Assert.Null( store.Load( ).Config.Toolbar.LayoutOverrides );
    }

    private void SeedOldBackups( int count = 5 )
    {
        for ( var index = count; index > 0; index-- )
        {
            var suffix = index.ToString( CultureInfo.InvariantCulture );
            File.WriteAllText( Paths.Config + ".20010101_000000-" + suffix + ".bak", "backup " + suffix );
        }
    }
}
