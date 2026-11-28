using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class ShapeLimitTests
{
    [Theory]
    [InlineData( false, false )]
    [InlineData( false, true )]
    [InlineData( true, false )]
    [InlineData( true, true )]
    public void DeferredDuplicateSelectsOnlyItsOwnCopyAfterPublication( bool captureSucceeds, bool lowerLimit )
    {
        var initial = Scenario.StartCanvas( );
        var redaction = new RedactionShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 200, 200 ), 0 ),
            Style = initial.Session.Tools.StyleFor( Tool.Redaction ),
            Area = new( RedactionAreaKind.Rectangle, new( 30, 30 ) ),
            Mode = RedactionMode.Blur,
            Strength = 10
        };

        var session = initial.Session with
        {
            Document = initial.Session.Document with { Scenes = [initial.Scene with { Shapes = [redaction] }] }
        };

        var s = Scenario.StartCanvas( new AppConfig { Session = new( ) { MaxShapesPerPage = 3 } }, session );
        s.Command( CommandNames.EnterSelectMode ).Command( CommandNames.SelectAllObjects ).Command( CommandNames.DuplicateSelected );
        Assert.Equal( redaction.Id, Assert.Single( s.App.State.Selection ) );
        var capture = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        Draw( s, 500 );
        s.Command( CommandNames.EnterSelectMode ).Command( CommandNames.SelectAllObjects );
        if ( lowerLimit )
        {
            LowerLimit( s, 2 );
        }

        var before = s.Session;
        if ( captureSucceeds )
        {
            s.Complete( capture, new FrozenCaptured( s.Scene.Id, new( new( new string( 'c', 64 ) ), true ), new byte[] { 1 } ) );
        }
        else
        {
            s.Complete( capture, OperationCompletion<FrozenCaptured>.Failed( "Capture failed" ) );
        }

        Assert.Equal( 3, s.Scene.Shapes.Length );
        var copy = Assert.Single( s.Scene.Shapes.Where( shape => !before.Document.Active.Shapes.Any( original => original.Id == shape.Id ) ) );
        Assert.Equal( copy.Id, Assert.Single( s.App.State.Selection ) );
        AssertNoLimitRefusal( s );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void RefusedImageOrPdfImportKeepsNavigationSelectionAndAssets( bool pdf )
    {
        var s = Scenario.StartCanvas( session: SessionWithFreePages( 1 ) );
        Draw( s, 300 );
        s.Command( pdf ? CommandNames.ImportPdf : CommandNames.ImportImageScene );
        var request = Assert.Single( s.Effects.OfType<OperationRequest>( ) );
        s.Command( CommandNames.NewScene );
        Draw( s, 300 );
        s.Command( CommandNames.EnterSelectMode ).Command( CommandNames.SelectAllObjects );
        var session = s.Session;
        var selection = s.App.State.Selection;
        var asset = new AssetInfo( new( new string( 'b', 64 ) ), "image/png", 10, 10, 1 );
        var image = new ImportedImage( asset, new byte[] { 1 }, "Imported" );
        s.Effects.Clear( );
        if ( pdf )
        {
            s.Complete( Assert.IsType<ImportPdfFile>( request ), new ImportedPdf( "Imported", [image], 0 ) );
        }
        else
        {
            s.Complete( Assert.IsType<OpenFileDialog>( request ), image );
        }

        Assert.Same( session, s.Session );
        Assert.Equal( selection, s.App.State.Selection );
        Assert.DoesNotContain( s.Effects, effect => effect is InstallImageAsset );
        Assert.Single( s.Effects.OfType<ReleaseOperationResult>( ) );
        Assert.Equal( ActivityState.Failed, s.App.State.Operations.History[0].State );
        Assert.Contains( pdf ? "budget" : "limit", s.DisplayText( ), StringComparison.Ordinal );
    }

    [Theory]
    [InlineData( false, false )]
    [InlineData( false, true )]
    [InlineData( true, false )]
    [InlineData( true, true )]
    public void DeferredPasteInstallsAssetsAndSelectsAfterItsAdmittedPublication( bool captureSucceeds, bool pageFills )
    {
        var s = Scenario.StartCanvas( new AppConfig { Session = new( ) { MaxShapesPerPage = 2 } } );
        var asset = new AssetInfo( new( new string( 'b', 64 ) ), "image/png", 10, 10, 1 );
        var image = new ImageShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = s.Session.Tools.StyleFor( Tool.Image ),
            Size = new( 10, 10 ),
            Asset = asset.Id
        };

        var redaction = new RedactionShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 20, 20 ), 0 ),
            Style = s.Session.Tools.StyleFor( Tool.Redaction ),
            Area = new( RedactionAreaKind.Rectangle, new( 30, 30 ) ),
            Mode = RedactionMode.Blur,
            Strength = 10
        };

        s.Command( CommandNames.PasteShapes );
        var paste = Assert.Single( s.Effects.OfType<ReadPaste>( ) );
        s.Complete( paste, new PastedShapes( s.Scene.Id, [image, redaction], [new( asset, new byte[] { 1 } )], "redacted image" ) );
        var capture = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        Assert.DoesNotContain( s.Effects, effect => effect is InstallImageAsset );
        Assert.Equal( paste.Operation, s.App.State.Operations.History[1].Id );
        Assert.Equal( ActivityState.Running, s.App.State.Operations.History[1].State );
        Assert.Null( s.App.State.Operations.History[1].Ended );

        if ( pageFills )
        {
            Draw( s, 300 );
            s.Command( CommandNames.EnterSelectMode ).Command( CommandNames.SelectAllObjects );
            s.Command( CommandNames.ZoomIn );
            Assert.True( s.App.State.Operations.IsBusy( OperationSlot.ZoomFreeze ) );
        }

        s.Effects.Clear( );
        if ( captureSucceeds )
        {
            s.Complete( capture, new FrozenCaptured( s.Scene.Id, new( new( new string( 'c', 64 ) ), true ), new byte[] { 1 } ) );
        }
        else
        {
            s.Complete( capture, OperationCompletion<FrozenCaptured>.Failed( "Capture failed" ) );
        }

        Assert.Equal( pageFills ? 3 : 2, s.Scene.Shapes.Length );
        Assert.Equal( 2, s.App.State.Selection.Length );
        Assert.Equal( asset.Id, Assert.Single( s.Effects.OfType<InstallImageAsset>( ) ).Asset );
        Assert.Contains( asset.Id, s.Session.Document.Assets.Keys );
        Assert.Equal( ActivityState.Done, ActivityFor( s, paste.Operation ).State );
        AssertNoLimitRefusal( s );
    }
}
