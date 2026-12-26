using System.Collections.Immutable;
using Wayscriber.Config;
using Wayscriber.Domain;
using Wayscriber.Interaction.Localization;
using Wayscriber.Interaction.Runtime.Core;

namespace Wayscriber.Interaction.Runtime.Host;

internal sealed class PromptContext
{
    internal UiText UiText => _owner.UiText;

    private readonly InteractionRuntime _owner;

    internal PromptContext( InteractionRuntime owner ) => _owner = owner;

    internal Rect2 FreeArea => _owner.ChromeLayout.FreeArea;

    internal void Close( SurfaceId id ) => _owner.State.Surfaces.Remove( id );

    internal void Tell( string text ) => _owner.State.Notices.Tell( text );

    internal void ClearHint( string hint, string lengthHint )
    {
        var notices = _owner.State.Notices;
        if ( notices.Text == hint || notices.Text == lengthHint )
        {
            notices.Clear( );
        }
    }
}
