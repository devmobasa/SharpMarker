using Wayscriber.Interaction.Names;

namespace Wayscriber.Interaction.Tests;

public sealed class CommandIconKeysTests
{
    [Fact]
    public void ClearAndDeleteKeepTheirExistingIconKeys( )
    {
        Assert.Equal( "edit.clear-canvas", CommandIconKeys.EditClearCanvas );
        Assert.Equal( "edit.delete-selected", CommandIconKeys.EditDeleteSelected );
    }
}
