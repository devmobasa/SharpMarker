using Wayscriber.Interaction.Runtime.Core;

namespace Wayscriber.Interaction.Runtime.Host;

public sealed partial class InteractionController
{
    [SettlesNothing( "The palette reads the answer as each frame is built." )]
    public void ConfigurePaletteUpdate( PaletteUpdateInfo info ) => _runtime.PaletteSource.Update = info;
}
