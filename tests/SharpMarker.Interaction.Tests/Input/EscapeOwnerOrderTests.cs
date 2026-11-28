using System.Collections.Immutable;
using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class EscapeOwnerOrderTests
{

    [Fact]
    public void EscapeVisitsEveryRealOwnerInTheDocumentedOrder( )
    {
        var s = Scenario.Start( );
        s
            .Press( 250, 180, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

        Assert.Contains( TestSurfaceNames.Menu, s.Surfaces );
        s
            .Key( TestKeys.Escape )
            .Key( TestKeys.Escape, pressed: false );

        Assert.DoesNotContain( TestSurfaceNames.Menu, s.Surfaces );
        s
            .Command( CommandNames.ImportImageScene )
            .Key( TestKeys.Escape )
            .Key( TestKeys.Escape, pressed: false );

        var importCancel = Assert.IsType<CancelOperation>( s.Effects[^1] );
        Assert.Contains( "import", s.Surfaces );
        s.Complete( importCancel.Operation, OperationCompletion<ImportedImage>.Failed( "canceled" ) );
        Assert.DoesNotContain( "import", s.Surfaces );
        s
            .Command( CommandNames.ReviewCanvasPng )
            .Key( TestKeys.Escape )
            .Key( TestKeys.Escape, pressed: false );

        var reviewCancel = Assert.IsType<CancelOperation>( s.Effects[^1] );
        Assert.Contains( TestSurfaceNames.Review, s.Surfaces );
        s.Complete( reviewCancel.Operation, OperationCompletion<ReviewImage>.Failed( "canceled" ) );
        Assert.DoesNotContain( TestSurfaceNames.Review, s.Surfaces );
        s.Command( CommandNames.OpenCommandPalette );
        Assert.Contains( TestSurfaceNames.Palette, s.Surfaces );
        s
            .Key( TestKeys.Escape )
            .Key( TestKeys.Escape, pressed: false );

        Assert.DoesNotContain( TestSurfaceNames.Palette, s.Surfaces );
        s
            .Key( TestKeys.ShiftF8 )
            .Key( TestKeys.Escape )
            .Key( TestKeys.Escape, pressed: false );

        var toolbar = Assert.IsAssignableFrom<WidgetSurface>( s.App.State.Surfaces.Items.Single( item => item.Id.Value == TestSurfaceNames.Toolbar ) );
        Assert.False( toolbar.WantsKeys );
        s
            .Command( CommandNames.SaveCanvasPng )
            .Key( TestKeys.Escape )
            .Key( TestKeys.Escape, pressed: false );

        var exportCancel = Assert.IsType<CancelOperation>( s.Effects[^1] );
        Assert.Contains( "export", s.Surfaces );
        s.Complete( exportCancel.Operation, OperationCompletion<OperationMessage>.Failed( "canceled" ) );
        Assert.DoesNotContain( "export", s.Surfaces );
        s
            .Command( CommandNames.EnterTextMode )
            .Press( 300, 300 )
            .Release( )
            .Text( "preserved" )
            .Key( TestKeys.Escape )
            .Key( TestKeys.Escape, pressed: false );

        Assert.DoesNotContain( TestSurfaceNames.Text, s.Surfaces );
        s
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.ZoomIn )
            .Command( CommandNames.ToggleSceneList )
            .Command( CommandNames.OpenSelectionProperties );

        Assert.DoesNotContain( TestSurfaceNames.Boards, s.Surfaces );
        s
            .Key( TestKeys.Escape )
            .Key( TestKeys.Escape, pressed: false );

        Assert.DoesNotContain( TestSurfaceNames.Properties, s.Surfaces );
        s
            .Command( CommandNames.ToggleSceneList )
            .Key( TestKeys.Escape )
            .Key( TestKeys.Escape, pressed: false );

        Assert.DoesNotContain( TestSurfaceNames.Boards, s.Surfaces );
        Assert.True( s.App.State.Viewport.Zoom > 1 );
        s
            .Key( TestKeys.Escape )
            .Key( TestKeys.Escape, pressed: false );

        Assert.Equal( 1, s.App.State.Viewport.Zoom );
        Assert.NotEmpty( s.App.State.Selection );
        s
            .Key( TestKeys.Escape )
            .Key( TestKeys.Escape, pressed: false );

        Assert.Empty( s.App.State.Selection );
        Assert.Equal( Tool.Select, s.Session.Tools.CurrentTool );
        s
            .Key( TestKeys.Escape )
            .Key( TestKeys.Escape, pressed: false );

        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
        Assert.DoesNotContain( s.Effects, effect => effect is Exit );
        s
            .Advance( 801 )
            .Key( TestKeys.Escape )
            .Key( TestKeys.Escape, pressed: false );

        Assert.Contains( s.Effects, effect => effect is Exit );
        Assert.Single( s.Scene.Shapes );
        Assert.Contains( s.Effects, effect => effect is CancelOperation );
    }
}
