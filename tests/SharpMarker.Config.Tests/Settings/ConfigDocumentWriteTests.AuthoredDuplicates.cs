using System.Diagnostics;
using System.Text;
using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed partial class ConfigDocumentWriteTests
{
    [Theory]
    [InlineData( "toggle_help" )]
    [InlineData( "tool.PEN" )]
    public void OmittedBindingAliasesKeepUnrelatedAuthoredBytes( string name )
    {
        var member = "\"" + name + "\":false";
        var original = "{\"keybindings\":{" + member + " /* binding note */}," + LocalNames.UnrelatedMembers + "}";
        var store = Authored( original );
        var loaded = store.Load( );
        var saved = loaded.Config with { Session = loaded.Config.Session with { Save = false } };
        Assert.Empty( loaded.Config.Keybindings );
        Assert.True( store.Save( saved, loaded.Version ).Success );
        var expected = original
            .Replace( member, "", StringComparison.Ordinal )
            .Replace( "\"save\":true", "\"save\":false", StringComparison.Ordinal );
        Assert.Equal( Encoding.UTF8.GetBytes( expected ), File.ReadAllBytes( Paths.Config ) );
        Assert.Equal( ConfigurationStore.Format( saved ), ConfigurationStore.Format( store.Load( ).Config ) );
    }

    [Theory]
    [InlineData( ConfiguratorSections.Boards, "templates", "null" )]
    [InlineData( ConfiguratorSections.Boards, "templates", "false" )]
    [InlineData( ConfiguratorSections.Boards, "templates", "17" )]
    [InlineData( ConfiguratorSections.Boards, "templates", "[/* invalid id */]" )]
    [InlineData( ConfiguratorSections.Boards, "templates", "{ /* invalid id */ }" )]
    [InlineData( "renderProfiles", "profiles", "null" )]
    [InlineData( "renderProfiles", "profiles", "false" )]
    [InlineData( "renderProfiles", "profiles", "17" )]
    [InlineData( "renderProfiles", "profiles", "[/* invalid id */]" )]
    [InlineData( "renderProfiles", "profiles", "{ /* invalid id */ }" )]
    public void CollectionIdsKeepTheLastReadableStringBeforeAnInvalidDuplicate( string section, string collection, string invalid )
    {
        var original = "{\"" + section + "\":{\"" + collection + "\":[" +
                       "{\"ID\":\"obsolete\",\"id\":\" kept \",\"Id\":" + invalid +
                       ",\"name\":\"Kept\",\"future\":17 /* entry note */}]} ," + LocalNames.UnrelatedMembers + "}";
        var store = Authored( original );
        var loaded = store.Load( );
        Assert.Contains( loaded.Issues, issue => issue.Error == SettingsError.InvalidValue );
        if ( section == ConfiguratorSections.Boards )
        {
            Assert.Equal( "kept", Assert.Single( loaded.Config.Boards.Templates ).Id );
        }
        else
        {
            Assert.Equal( "kept", Assert.Single( loaded.Config.RenderProfiles.Profiles ).Id );
        }

        var saved = loaded.Config with { Session = loaded.Config.Session with { Save = false } };
        Assert.True( store.Save( saved, loaded.Version ).Success );
        AssertPreservedBytes( "\"name\":\"Kept\",\"future\":17 /* entry note */", "\"future\":{\"opaque\":[1, 2, 3]} /* root note */" );
        if ( invalid.Contains( "/* invalid id */", StringComparison.Ordinal ) )
        {
            AssertPreservedBytes( "/* invalid id */" );
        }

        Assert.Equal( ConfigurationStore.Format( saved ), ConfigurationStore.Format( store.Load( ).Config ) );
        Assert.DoesNotContain( store.Load( ).Issues, issue => issue.Error != SettingsError.UnknownKey );
    }

    [Theory]
    [InlineData( "\"drawing\":{\"fontSize\":20,\"innerFuture\":17 /* object note */},\"drawing\":[/* keep */]" )]
    [InlineData( "\"drawing\":[/* earlier */],\"drawing\":{\"fontSize\":20,\"innerFuture\":17 /* object note */},\"drawing\":[/* keep */]" )]
    [InlineData( "\"drawing\":{\"fontSize\":20,\"innerFuture\":17 /* object note */},\"drawing\":[// keep\n]" )]
    public void ReplacingANonObjectDuplicateKeepsAllItsComments( string members )
    {
        var original = "{" + members + "," + LocalNames.UnrelatedMembers + "}";
        var store = Authored( original );
        var loaded = store.Load( );
        var saved = loaded.Config with { Session = loaded.Config.Session with { Save = false } };
        Assert.True( store.Save( saved, loaded.Version ).Success );
        AssertPreservedBytes( "\"fontSize\":20,\"innerFuture\":17 /* object note */", "\"future\":{\"opaque\":[1, 2, 3]} /* root note */" );
        AssertPreservedBytes( members.Contains( "// keep", StringComparison.Ordinal ) ? "// keep\n" : "/* keep */" );
        if ( members.Contains( "/* earlier */", StringComparison.Ordinal ) )
        {
            AssertPreservedBytes( "/* earlier */" );
        }

        Assert.Equal( ConfigurationStore.Format( saved ), ConfigurationStore.Format( store.Load( ).Config ) );
        Assert.DoesNotContain( store.Load( ).Issues, issue => issue.Error != SettingsError.UnknownKey );
    }

    [Theory]
    [InlineData( "\"keybindings\":{\"tool.pen\":[\"P\"]},\"keybindings\":[/* keep */]" )]
    [InlineData( "\"keybindings\":{\"tool.pen\":[\"P\"]},\"keybindings\":[// keep\n]" )]
    public void ReplacingADuplicateBindingSectionKeepsInnerComments( string members )
    {
        var store = Authored( "{" + members + "," + LocalNames.UnrelatedMembers + "}" );
        var loaded = store.Load( );
        var saved = loaded.Config with { Session = loaded.Config.Session with { Save = false } };
        Assert.True( store.Save( saved, loaded.Version ).Success );
        AssertPreservedBytes( "\"tool.pen\":[\"P\"]", "\"future\":{\"opaque\":[1, 2, 3]} /* root note */" );
        AssertPreservedBytes( members.Contains( "// keep", StringComparison.Ordinal ) ? "// keep\n" : "/* keep */" );
        Assert.Equal( ConfigurationStore.Format( saved ), ConfigurationStore.Format( store.Load( ).Config ) );
    }

    [Theory]
    [InlineData( ConfiguratorSections.Boards, "templates", "null" )]
    [InlineData( ConfiguratorSections.Boards, "templates", "[/* invalid collection */]" )]
    [InlineData( ConfiguratorSections.Boards, "templates", LocalNames.InvalidFirstMarker )]
    [InlineData( "renderProfiles", "profiles", "null" )]
    [InlineData( "renderProfiles", "profiles", "[/* invalid collection */]" )]
    [InlineData( "renderProfiles", "profiles", LocalNames.InvalidFirstMarker )]
    public void DuplicateCollectionsKeepTheReadersEffectiveArrayAndItsUnknownFields( string section, string collection, string invalid )
    {
        // A non-array value is rejected; an empty array replaces the earlier collection.
        var rejected = invalid == "null";
        var invalidFirst = invalid == LocalNames.InvalidFirstMarker;
        var first = "[{\"id\":\"kept\",\"name\":\"Kept\",\"future\":17 /* entry note */}]";
        var second = invalid;
        if ( invalidFirst )
        {
            second = first;
            first = "[{\"id\":null} /* earlier array */]";
        }

        var original = "{\"" + section + "\":{\"" + collection + "\":" + first + ",\"" + collection + "\":" + second + "}," +
                       LocalNames.UnrelatedMembers + "}";
        var store = Authored( original );
        var loaded = store.Load( );
        var saved = loaded.Config with { Session = loaded.Config.Session with { Save = false } };
        Assert.True( store.Save( saved, loaded.Version ).Success );
        AssertPreservedBytes( "/* entry note */", "\"future\":{\"opaque\":[1, 2, 3]} /* root note */" );
        if ( rejected || invalidFirst )
        {
            AssertPreservedBytes( "\"id\":\"kept\",\"name\":\"Kept\",\"future\":17 /* entry note */" );
        }
        else
        {
            AssertPreservedBytes( "/* invalid collection */" );
            Assert.Empty( store.Load( ).Config.Boards.Templates );
            Assert.Empty( store.Load( ).Config.RenderProfiles.Profiles );
        }

        if ( invalidFirst )
        {
            AssertPreservedBytes( "/* earlier array */" );
        }

        Assert.Equal( ConfigurationStore.Format( saved ), ConfigurationStore.Format( store.Load( ).Config ) );
    }

    [Fact]
    public void SeparatorEditsIgnoreCommasInsideAdjacentComments( )
    {
        const string original = """
                                {"keybindings":{"tool.pen":["P"] /* , before */ , /* , after */
                                "tool.line":["L"] // , before trailing
                                , /* , after trailing */},"future":[0 /* , */ , /* , */ 1,],"session":{"save":true}}
                                """;
        var store = Authored( original );
        var loaded = store.Load( );
        var saved = loaded.Config with { Keybindings = loaded.Config.Keybindings.Remove( new( "tool.line" ) ) };
        Assert.True( store.Save( saved, loaded.Version ).Success );
        var expected = original
            .Replace( "\"tool.line\":[\"L\"]", "", StringComparison.Ordinal )
            .Replace( "\n, /* , after trailing */", "\n /* , after trailing */", StringComparison.Ordinal );
        Assert.Equal( Encoding.UTF8.GetBytes( expected ), File.ReadAllBytes( Paths.Config ) );
        Assert.Equal( ConfigurationStore.Format( saved ), ConfigurationStore.Format( store.Load( ).Config ) );
    }

    [Fact]
    [Trait( "Category", "Performance" )]
    public void ACommentHeavyUnknownArrayHasAByteIdenticalNoOpSaveWithinBudget( )
    {
        var text = new StringBuilder( "{\"future\":[" );
        for ( var index = 0; index < LocalNames.CommentedElements; index++ )
        {
            text.Append( "0/* , */ ," );
        }

        text.Append( "]}" );
        var original = text.ToString( );
        var store = Authored( original );
        var loaded = store.Load( );
        var timer = Stopwatch.StartNew( );
        var result = store.SaveSnapshot( loaded );
        timer.Stop( );
        Assert.True( result.Success );
        Assert.Equal( Encoding.UTF8.GetBytes( original ), File.ReadAllBytes( Paths.Config ) );
        Assert.Empty( Backups( ) );
        Assert.True( timer.Elapsed < TimeSpan.FromSeconds( LocalNames.SaveBudgetSeconds ), $"No-op save took {timer.Elapsed}." );
    }

    private void AssertPreservedBytes( params string[] regions )
    {
        var bytes = File.ReadAllBytes( Paths.Config );
        foreach ( var region in regions )
        {
            var expected = Encoding.UTF8.GetBytes( region );
            var start = bytes.AsSpan( ).IndexOf( expected );
            Assert.True( start >= 0, $"Authored bytes lost: {region}" );
            Assert.Equal( start, bytes.AsSpan( ).LastIndexOf( expected ) );
        }
    }
}

file static class LocalNames
{
    internal const string InvalidFirstMarker = "invalid-first";

    internal const string UnrelatedMembers = "\"session\":{\"save\":true},\"future\":{\"opaque\":[1, 2, 3]} /* root note */";

    internal const int CommentedElements = 50_000;

    internal const int SaveBudgetSeconds = 2;
}
