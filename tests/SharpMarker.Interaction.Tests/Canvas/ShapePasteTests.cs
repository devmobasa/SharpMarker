using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ShapePasteTests
{
    [Fact]
    public void PastingObjectsReportsTheirCountAndShowsASelectionFrame( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.PasteShapes );

        var paste = Assert.Single( s.Effects.OfType<ReadPaste>( ) );
        var shape = new RectangleShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Size = new( 100, 50 ),
            Style = s.Session.Tools.StyleFor( Tool.Rectangle )
        };

        s.Complete( paste, new PastedShapes( s.Scene.Id, [shape], [], "shapes" ) );
        Assert.Equal( "Pasted 1 object", s.App.State.Notices.Text );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "selection-frame" );
    }

    [Fact]
    public void ControlCCopiesLockedSelectionButCapturesWhenNothingIsSelected( )
    {
        var s = Drawing( )
            .Command( CommandNames.LockSelection )
            .Key( TestKeys.CtrlC );

        var copy = Assert.Single( s.Effects.OfType<CopyShapes>( ) );
        Assert.True( Assert.Single( copy.Shapes )
            .Locked );

        Assert.DoesNotContain( s.Effects, effect => effect is CaptureScreen );
        Assert.False( copy.Cut );

        var empty = Scenario
            .Start( )
            .Key( TestKeys.CtrlC );

        Assert.Single( empty.Effects.OfType<CaptureScreen>( ) );
    }

    [Fact]
    public void PasteCreatesNewUnlockedIdsAtThePointerAndRepeatsWithAnOffsetAsOneStep( )
    {
        var s = Drawing( );
        var original = Assert.Single( s.Scene.Shapes );
        var payload = new PastedShapes( s.Scene.Id, [original with { Locked = true }], [], "copy-1" );
        s.Key( TestKeys.CtrlV );
        var read = Assert.Single( s.Effects.OfType<ReadPaste>( ) );
        s.Complete( read, payload );
        var first = s.Scene.Shapes[^1];
        Assert.NotEqual( original.Id, first.Id );
        Assert.False( first.Locked );
        Assert.Contains( first.Id, s.App.State.Selection );
        var firstCenter = s.App.State.Kinds.WorldBounds( first, s.App.State.ShapeContext ).Center;

        Assert.Equal( new Point2( 360, 250 ), firstCenter );
        Assert.Equal( 2, s.UndoCount );

        s
            .Key( TestKeys.CtrlV, false )
            .Key( TestKeys.CtrlV );

        var next = s
            .Effects.OfType<ReadPaste>( )
            .Last( );

        s.Complete( next, payload );
        var secondCenter = s.App.State.Kinds.WorldBounds( s.Scene.Shapes[^1], s.App.State.ShapeContext ).Center;

        Assert.Equal( new Point2( 372, 262 ), secondCenter );
        s.Command( CommandNames.Undo );
        Assert.Equal( 2, s.Scene.Shapes.Length );
    }

    [Fact]
    public void CutRemovesOnlyEditableShapesOnceAndFailedPublishingKeepsTheLocalCopy( )
    {
        var s = Drawing( )
            .Command( CommandNames.LockSelection );

        s
            .Command( CommandNames.EnterRectangleMode )
            .Press( 450, 250 )
            .Move( 490, 290 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        var selected = s.Scene.Shapes;
        s.Key( TestKeys.CtrlX );
        var copy = Assert.Single( s.Effects.OfType<CopyShapes>( ) );
        s.Complete( copy, new CopiedShapes( s.Scene.Id, selected, true, false ) );
        Assert.True( Assert.Single( s.Scene.Shapes )
            .Locked );

        Assert.Equal( 4, s.UndoCount );
        Assert.Contains( "inside Wayscriber", s.App.State.Notices.Text );
        Assert.Contains( "Skipped 1 locked", s.App.State.Notices.Text );
        s.Command( CommandNames.Undo );
        Assert.Equal( selected, s.Scene.Shapes );
    }

    [Fact]
    public void AChangedSceneOrInvalidPayloadCannotAcceptALatePaste( )
    {
        var s = Drawing( )
            .Key( TestKeys.CtrlV );

        var read = Assert.Single( s.Effects.OfType<ReadPaste>( ) );
        var payload = new PastedShapes( s.Scene.Id, s.Scene.Shapes, [], "copy-1" );
        s
            .Command( CommandNames.NewScene )
            .Complete( read, payload );

        Assert.Empty( s.Scene.Shapes );
        Assert.Equal( 0, s.UndoCount );
    }

    [Fact]
    public void CopyAsImageRequestsOnlyTheSelectedObjectsAndIncludesLockedObjects( )
    {
        var s = Drawing( )
            .Command( CommandNames.LockSelection )
            .Command( CommandNames.CopyShapesImage );

        var effect = Assert.Single( s.Effects.OfType<CopyShapes>( ) );
        Assert.True( effect.AsImage );
        Assert.False( effect.Cut );
        Assert.Equal( s.Scene.Shapes, effect.Shapes );
    }

    [Fact]
    public void PasteRenumbersCalloutsRegroupsObjectsAndKeepsTheImportedAssetForUndo( )
    {
        var s = Scenario.Start( );
        var id = new AssetId( new string( 'a', 64 ) );
        var group = GroupId.New( );
        Shape callout = new CalloutShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 0, 0 ), 0 ),
            Style = ToolSettings
                .Create( )
                .StyleFor( Tool.Callout ),
            Number = 8,
            Radius = 18,
            Group = group,
            Locked = true
        };

        Shape image = new ImageShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 40, 0 ), 0 ),
            Style = ToolSettings
                .Create( )
                .StyleFor( Tool.Image ),
            Asset = id,
            Size = new( 32, 32 ),
            Group = group,
            Locked = true
        };

        var asset = new PasteAsset( new( id, "image/png", 32, 32, 10 ), new byte[10] );
        s.Key( TestKeys.CtrlV );
        var operation = Assert.Single( s.Effects.OfType<ReadPaste>( ) ).Operation;

        s.Complete( operation, OperationCompletion.Of<ShapeClipboardResult>( new PastedShapes( s.Scene.Id, [callout, image], [asset], "callout-copy" ) ) );
        Assert.Equal( 1, s.UndoCount );
        var pastedCallout = Assert.IsType<CalloutShape>( s.Scene.Shapes[0] );
        Assert.Equal( 1, pastedCallout.Number );
        Assert.Equal( 2, s.Scene.NextCallout );
        Assert.NotEqual( group, pastedCallout.Group );
        Assert.Equal( pastedCallout.Group, s.Scene.Shapes[1].Group );
        Assert.All( s.Scene.Shapes, shape => Assert.False( shape.Locked ) );
        Assert.Contains( s.Effects, effect => effect is InstallImageAsset { Asset: var imported } && imported == id );
        s.Command( CommandNames.Undo );
        Assert.Empty( s.Scene.Shapes );
        Assert.Contains( id, s.Session.Document.Assets.Keys );
        s.Command( CommandNames.Redo );
        Assert.Equal( pastedCallout, s.Scene.Shapes[0] );
    }

    [Fact]
    public void ExplicitControlCBindingWinsAndCopyRemainsUsableAfterConfigReload( )
    {
        var s = Drawing( );
        s.App.ApplyConfiguration( new( ) );
        s.Key( TestKeys.CtrlC );
        Assert.Single( s.Effects.OfType<CopyShapes>( ) );
        var configured = new SharpMarker.Config.AppConfig
        {
            Keybindings = System.Collections.Immutable
                .ImmutableDictionary<SharpMarker.Config.CommandId, System.Collections.Immutable.ImmutableArray<string>>.Empty
                .Add( new( "edit.delete-selected" ), ["Ctrl+C"] )
        };

        var other = Drawing( );
        other.App.ApplyConfiguration( configured );
        other.Key( TestKeys.CtrlC );
        Assert.Empty( other.Scene.Shapes );
        Assert.Empty( other.Effects.OfType<CopyShapes>( ) );
    }

    [Fact]
    public void TheCompanionAndOverlayAgreeOnTheIntentionalCopyCaptureDefaults( )
    {
        var config = new SharpMarker.Config.AppConfig( );
        var catalog = new CommandCatalog( config, UiText.English.Commands, UiText.English.Drag );
        Assert.Empty( SharpMarker.Config.BindingValidation.Issues( config ) );
        Assert.Empty( catalog.BindingIssues );
        Assert.Equal( ["Ctrl+C", "Ctrl+Alt+C"], catalog.Get( CommandNames.CopyShapes )
            .Specification.DefaultBindings );

        Assert.Equal( ["copy_shapes", "capture_clipboard_full"], catalog
            .Matches( new KeyEvent( 0, KeyCode.C, "", true, false, Modifiers.Ctrl ) )
            .Select( command => command.Name ) );
    }

    private static Scenario Drawing( ) => Scenario
        .Start( )
        .Command( CommandNames.EnterRectangleMode )
        .Press( 300, 200 )
        .Move( 360, 250 )
        .Release( )
        .Command( CommandNames.EnterSelectMode )
        .Command( CommandNames.SelectAllObjects );
}
