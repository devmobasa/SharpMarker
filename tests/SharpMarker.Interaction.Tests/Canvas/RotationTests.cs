using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Tests;

public sealed class RotationTests
{
    [Fact]
    public void AQuarterTurnMovesTheMixedSelectionTogetherKeepsCalloutsUprightAndUndoesExactly( )
    {
        var s = Drawing( )
            .Command( CommandNames.EnterCalloutMode )
            .Press( 500, 350 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        var before = s.Scene.Shapes;
        var bounds = s.App.State.Kinds.SelectionBounds( before, s.App.State.ShapeContext )!.Value;
        var centers = before
            .Select( shape => s.App.State.Kinds.WorldBounds( shape, s.App.State.ShapeContext )
                .Center )
            .ToArray( );

        var undo = s.UndoCount;
        s.Command( CommandIds.SelectionRotateCw90 );
        Assert.Equal( undo + 1, s.UndoCount );
        Assert.InRange( s.Scene.Shapes[0].Placement.Rotation, MathF.PI / 2 - 0.0001f, MathF.PI / 2 + 0.0001f );
        Assert.Equal( 0, s.Scene.Shapes[1].Placement.Rotation );
        for ( var index = 0; index < before.Length; index++ )
        {
            var expected = new Point2( bounds.Center.X - (centers[index].Y - bounds.Center.Y), bounds.Center.Y + centers[index].X - bounds.Center.X );
            var actual = s.App.State.Kinds.WorldBounds( s.Scene.Shapes[index], s.App.State.ShapeContext ).Center;

            Assert.InRange( (actual - expected).Length, 0, 0.001f );
        }

        s.Command( CommandNames.Undo );
        Assert.Equal( before, s.Scene.Shapes );
        s
            .Command( CommandNames.Redo )
            .Command( CommandIds.SelectionRotateReset );

        Assert.All( s.Scene.Shapes, shape => Assert.Equal( 0, shape.Placement.Rotation ) );
    }

    [Fact]
    public void RotationPropertyPreviewIsIsolatedAndPreservesTheShapeCenter( )
    {
        var s = Drawing( );
        var original = Assert.Single( s.Scene.Shapes );
        var center = s.App.State.Kinds.WorldBounds( original, s.App.State.ShapeContext ).Center;

        var edit = Assert.IsType<StyleEditSession>( s.App.BeginStyleEdit( ) );
        Assert.True( edit.Preview( "rotation", new PropertyValue.Number( 90 ) ) );
        Assert.Equal( original, Assert.Single( s.Scene.Shapes ) );
        edit.Commit( );
        var turned = Assert.Single( s.Scene.Shapes );
        Assert.InRange( turned.Placement.Rotation, MathF.PI / 2 - 0.0001f, MathF.PI / 2 + 0.0001f );
        Assert.InRange( (s.App.State.Kinds.WorldBounds( turned, s.App.State.ShapeContext )
                             .Center -
                         center).Length, 0, 0.001f );

        s.Command( CommandNames.Undo );
        Assert.Equal( original, Assert.Single( s.Scene.Shapes ) );
    }

    [Fact]
    public void RotateHandleSnapsToFifteenDegreesAndEscapeCancelsWithoutAnUndoStep( )
    {
        var s = Drawing( );
        var original = Assert.Single( s.Scene.Shapes );
        var handle = Assert.Single( s
                .App.Build( )
                .Where( node => node.Key.Owner == "selection:rotate" ) ).Bounds.Center;

        var undo = s.UndoCount;
        s
            .Press( handle.X, handle.Y )
            .Move( 440, 240, Modifiers.Shift );

        Assert.Equal( original, Assert.Single( s.Scene.Shapes ) );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "rotation-angle" );
        s
            .Key( TestKeys.Escape )
            .Release( );

        Assert.Equal( original, Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( undo, s.UndoCount );
        s
            .Press( handle.X, handle.Y )
            .Move( 440, 240, Modifiers.Shift )
            .Release( Modifiers.Shift );

        var angle = Assert.Single( s.Scene.Shapes ).Placement.Rotation;

        Assert.InRange( MathF.Abs( angle / (MathF.PI / 12) - MathF.Round( angle / (MathF.PI / 12) ) ), 0, 0.0001f );
        Assert.Equal( undo + 1, s.UndoCount );
    }

    [Fact]
    public void MarqueeDoesNotSelectTheEmptyCornerOfARotatedRectangle( )
    {
        var s = Drawing( );
        var edit = s.App.BeginStyleEdit( )!;
        edit.Preview( "rotation", new PropertyValue.Number( 45 ) );
        edit.Commit( );
        var box = s.App.State.Kinds.WorldBounds( s.Scene.Shapes[0], s.App.State.ShapeContext );
        s.Key( TestKeys.Escape );
        Assert.Empty( s.App.State.Selection );
        s
            .Press( box.Left - 2, box.Top - 2 )
            .Move( box.Left + 4, box.Top + 4 )
            .Release( );

        Assert.Empty( s.App.State.Selection );
    }

    [Fact]
    public void RotationPropertyWheelUsesOneDegreeAndShiftUsesFifteenDegrees( )
    {
        var s = Drawing( )
            .Command( CommandNames.OpenSelectionProperties );

        var surface = Assert.IsAssignableFrom<SharpMarker.Interaction.Widgets.WidgetSurface>(
            s.App.State.Surfaces.Items.First( item => item.Id.Value == TestSurfaceNames.Properties ) );

        var row = surface.Layout.Find( TokenNames.Rotation )!.Bounds.Center;
        s
            .Move( row.X, row.Y )
            .Scroll( 1 );

        Assert.InRange( s.Scene.Shapes[0].Placement.Rotation * 180 / MathF.PI, 0.999f, 1.001f );
        s.Scroll( 1, Modifiers.Shift );
        Assert.InRange( s.Scene.Shapes[0].Placement.Rotation * 180 / MathF.PI, 15.999f, 16.001f );
    }

    [Fact]
    public void ACommonRotatedGroupResizesAlongItsFrameAxes( )
    {
        var s = Drawing( )
            .Command( CommandNames.DuplicateSelected )
            .Command( CommandNames.SelectAllObjects );

        var edit = s.App.BeginStyleEdit( )!;
        edit.Preview( "rotation", new PropertyValue.Number( 90 ) );
        edit.Commit( );
        var before = s
            .Scene.Shapes.Cast<RectangleShape>( )
            .ToArray( );

        var grip = s
            .App.Build( )
            .Single( node => node.Key.Owner == "selection:se" ).Bounds.Center;

        s
            .Press( grip.X, grip.Y )
            .Move( grip.X, grip.Y + 24 )
            .Release( );

        var after = s
            .Scene.Shapes.Cast<RectangleShape>( )
            .ToArray( );

        Assert.All( after, shape => Assert.Equal( 50, shape.Size.Height, 3 ) );
        Assert.All( after, shape => Assert.True( shape.Size.Width > 100 ) );
        Assert.Equal( before[0].Size.Width / before[1].Size.Width, after[0].Size.Width / after[1].Size.Width, 3 );
    }

    [Fact]
    public void ALockedRotationTargetCannotPreviewOrCommit( )
    {
        var s = Drawing( )
            .Command( CommandNames.LockSelection );

        var before = s.Scene;
        var undo = s.UndoCount;
        var grip = s
            .App.Build( )
            .Single( node => node.Key.Owner == "selection:rotate" ).Bounds.Center;

        s
            .Press( grip.X, grip.Y )
            .Move( 440, 240 );

        Assert.Null( s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<DocumentVisual>( )
            .Single( )
            .Preview );

        s.Release( );
        Assert.Equal( before, s.Scene );
        Assert.Equal( undo, s.UndoCount );
    }

    [Fact]
    public void MixedLockedRotationFrameStillContainsTheLockedShape( )
    {
        var s = Drawing( )
            .Command( CommandNames.LockSelection )
            .Command( CommandNames.EnterRectangleMode )
            .Press( 500, 300 )
            .Move( 560, 350 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        var locked = s.Scene.Shapes[0];
        var before = s.App.State.Kinds.WorldBounds( locked, s.App.State.ShapeContext );
        var handle = s
            .App.Build( )
            .Single( node => node.Key.Owner == "selection:rotate" ).Bounds.Center;

        s
            .Press( handle.X, handle.Y )
            .Move( 550, 420 );

        var frame = s
            .App.Build( )
            .Single( node => node.Key.Owner == "selection-frame" );

        Assert.True( frame.Bounds.Contains( new Point2( before.Left, before.Top ) ) );
        Assert.True( frame.Bounds.Contains( new Point2( before.Right, before.Bottom ) ) );
        s.Release( );
        Assert.Same( locked, s.Scene.Shapes[0] );
    }

    [Fact]
    public void MultipleIndividualAngleEditsRestoreTheirSettledHandlesWithoutPerMotionFrameRebuilds( )
    {
        var s = Drawing( )
            .Command( CommandNames.DuplicateSelected )
            .Command( CommandNames.SelectAllObjects );

        var edit = s.App.BeginStyleEdit( )!;
        Assert.True( edit.Preview( "rotation", new PropertyValue.Number( 45 ) ) );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner.StartsWith( "selection:", StringComparison.Ordinal ) );
        edit.Commit( );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "selection:rotate" );
        Assert.All( s.Scene.Shapes, shape => Assert.InRange( shape.Placement.Rotation, 0.7853f, 0.7855f ) );
    }

    [Fact]
    public void RotationCommandDirectionsRoundTripTheOriginalPlacement( )
    {
        var s = Drawing( );
        var before = s.Scene.Shapes[0];
        s
            .Command( CommandIds.SelectionRotateCw90 )
            .Command( CommandIds.SelectionRotateCcw90 );

        var after = s.Scene.Shapes[0];
        Assert.InRange( (after.Placement.Origin - before.Placement.Origin).Length, 0, 0.001f );
        Assert.InRange( MathF.Abs( after.Placement.Rotation ), 0, 0.0001f );
        Assert.Equal( 3, s.UndoCount );
    }

    [Fact]
    public void TheSelectionMenuExposesAndExecutesTheRotationCommand( )
    {
        var s = Drawing( )
            .Press( 650, 350, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

        var root = s
            .App.Build( )
            .First( node => node.Key.Owner == TestNodeNames.MenuRow &&
                            node.Payload is WidgetVisual { Label: var label } &&
                            label.StartsWith( "Selection", StringComparison.Ordinal ) );

        s
            .Press( root.Bounds.Center.X, root.Bounds.Center.Y )
            .Release( );

        var row = s
            .App.Build( )
            .First( node => node.Key.Owner == TestNodeNames.MenuRow && node.Payload is WidgetVisual { Label: "Rotate clockwise 90°" } );

        s
            .Press( row.Bounds.Center.X, row.Bounds.Center.Y )
            .Release( );

        Assert.InRange( s.Scene.Shapes[0].Placement.Rotation, 1.5706f, 1.5709f );
    }

    private static Scenario Drawing( ) => Scenario
        .Start( )
        .Command( CommandNames.EnterRectangleMode )
        .Press( 300, 250 )
        .Move( 400, 300 )
        .Release( )
        .Command( CommandNames.EnterSelectMode )
        .Command( CommandNames.SelectAllObjects );
}
