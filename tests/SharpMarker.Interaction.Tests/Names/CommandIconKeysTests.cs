using SharpMarker.Interaction.Names;

namespace SharpMarker.Interaction.Tests;

public sealed class CommandIconKeysTests
{
    [Fact]
    public void ClearAndDeleteKeepTheirExistingIconKeys( )
    {
        Assert.Equal( "edit.clear-canvas", CommandIconKeys.EditClearCanvas );
        Assert.Equal( "edit.delete-selected", CommandIconKeys.EditDeleteSelected );
    }
}
