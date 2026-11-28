using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;
using DomainTokens = global::SharpMarker.Domain;

namespace SharpMarker.Interaction.Commands;

internal sealed partial class StyleCommands
{
    private Outcome ClearArrowLabel( ) => ApplyProperty( DomainTokens.DrawingPropertyNames.Label, new PropertyValue.Number( 0 ) );

    private Outcome RestartArrowLabels( ) => _owner.Publisher.CommitScene( State.Scene with { NextArrowLabel = 1 }, "Restart arrow labels" );

    private Outcome ToggleNumberedArrows( )
    {
        _owner.Publisher.Publish( State.Session with
        {
            Tools = State.Session.Tools with { Arrow = State.Session.Tools.Arrow with { Numbered = !State.Session.Tools.Arrow.Numbered } }
        } );

        return Outcome.Consumed;
    }
}
