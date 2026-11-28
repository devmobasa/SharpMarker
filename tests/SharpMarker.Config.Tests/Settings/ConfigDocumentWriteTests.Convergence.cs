using SharpMarker.Config.Storage;

namespace SharpMarker.Config.Tests;

public sealed partial class ConfigDocumentWriteTests
{
    [Theory]
    [InlineData( "\"simple\":{\"presets\":null,\"future\":17,\"future\":23 /* earlier */},\"simple\":{\"presets\":null /* later */}" )]
    [InlineData( "\"simple\":{\"presets\":/* earlier value */null,\"future\":17 /* earlier */},\"simple\":{\"presets\":null /* later */}" )]
    public void MergedNullOverridesLeaveNothingToRepairOrPublishAgain( string members )
    {
        var writes = 0;
        var durable = FileOperations.Durable;
        var files = durable with
        {
            WriteNewFile = ( path, write ) =>
            {
                writes++;
                durable.WriteNewFile( path, write );
            }
        };
        var original = "{\"toolbar\":{\"layoutOverrides\":{" + members + "}}}";
        var store = Authored( original, files );
        var loaded = store.Load( );
        Assert.Contains( loaded.Issues, issue => issue.Error == SettingsError.DuplicateKey );
        Assert.True( store.SaveSnapshot( loaded ).Success );
        var reloaded = store.Load( );
        Assert.DoesNotContain( reloaded.Issues, issue => issue.Error != SettingsError.UnknownKey );
        Assert.Equal( ConfigurationStore.Format( loaded.Config ), ConfigurationStore.Format( reloaded.Config ) );
        AssertPreservedBytes( "\"future\":17", "/* earlier */", "/* later */" );
        Assert.Contains( "\"presets\":null /* later */", File.ReadAllText( Paths.Config ) );
        if ( members.Contains( "23", StringComparison.Ordinal ) )
        {
            AssertPreservedBytes( "\"future\":23" );
        }

        if ( members.Contains( "/* earlier value */", StringComparison.Ordinal ) )
        {
            AssertPreservedBytes( "/* earlier value */" );
        }

        Assert.Equal( original, File.ReadAllText( Assert.Single( Backups( ) ) ) );
        var savedBytes = File.ReadAllBytes( Paths.Config );
        var publishedWrites = writes;
        var unchanged = store.SaveSnapshot( reloaded );
        Assert.True( unchanged.Success );
        Assert.Equal( reloaded.Version, unchanged.Version );
        Assert.Equal( publishedWrites, writes );
        Assert.Equal( savedBytes, File.ReadAllBytes( Paths.Config ) );
        Assert.Single( Backups( ) );
    }
}
