using System.Globalization;
using System.Text.Json;
using SharpMarker.Config;
using SharpMarker.Config.Storage;

namespace SharpMarker.Config.Tests;

public sealed partial class ConfigDocumentWriteTests
{
    [Fact]
    public void InvalidTemplateBeforeAValidTemplateWithTheSameIdKeepsTheValidAuthorsUnknownFields( )
    {
        const string original = """
                                {"boards":{"templates":[
                                    {"id":"same","name":""}, /* invalid */
                                    {"id":"same","name":"Keep","future":17} /* valid */
                                ]}}
                                """;
        var store = Authored( original );
        var loaded = store.Load( );
        Assert.Equal( "Keep", Assert.Single( loaded.Config.Boards.Templates ).Name );
        Assert.True( store.SaveSnapshot( loaded ).Success );
        var text = File.ReadAllText( Paths.Config );
        Assert.Contains( "\"future\":17", text );
        Assert.Contains( "/* invalid */", text );
        Assert.Contains( "/* valid */", text );
        Assert.Equal( original, text );
        Assert.Equal( loaded.Issues, store.Load( ).Issues );
    }

    [Fact]
    public void RenderProfileEntriesKeepUnknownFieldsAndCommentsWhenAnotherProfileIsAdded( )
    {
        const string original = """
                                {"renderProfiles":{"profiles":[
                                    {"id":"kept","name":"Keep","future":17} /* profile note */
                                ]}}
                                """;
        var store = Authored( original );
        var loaded = store.Load( );
        var saved = loaded.Config with
        {
            RenderProfiles = loaded.Config.RenderProfiles with
            {
                Profiles = [loaded.Config.RenderProfiles.Profiles[0], new( ) { Id = "added", Name = "Added" }]
            }
        };
        Assert.True( store.Save( saved, loaded.Version ).Success );
        Assert.Contains( "\"future\":17", File.ReadAllText( Paths.Config ) );
        Assert.Contains( "/* profile note */", File.ReadAllText( Paths.Config ) );
        Assert.Equal( ["kept", "added"], store.Load( ).Config.RenderProfiles.Profiles.Select( profile => profile.Id ) );
    }

    [Fact]
    public void InvalidOmittedOptionalValuesAreRepairedWithoutRemovingUnknownChildren( )
    {
        const string original = """
                                {"toolbar":{"LAYOUTOVERRIDES":{"simple":{"presets":"bad",/* keep */"future":17}}}}
                                """;
        var store = Authored( original );
        var loaded = store.Load( );
        Assert.Null( loaded.Config.Toolbar.LayoutOverrides );
        Assert.True( store.SaveSnapshot( loaded ).Success );
        var text = File.ReadAllText( Paths.Config );
        Assert.Contains( "\"layoutOverrides\"", text );
        Assert.Contains( "\"future\":17", text );
        Assert.Contains( "/* keep */", text );
        Assert.DoesNotContain( "\"presets\"", text );
        Assert.Null( store.Load( ).Config.Toolbar.LayoutOverrides );
        Assert.Equal( SettingsError.UnknownKey, Assert.Single( store.Load( ).Issues ).Error );
    }

    [Theory]
    [InlineData( "\"drawing\":{\"fontSize\":32,\"future\":17 /* keep */},\"DRAWING\":false" )]
    [InlineData( "\"DRAWING\":false,\"drawing\":{\"fontSize\":32,\"future\":17 /* keep */}" )]
    public void AnInvalidDuplicateSectionDoesNotDiscardKnownOrUnknownChildren( string members )
    {
        var store = Authored( "{" + members + "}" );
        var loaded = store.Load( );
        Assert.True( store.SaveSnapshot( loaded ).Success );
        var text = File.ReadAllText( Paths.Config );
        Assert.Contains( "\"future\":17", text );
        Assert.Contains( "/* keep */", text );
        Assert.DoesNotContain( "\"DRAWING\"", text );
        Assert.Equal( 32, store.Load( ).Config.Drawing.FontSize );
        Assert.Equal( SettingsError.UnknownKey, Assert.Single( store.Load( ).Issues ).Error );
    }

    [Fact]
    public void KnownBindingAliasesAndInvalidEntriesAreRepairedWhileUnknownSettingsStayAuthored( )
    {
        const string original = """
                                {"keybindings":{
                                    "toggle_help":["F1"], /* alias */
                                    "tool.pen":false, /* invalid */
                                    "bad-id":17 /* unusable binding */
                                },"future":true}
                                """;
        var store = Authored( original );
        var loaded = store.Load( );
        Assert.True( store.SaveSnapshot( loaded ).Success );
        var text = File.ReadAllText( Paths.Config );
        Assert.Contains( "\"future\":true", text );
        Assert.Contains( "/* alias */", text );
        Assert.Contains( "/* invalid */", text );
        Assert.Contains( "/* unusable binding */", text );
        Assert.DoesNotContain( "toggle_help", text );
        Assert.DoesNotContain( "\"bad-id\"", text );
        Assert.DoesNotContain( "\"tool.pen\"", text );
        Assert.Equal( SettingsError.UnknownKey, Assert.Single( store.Load( ).Issues ).Error );
        Assert.Single( store.Load( ).Config.Keybindings );
    }

    [Fact]
    public void CommentsAndTrailingCommasInsideArrayValuesCanBeReadAndEdited( )
    {
        const string original = """
                                {
                                    "drawing":{"fontCycle":["Sans", /* family */ "Serif",]},
                                    "keybindings":{"tool.pen":["P", // chord
                                        "F2",]},
                                    "future":true
                                }
                                """;
        var store = Authored( original );
        var loaded = store.Load( );
        Assert.Equal( SettingsError.UnknownKey, Assert.Single( loaded.Issues ).Error );
        Assert.Equal( ["Sans", "Serif"], loaded.Config.Drawing.FontCycle );
        Assert.Equal( ["P", "F2"], loaded.Config.Keybindings[new( "tool.pen" )] );
        var saved = loaded.Config with
        {
            Drawing = loaded.Config.Drawing with { FontCycle = ["Monospace"] },
            Keybindings = loaded.Config.Keybindings.SetItem( new( CommandIds.ToolPen ), ["F3"] )
        };
        Assert.True( store.Save( saved, loaded.Version ).Success );
        var text = File.ReadAllText( Paths.Config );
        Assert.Contains( "/* family */", text );
        Assert.Contains( "// chord", text );
        Assert.Contains( "\"future\":true", text );
        Assert.Equal( ["Monospace"], store.Load( ).Config.Drawing.FontCycle );
        Assert.Equal( ["F3"], store.Load( ).Config.Keybindings[new( "tool.pen" )] );
    }

    [Fact]
    public void EditedNumbersAndStringsUseTheCanonicalWriterUnderAnotherCulture( )
    {
        var store = Authored( "{\"drawing\":{\"defaultThickness\":6,\"fontFamily\":\"Sans\"}}" );
        var loaded = store.Load( );
        var saved = loaded.Config with { Drawing = loaded.Config.Drawing with { DefaultThickness = 7.5f, FontFamily = "é \"Font\" \\ family" } };
        var previousCulture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo( "de-DE" );
        try
        {
            Assert.True( store.Save( saved, loaded.Version ).Success );
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
        }

        using var expected = JsonDocument.Parse( ConfigurationStore.Format( saved ) );
        using var actual = JsonDocument.Parse( File.ReadAllBytes( Paths.Config ) );
        Assert.Equal( expected.RootElement.GetProperty( "drawing" ).GetProperty( "fontFamily" ).GetRawText( ),
            actual.RootElement.GetProperty( "drawing" ).GetProperty( "fontFamily" ).GetRawText( ) );
        Assert.Equal( "7.5", actual.RootElement.GetProperty( "drawing" ).GetProperty( "defaultThickness" ).GetRawText( ) );
    }

    [Fact]
    public void AnExternalEditDuringBackupIsRefusedBeforePublication( )
    {
        const string original = "{\"drawing\":{\"fontSize\":20}}";
        const string external = "{ /* external */ \"drawing\":{\"fontSize\":40}}";
        var durable = FileOperations.Durable;
        var files = durable with
        {
            WriteNewFile = ( path, write ) =>
            {
                durable.WriteNewFile( path, write );
                File.WriteAllText( Paths.Config, external );
            }
        };
        var store = Authored( original, files );
        var loaded = store.Load( );
        var saved = loaded.Config with { Drawing = loaded.Config.Drawing with { FontSize = 32 } };
        Assert.Equal( SettingsError.Conflict, store.Save( saved, loaded.Version ).Error );
        Assert.Equal( external, File.ReadAllText( Paths.Config ) );
        Assert.Equal( original, File.ReadAllText( Assert.Single( Backups( ) ) ) );
    }

    [Fact]
    public void AnUnchangedLargeUnescapedValueStaysWithinTheFinalByteLimit( )
    {
        var family = new string( 'é', 180_000 );
        var original = "{\"drawing\":{\"fontFamily\":\"" + family + "\"}}";
        var store = Authored( original );
        var loaded = store.Load( );
        Assert.True( store.SaveSnapshot( loaded ).Success );
        Assert.Equal( original, File.ReadAllText( Paths.Config ) );
        Assert.Empty( Backups( ) );
    }
}
