using System.Text;
using System.Text.Json;
using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed partial class ConfigDocumentWriteTests
{
    [Theory]
    [InlineData( "\n", "    " )]
    [InlineData( "\r\n", "\t" )]
    public void InsertionsUseTheAuthoredIndentAndTrailingCommas( string newline, string indent )
    {
        var original = "{" + newline + indent + "\"drawing\": {" + newline + indent + indent + "\"fontSize\": 20," + newline +
                       indent + "}," + newline + "}";
        var store = Authored( original );
        var loaded = store.Load( );
        var saved = loaded.Config with
        {
            Drawing = loaded.Config.Drawing with { FontItalic = true },
            Session = loaded.Config.Session with { Save = false }
        };
        Assert.True( store.Save( saved, loaded.Version ).Success );
        var text = File.ReadAllText( Paths.Config );
        Assert.Contains( indent + indent + "\"fontItalic\": true," + newline + indent + "}", text );
        Assert.Contains( indent + "\"session\": {" + newline + indent + indent + "\"save\": false", text );
        Assert.EndsWith( "}," + newline + "}", text );
        Assert.False( store.Load( ).Config.Session.Save );
        Assert.True( store.Load( ).Config.Drawing.FontItalic );
    }

    [Theory]
    [InlineData( "{}" )]
    [InlineData( "{\"drawing\":{ /* anchor */ }}" )]
    [InlineData( "{\"drawing\":{\"future\":true /* anchor, */ }}" )]
    [InlineData( "{\"drawing\":{\"future\":true // anchor,\n}}" )]
    public void InsertionsIntoCompactObjectsKeepNeighbourTrivia( string original )
    {
        var store = Authored( original );
        var loaded = store.Load( );
        var saved = loaded.Config with { Drawing = loaded.Config.Drawing with { FontSize = 32 } };
        Assert.True( store.Save( saved, loaded.Version ).Success );
        Assert.Equal( 32, store.Load( ).Config.Drawing.FontSize );
        if ( original.Contains( "anchor", StringComparison.Ordinal ) )
        {
            Assert.Contains( "anchor", File.ReadAllText( Paths.Config ) );
        }
    }

    [Fact]
    public void KeybindingsAreAddedChangedAndRemovedWithoutTheirNeighboursComments( )
    {
        const string original = """
                                {
                                    "keybindings": {
                                        "tool.pen": ["P"], // Keep pen note.
                                        /* Keep undo note. */ "history.undo": ["Ctrl+Z"],
                                        "future.command": ["F12"],
                                    },
                                    "unknown": 23
                                }
                                """;
        var store = Authored( original );
        var loaded = store.Load( );
        var bindings = loaded.Config.Keybindings
            .SetItem( new( CommandIds.ToolPen ), ["F2", "F3"] )
            .Remove( new( "history.undo" ) )
            .Add( new( "tool.line" ), ["L"] );
        var saved = loaded.Config with { Keybindings = bindings };
        Assert.True( store.Save( saved, loaded.Version ).Success );
        var text = File.ReadAllText( Paths.Config );
        Assert.Contains( "// Keep pen note.", text );
        Assert.Contains( "/* Keep undo note. */", text );
        Assert.Contains( "\"future.command\": [\"F12\"],", text );
        Assert.Contains( "\"unknown\": 23", text );
        Assert.DoesNotContain( "\"history.undo\"", text );
        var reloaded = store.Load( ).Config;
        Assert.Equal( ["F2", "F3"], reloaded.Keybindings[new( "tool.pen" )] );
        Assert.Equal( ["L"], reloaded.Keybindings[new( "tool.line" )] );
        Assert.False( reloaded.Keybindings.ContainsKey( new( "history.undo" ) ) );
    }

    [Theory]
    [InlineData( "\"tool.pen\":[\"P\"],\"history.undo\":[\"Z\"]", CommandIds.ToolPen )]
    [InlineData( "\"tool.pen\":[\"P\"],\"history.undo\":[\"Z\"]", "history.undo" )]
    [InlineData( "\"tool.pen\":[\"P\"],", CommandIds.ToolPen )]
    [InlineData( "\"tool.pen\":[/* chord note */\"P\"]", CommandIds.ToolPen )]
    public void RemovingFirstLastAndOnlyBindingsKeepsValidSeparatorsAndComments( string entries, string removed )
    {
        var store = Authored( "{\"keybindings\":{" + entries + " /* neighbour */ },\"future\":true}" );
        var loaded = store.Load( );
        var saved = loaded.Config with { Keybindings = loaded.Config.Keybindings.Remove( new( removed ) ) };
        Assert.True( store.Save( saved, loaded.Version ).Success );
        var text = File.ReadAllText( Paths.Config );
        Assert.Contains( "/* neighbour */", text );
        Assert.DoesNotContain( "\"" + removed + "\"", text );
        if ( entries.Contains( "chord note", StringComparison.Ordinal ) )
        {
            Assert.Contains( "/* chord note */", text );
        }

        Assert.False( store.Load( ).Config.Keybindings.ContainsKey( new( removed ) ) );
    }

    [Fact]
    public void TemplateEntriesKeepTheirUnknownFieldsWhenOtherTemplatesChange( )
    {
        const string original = """
                                {"boards":{"templates":[
                                    {"id":"kept","name":"Keep","future":17}, // Keep template note.
                                    /* Delete template note stays. */ {"id":"gone","name":"Gone"},
                                ]}}
                                """;
        var store = Authored( original );
        var loaded = store.Load( );
        var saved = loaded.Config with
        {
            Boards = loaded.Config.Boards with
            {
                Templates = [loaded.Config.Boards.Templates[0] with { Name = "Renamed" }, new( ) { Id = "added", Name = "Added" }]
            }
        };
        Assert.True( store.Save( saved, loaded.Version ).Success );
        var text = File.ReadAllText( Paths.Config );
        Assert.Contains( "\"future\":17", text );
        Assert.Contains( "// Keep template note.", text );
        Assert.Contains( "/* Delete template note stays. */", text );
        Assert.DoesNotContain( "\"gone\"", text );
        Assert.Equal( ["kept", "added"], store.Load( ).Config.Boards.Templates.Select( template => template.Id ) );
        Assert.Equal( "Renamed", store.Load( ).Config.Boards.Templates[0].Name );
    }

    [Fact]
    public void UnrelatedSaveRepairsInvalidAliasesAndDuplicateLeavesButKeepsUnknownKeys( )
    {
        const string original = """
                                {
                                    "drawing": {
                                        "fontSize": "bad", /* invalid */
                                        "FONTITALIC": true,
                                        "fontWeight": 400, // Earlier duplicate note.
                                        "fontWeight": 700,
                                        "future": {"FONTITALIC":"leave this"}
                                    },
                                    "session": {"save":true}
                                }
                                """;
        var store = Authored( original );
        var loaded = store.Load( );
        Assert.Contains( loaded.Issues, issue => issue.Error == SettingsError.InvalidValue );
        Assert.Contains( loaded.Issues, issue => issue.Error == SettingsError.KeyAlias );
        Assert.Contains( loaded.Issues, issue => issue.Error == SettingsError.DuplicateKey );
        var saved = loaded.Config with { Session = loaded.Config.Session with { Save = false } };
        Assert.True( store.Save( saved, loaded.Version ).Success );
        Assert.Equal( SettingsError.UnknownKey, Assert.Single( store.Load( ).Issues ).Error );
        var text = File.ReadAllText( Paths.Config );
        Assert.Contains( "\"fontSize\": 20", text );
        Assert.Contains( "\"fontItalic\": true", text );
        Assert.Contains( "/* invalid */", text );
        Assert.Contains( "// Earlier duplicate note.", text );
        Assert.Contains( "\"future\": {\"FONTITALIC\":\"leave this\"}", text );
        using var document = JsonDocument.Parse( text, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip } );
        Assert.Single( document.RootElement.GetProperty( "drawing" ).EnumerateObject( ), property => property.Name == "fontWeight" );
    }

    [Fact]
    public void DuplicateSectionsMergeKnownAndUnknownChildrenWithoutLosingComments( )
    {
        const string original = """
                                {
                                    "DRAWING": /* section note */ { "fontSize":32, "firstUnknown":1 /* first note */ },
                                    "drawing": { "fontItalic":true, "secondUnknown":2 /* second note */ }
                                }
                                """;
        var store = Authored( original );
        var loaded = store.Load( );
        Assert.True( store.SaveSnapshot( loaded ).Success );
        var text = File.ReadAllText( Paths.Config );
        Assert.DoesNotContain( "\"DRAWING\"", text );
        Assert.Contains( "\"firstUnknown\":1", text );
        Assert.Contains( "\"secondUnknown\":2", text );
        Assert.Contains( "/* section note */", text );
        Assert.Contains( "/* first note */", text );
        Assert.Contains( "/* second note */", text );
        Assert.Equal( 32, store.Load( ).Config.Drawing.FontSize );
        Assert.True( store.Load( ).Config.Drawing.FontItalic );
        Assert.All( store.Load( ).Issues, issue => Assert.Equal( SettingsError.UnknownKey, issue.Error ) );
    }

    [Fact]
    public void ReadBackFallsBackToFullWriteWhenBindingOrderCannotBeSpliced( )
    {
        const string original = "{ /* order */ \"keybindings\":{\"tool.pen\":[\"P\"],\"tool.line\":[\"L\"]}}";
        var store = Authored( original );
        var loaded = store.Load( );
        var saved = loaded.Config with { KeybindingOrder = [new( "tool.line" ), new( CommandIds.ToolPen )] };
        Assert.True( store.Save( saved, loaded.Version ).Success );
        Assert.Equal( ConfigurationStore.Format( saved ), File.ReadAllText( Paths.Config ) );
        Assert.Equal( ["tool.line", "tool.pen"], store.Load( ).Config.KeybindingOrder.Select( id => id.Value ) );
        Assert.Empty( store.Load( ).Issues );
        Assert.Equal( original, File.ReadAllText( Assert.Single( Backups( ) ) ) );
    }

    [Fact]
    public void DefaultConfigurationHasAByteIdenticalNoChangeRoundTrip( )
    {
        var original = ConfigurationStore.Format( new( ) );
        var store = Authored( original );
        Assert.True( store.SaveSnapshot( store.Load( ) ).Success );
        Assert.Equal( original, File.ReadAllText( Paths.Config ) );
        Assert.Empty( Backups( ) );
        Assert.Equal( original, Encoding.UTF8.GetString( ConfigDocumentEdit.Write( Encoding.UTF8.GetBytes( original ), new( ) ) ) );
    }

    [Fact]
    public void OverlayPreparedSaveKeepsCommentsAndNoOpAcknowledgementsAcceptLaterWrites( )
    {
        const string original = "{ /* overlay settings */ \"session\":{\"save\":true},\"future\":42}";
        var store = Authored( original );
        var live = new LiveConfiguration( store, store.Load( ) );
        var oldEcho = store.Load( );
        var unchanged = live.PrepareSave( live.Snapshot.Config )( );
        Assert.True( unchanged.Success );
        live.AcceptSave( live.Snapshot.Config, unchanged );
        Assert.False( live.TryReload( oldEcho ) );
        var saved = live.Snapshot.Config with { Session = live.Snapshot.Config.Session with { Save = false } };
        var result = live.PrepareSave( saved )( );
        Assert.True( result.Success );
        live.AcceptSave( saved, result );
        Assert.Equal( original.Replace( "true", "false" ), File.ReadAllText( Paths.Config ) );
        Assert.Equal( result.Version, live.Snapshot.Version );
        Assert.False( live.Snapshot.Config.Session.Save );
        Assert.Single( Backups( ) );
    }
}
