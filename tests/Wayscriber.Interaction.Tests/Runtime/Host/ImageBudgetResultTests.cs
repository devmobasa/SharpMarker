using Wayscriber.Config;
using Wayscriber.Domain;
using Wayscriber.Interaction.Input;
using Wayscriber.Interaction.Runtime.Host;
using Wayscriber.TestSupport;

namespace Wayscriber.Interaction.Tests;

public sealed class ImageBudgetResultTests
{
    [Fact]
    public void TheFixedImageBudgetOffersSessionsInsteadOfASettingThatCannotRaiseIt( )
    {
        var runtime = new InteractionRuntime( new( ), new ManualTimeProvider( ), new TestTextLayout( ), new( 800, 600 ) );
        runtime.Publisher.TellRefusal( EditRefusal.AssetBudget );
        var point = runtime.Build( ).Single( node => node.Payload is WidgetVisual { Label: "Open sessions" } ).Bounds.Center;
        runtime.Handle( new PointerButton( 0, point, MouseButton.Left, true, Modifiers.None ) );
        var result = runtime.Handle( new PointerButton( 0, point, MouseButton.Left, false, Modifiers.None ) );
        Assert.Contains( runtime.State.Surfaces.Items, surface => surface.Id.Value == "sessions" );
        Assert.DoesNotContain( result.Effects, effect => effect is LaunchConfigurator );
    }
}
