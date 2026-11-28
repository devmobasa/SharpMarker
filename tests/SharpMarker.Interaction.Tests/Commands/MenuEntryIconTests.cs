using SharpMarker.Config;
using SharpMarker.Interaction.Commands;

namespace SharpMarker.Interaction.Tests;

public sealed class MenuEntryIconTests
{
    [Theory]
    [InlineData( CommandNames.ImportImageScene )]
    [InlineData( CommandNames.InsertImageObject )]
    [InlineData( CommandNames.NewScene )]
    public void EveryImportRowSharesTheInsertIconOfImportPdf( string command )
    {
        var insert = MenuEntries.CommandIcon( CommandNames.ImportPdf );

        Assert.NotNull( insert );
        Assert.Equal( insert, MenuEntries.CommandIcon( command ) );
    }
}
