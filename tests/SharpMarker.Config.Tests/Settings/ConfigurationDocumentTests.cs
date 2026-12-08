using System.Globalization;
using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed class ConfigurationDocumentTests
{
    [Fact]
    public void CollisionWarningsNameTheExplicitWinnerAndRespectConfiguredOrder( )
    {
        var config = new AppConfig { Keybindings = new AppConfig( ).Keybindings.Add( new( "scene.new" ), ["Ctrl+Q"] ) };
        Assert.Contains( BindingValidation.Issues( config ), issue => issue.Contains( "New page wins", StringComparison.Ordinal ) );
        config = config with
        {
            Keybindings = config.Keybindings.Add( new( "app.exit" ), ["Ctrl+Q"] ),
            KeybindingOrder = [new( "app.exit" ), new( "scene.new" )]
        };

        Assert.Contains( BindingValidation.Issues( config ), issue => issue.Contains( "Exit overlay wins", StringComparison.Ordinal ) );
    }

    [Fact]
    public void UnorderedCollisionsNameTheSameWinnerInEveryCulture( )
    {
        var config = new AppConfig
        {
            Keybindings = new AppConfig( )
                .Keybindings.Add( new( "zoom.zoom-in" ), ["Ctrl+Alt+Shift+J"] )
                .Add( new( CommandIds.ToolPen ), ["Ctrl+Alt+Shift+J"] )
        };

        var culture = CultureInfo.CurrentCulture;
        try
        {
            // Estonian collation sorts z between s and t, so a culture-sensitive order would let Zoom in win.
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo( "et-EE" );
            var collision = Assert.Single( BindingValidation.Diagnose( config ), issue => issue.Kind == BindingIssueKind.Collision );
            Assert.Equal( new CommandId( "tool.pen" ), collision.Winner );
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Fact]
    public void DiagnosticsTieEachIssueToItsCommandsAndKeepTheIssueText( )
    {
        var config = new AppConfig
        {
            Keybindings = new AppConfig( )
                .Keybindings.Add( new( CommandIds.ToolPen ), ["Ctrl+K", "Ctrl+Nope"] )
                .Add( new( "unknown.command" ), ["Q"] ),
            KeybindingOrder = [new( CommandIds.ToolPen )]
        };

        var issues = BindingValidation.Diagnose( config );

        Assert.Equal( BindingValidation.Issues( config ), issues.Select( BindingValidation.FormatDiagnostic ) );
        var unknown = Assert.Single( issues, issue => issue.Kind == BindingIssueKind.UnknownCommand );
        Assert.Equal( new CommandId( "unknown.command" ), unknown.Command );
        var unsupported = Assert.Single( issues, issue => issue.Kind == BindingIssueKind.UnsupportedBinding );
        Assert.Equal( new CommandId( "tool.pen" ), unsupported.Command );
        Assert.Equal( "Ctrl+Nope", unsupported.Binding );
        Assert.Equal( "Pen tool: unsupported binding 'Ctrl+Nope'", BindingValidation.FormatDiagnostic( unsupported ) );
        var collision = Assert.Single( issues, issue => issue.Kind == BindingIssueKind.Collision );
        Assert.Equal( new CommandId( "input.open-command-palette" ), collision.Command );
        Assert.Equal( new CommandId( "tool.pen" ), collision.Winner );
        Assert.Equal( "Ctrl+K: Open command palette… conflicts with Pen tool; Pen tool wins (explicit binding)",
            BindingValidation.FormatDiagnostic( collision ) );
        Assert.DoesNotContain( BindingValidation.Diagnose( config, includeCollisions: false ), issue => issue.Kind == BindingIssueKind.Collision );
    }

    [Fact]
    public async Task ANewerSchemaCannotOfferOrPerformFileReplacement( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-future-schema-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            Directory.CreateDirectory( Path.GetDirectoryName( paths.Config )! );
            const string future = "{\"schemaVersion\":999}";
            await File.WriteAllTextAsync( paths.Config, future, TestContext.Current.CancellationToken );
            var document = new ConfigurationDocument( new( paths ) );
            await document.LoadAsync( );
            Assert.False( document.BrokenFile );
            Assert.False( await document.SaveAsync( replaceBrokenFile: true, overwrite: true ) );
            Assert.Equal( future, await File.ReadAllTextAsync( paths.Config, TestContext.Current.CancellationToken ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public async Task EditsPublishToTheSelectedMissingPathAndAStaleEditorCannotOverwriteThem( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-next-editor-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var selected = Path.Combine( root.FullName, "selected.json" );
            var first = new ConfigurationDocument( new( paths, selected ) );
            var stale = new ConfigurationDocument( new( paths, selected ) );
            await first.LoadAsync( );
            await stale.LoadAsync( );
            first.Update( config => config with { Drawing = config.Drawing with { DefaultThickness = 12 } } );
            Assert.True( first.Dirty );
            Assert.True( await first.SaveAsync( ) );
            Assert.False( first.Dirty );
            stale.Update( config => config with { Drawing = config.Drawing with { DefaultThickness = 18 } } );
            Assert.False( await stale.SaveAsync( ) );
            Assert.True( stale.Dirty );
            Assert.Contains( "Conflict", DocumentDiagnostics.FormatInvariant( stale.StatusInfo ) );
            Assert.Equal( 12, new ConfigurationStore( paths, selected ).Load( )
                .Config.Drawing.DefaultThickness );

            Assert.False( File.Exists( paths.Config ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public async Task ResolvedBindingCollisionsAreWarningsAndDirtyReloadRequiresAnExplicitDiscard( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-next-editor-bindings-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var document = new ConfigurationDocument( new( paths ) );
            await document.LoadAsync( );
            document.Update( config => config with { Keybindings = config.Keybindings.Add( new( "scene.new" ), ["Ctrl+Q"] ) } );
            Assert.Contains( document.BindingIssues, issue => issue.Kind == BindingIssueKind.Collision );
            Assert.True( await document.SaveAsync( ) );
            document.Update( config => config with { Keybindings = config.Keybindings.Remove( new( "scene.new" ) ) } );
            Assert.False( await document.ReloadAsync( ) );
            Assert.True( document.Dirty );
            Assert.True( await document.ReloadAsync( discard: true ) );
            Assert.False( document.Dirty );
            Assert.Contains( new CommandId( "scene.new" ), document.Config.Keybindings.Keys );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public async Task ASaveSnapshotRetainsEditsMadeWhileItsFileWriteIsInFlight( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-next-editor-snapshot-" );
        using var entered = new ManualResetEventSlim( );
        using var release = new ManualResetEventSlim( );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var durable = SharpMarker.Config.Storage.FileOperations.Durable;
            var writes = 0;
            var files = durable with
            {
                WriteNewFile = ( path, write ) =>
                {
                    if ( Interlocked.Increment( ref writes ) == 1 )
                    {
                        entered.Set( );
                        Assert.True( release.Wait( TimeSpan.FromSeconds( 10 ), TestContext.Current.CancellationToken ) );
                    }

                    durable.WriteNewFile( path, write );
                }
            };

            var document = new ConfigurationDocument( new( paths, files: files ) );
            await document.LoadAsync( );
            document.Update( config => config with { Drawing = config.Drawing with { DefaultThickness = 12 } } );
            var saving = document.SaveAsync( );
            Assert.True( entered.Wait( TimeSpan.FromSeconds( 10 ), TestContext.Current.CancellationToken ) );
            document.Update( config => config with { Drawing = config.Drawing with { DefaultThickness = 18 } } );
            release.Set( );
            Assert.True( await saving );
            Assert.True( document.Dirty );
            Assert.Equal( 18, document.Config.Drawing.DefaultThickness );
            Assert.Equal( 12, new ConfigurationStore( paths ).Load( )
                .Config.Drawing.DefaultThickness );

            Assert.True( await document.SaveAsync( ) );
            Assert.False( document.Dirty );
            Assert.Equal( 18, new ConfigurationStore( paths ).Load( )
                .Config.Drawing.DefaultThickness );
        }
        finally
        {
            release.Set( );
            root.Delete( true );
        }
    }

    [Fact]
    public async Task SettingAControlToItsExistingValueDoesNotCreateAnUnsavedEdit( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-next-editor-noop-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var document = new ConfigurationDocument( new( paths ) );
            await document.LoadAsync( );
            document.Update( config => config with { Overlay = config.Overlay with { PreferredOutput = "" } } );
            Assert.False( document.Dirty );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Theory]
    [InlineData( "{ broken" )]
    [InlineData( "{\"schemaVersion\":999}" )]
    public async Task UnparsedConfigurationCannotBeOverwrittenByAnOrdinarySave( string broken )
    {
        var root = Directory.CreateTempSubdirectory( "sm-next-broken-config-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            Directory.CreateDirectory( Path.GetDirectoryName( paths.Config )! );
            await File.WriteAllTextAsync( paths.Config, broken, TestContext.Current.CancellationToken );
            var document = new ConfigurationDocument( new( paths ) );
            await document.LoadAsync( );
            document.Update( config => config with { Drawing = config.Drawing with { DefaultThickness = 18 } } );
            Assert.False( await document.SaveAsync( ) );
            Assert.Equal( broken, await File.ReadAllTextAsync( paths.Config, TestContext.Current.CancellationToken ) );
            Assert.True( document.Dirty );
            Assert.Contains( Path.GetFileName( paths.Config ), DocumentDiagnostics.FormatInvariant( document.StatusInfo ) );
            if ( broken.Contains( "999", StringComparison.Ordinal ) )
            {
                Assert.False( await document.SaveAsync( replaceBrokenFile: true ) );
                Assert.Equal( broken, await File.ReadAllTextAsync( paths.Config, TestContext.Current.CancellationToken ) );
            }
            else
            {
                Assert.True( await document.SaveAsync( replaceBrokenFile: true ) );
                Assert.False( document.Dirty );
                Assert.False( document.BrokenFile );
                Assert.Equal( 18, new ConfigurationStore( paths ).Load( )
                    .Config.Drawing.DefaultThickness );
            }
        }
        finally
        {
            root.Delete( true );
        }
    }
}
