using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Rendering;
using SharpMarker.Services.Images;
using SharpMarker.Services.Persistence;
using SkiaSharp;

namespace SharpMarker.Services.Tests;

public sealed class SanitizedCopyTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sharp-next-sanitized-" ).FullName;

    [Fact]
    public void CancellationDuringAssetAcquisitionStopsFlatteningBeforeAnyPixelsArePublished( )
    {
        using var stop = new CancellationTokenSource( );
        var session = Session.Create( );
        var id = new AssetId( new string( 'a', 64 ) );
        session = session with
        {
            Document = session.Document with
            {
                Scenes = [session.Document.Scenes[0] with { Background = new ImageBackground( id ) { Frame = new( 0, 0, 10, 10 ) } }],
                Assets = session.Document.Assets.Add( id, new( id, "image/png", 10, 10, 1 ) )
            }
        };

        Assert.ThrowsAny<OperationCanceledException>( ( ) => SanitizedCopyService.Prepare( session, new( 400, 300 ), _ =>
        {
            stop.Cancel( );

            return null;
        }, stop.Token ) );
    }

    /// <summary>A board that keeps its pages to itself is copied without them, so an image missing from one of them does not stop the copy.</summary>
    [Fact]
    public void ABoardThatKeepsItsPagesToItselfIsCopiedWithoutThem( )
    {
        var (session, _, _) = SessionStoreTests.ImageSession( );
        session = session with
        {
            Document = session.Document with
            {
                Boards = [.. session.Document.Boards.Select( board => board.Id == BoardId.Whiteboard ? board with { Persist = false } : board )]
            }
        };

        var copy = SanitizedCopyService.Prepare( session, new( 40, 30 ), _ => null, TestContext.Current.CancellationToken );

        Assert.Empty( copy.Session.Document.PagesOf( BoardId.Whiteboard ) );
        Assert.Single( copy.Session.Document.Scenes );
        Assert.Empty( copy.Session.Document.Assets.Keys.Intersect( session.Document.Assets.Keys ) );
    }

    [Theory]
    [InlineData( RedactionMode.Secure )]
    [InlineData( RedactionMode.BlackOut )]
    [InlineData( RedactionMode.Blur )]
    [InlineData( RedactionMode.Pixelate )]
    public void SanitizedRedactionsAreOpaqueAndDoNotLeakOriginalDetailThroughLegacyOpacity( RedactionMode mode )
    {
        var png = SharpMarker.TestSupport.ScenePngBuilder.Image( 64, 64, SharpMarker.TestSupport.PngColor.Rgba,
            ( x, _ ) => x % 2 == 0 ? new SKColor( 255, 0, 0, 255 ) : new SKColor( 0, 0, 255, 255 ) );

        var id = new AssetId( Convert.ToHexStringLower( System.Security.Cryptography.SHA256.HashData( png ) ) );
        var source = Session.Create( );
        var shape = new RedactionShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 0, 0 ), 0 ),
            Style = source.Tools.StyleFor( Tool.Redaction ) with { Opacity = 0 },
            Area = new( RedactionAreaKind.Rectangle, new( 64, 64 ) ),
            Mode = mode,
            Strength = 50
        };

        source = source with
        {
            Document = source.Document with
            {
                Scenes = [source.Document.Scenes[0] with { Background = new ImageBackground( id ) { Frame = new( 0, 0, 64, 64 ) }, Shapes = [shape] }],
                Assets = source.Document.Assets.Add( id, new( id, "image/png", 64, 64, png.Length ) )
            }
        };

        var copy = SanitizedCopyService.Prepare( source, new( 64, 64 ), asset => asset == id ? png : null, CancellationToken.None );
        using var pixels = SKBitmap.Decode( Assert.Single( copy.Assets )
            .Value );

        var frame = Assert.IsType<ImageBackground>( copy.Session.Document.Scenes[0].Background ).Frame!.Value;

        for ( var y = 10; y < 50; y++ )
        {
            var transitions = 0;
            for ( var x = 10; x < 50; x++ )
            {
                var pixel = pixels.GetPixel( ( int ) (x - frame.Left), ( int ) (y - frame.Top) );
                Assert.Equal( 255, pixel.Alpha );
                Assert.NotEqual( SKColors.Red, pixel );
                Assert.NotEqual( SKColors.Blue, pixel );
                if ( mode == RedactionMode.Secure )
                {
                    Assert.Equal( new SKColor( 28, 31, 38 ), pixel );
                }

                if ( mode == RedactionMode.BlackOut )
                {
                    Assert.Equal( SKColors.Black, pixel );
                }

                var neighbour = pixels.GetPixel( ( int ) (x + 1 - frame.Left), ( int ) (y - frame.Top) );
                if ( Math.Abs( pixel.Red - neighbour.Red ) > 3 || Math.Abs( pixel.Blue - neighbour.Blue ) > 3 )
                {
                    transitions++;
                }
            }

            // Pixel blocks may have edges; the original alternated at every one-pixel column.
            Assert.InRange( transitions, 0, 2 );
        }
    }

    [Fact]
    public void ARedactionAndItsDefaultsReplayAfterRestartInOneUndoStep( )
    {
        var source = Session.Create( );
        source = source with
        {
            Tools = source.Tools with { CurrentTool = Tool.Redaction, Redaction = new( RedactionMode.Pixelate, RedactionAreaKind.Ellipse, 43 ) }
        };

        var shape = new RedactionShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 30, 40 ), .25f ),
            Style = source.Tools.StyleFor( Tool.Redaction ),
            Area = new( RedactionAreaKind.Ellipse, new( 120, 80 ) ),
            Mode = RedactionMode.Pixelate,
            Strength = 43
        };

        var kinds = SharpMarker.Domain.Kinds.KindCatalog.Create( );
        var redacted = source.Document.Scenes[0] with { Shapes = [shape] };
        var changed = HistoryEdits.Commit( source, source.Document.ActiveScene, redacted, "Redaction", kinds );
        Assert.True( changed.Success );
        var loaded = SessionCodec.Decode( SessionCodec.Encode( changed.Value, 1, "Demo.assets", DateTimeOffset.UnixEpoch ) );
        using var restored = loaded.Value;
        Assert.True( loaded.Success );
        Assert.Equal( source.Tools.Redaction, restored!.Session.Tools.Redaction );
        Assert.Equal( shape, Assert.Single( restored.Session.Document.Scenes[0].Shapes ) );
        var undo = HistoryEdits.Undo( restored.Session, source.Document.ActiveScene, kinds );
        Assert.True( undo.Success );
        Assert.Empty( undo.Value.Document.Scenes[0].Shapes );
        Assert.IsType<InheritBackground>( undo.Value.Document.Scenes[0].Background );
        Assert.Equal( shape, Assert.Single( HistoryEdits
            .Redo( undo.Value, source.Document.ActiveScene, kinds )
            .Value.Document.Scenes[0].Shapes ) );
    }

    [Fact]
    public void NativeExportMatchesTheScreenDocumentWithProcessedAndAboveObjects( )
    {
        var source = Session.Create( );
        var scene = source.Document.Scenes[0] with
        {
            Background = new BoardBackground( new( 250, 250, 250 ) ),
            Shapes =
            [
                new RectangleShape
                {
                    Id = ShapeId.New( ),
                    Placement = new( new( 20, 20 ), 0 ),
                    Size = new( 120, 100 ),
                    Style = source.Tools.StyleFor( Tool.Rectangle ) with { Fill = new( 255, 0, 0 ) }
                },
                new RedactionShape
                {
                    Id = ShapeId.New( ),
                    Placement = new( new( 30, 30 ), .2f ),
                    Area = new( RedactionAreaKind.Rectangle, new( 80, 60 ) ),
                    Mode = RedactionMode.Secure,
                    Style = source.Tools.StyleFor( Tool.Redaction )
                },
                new RectangleShape
                {
                    Id = ShapeId.New( ),
                    Placement = new( new( 50, 50 ), 0 ),
                    Size = new( 20, 20 ),
                    Style = source.Tools.StyleFor( Tool.Rectangle ) with { Fill = new( 0, 255, 0 ) }
                }
            ]
        };

        var viewport = new Viewport( new( 200, 160 ) );
        var png = DocumentRaster.Render( scene, Backdrop.Of( BoardLook.Transparent, scene.Background ), viewport, 200, 160, _ => null,
            _ => null, stop: TestContext.Current.CancellationToken );

        using var exported = SKBitmap.Decode( png );
        using var screen = new SKBitmap( 200, 160, SKColorType.Bgra8888, SKAlphaType.Premul );
        using var text = new SkiaTextLayoutEngine( );
        using var composer = new FrameComposer( text );
        var nodes = scene
            .Shapes.Select( shape => new DisplayNode( new( NodeLayer.Document, "shape", 0, Shape: shape.Id ), default, NodeSpace.World, shape ) )
            .ToImmutableArray( );

        composer.Render( screen, [
            new( new( NodeLayer.Background, "scene", 0 ), new( 0, 0, 200, 160 ), NodeSpace.Screen, Backdrop.Of( BoardLook.Transparent, scene.Background ) ),
            new( new( NodeLayer.Document, "document", 0 ), default, NodeSpace.World, new DocumentVisual( nodes, null ) )
        ], viewport );

        Assert.Equal( screen.Bytes, exported.Bytes );
        Assert.Equal( new SKColor( 0, 255, 0 ), screen.GetPixel( 60, 60 ) );
    }

    [Fact]
    public void SanitizedCopyHasOnlyFlattenedLiveScenesAndNoOriginalAssetsOrHistory( )
    {
        var bytes = SharpMarker.TestSupport.ScenePngBuilder.Image( 10, 10, SharpMarker.TestSupport.PngColor.Rgba,
            ( x, _ ) => x < 5 ? SKColors.Red : SKColors.Blue );

        var id = new AssetId( Convert.ToHexStringLower( System.Security.Cryptography.SHA256.HashData( bytes ) ) );
        var source = Session.Create( );
        source = source with
        {
            Document = source.Document with
            {
                Scenes = [source.Document.Scenes[0] with { Background = new ImageBackground( id ) { Frame = new( 0, 0, 10, 10 ) } }],
                Assets = source.Document.Assets.Add( id, new( id, "image/png", 10, 10, bytes.Length ) )
            }
        };

        var scene = source.Document.Scenes[0];
        scene = scene with
        {
            Shapes =
            [
                new RedactionShape
                {
                    Id = ShapeId.New( ),
                    Placement = new( new( 1, 1 ), 0 ),
                    Style = source.Tools.StyleFor( Tool.Pen ),
                    Area = new( RedactionAreaKind.Rectangle, new( 2, 2 ) ),
                    Mode = RedactionMode.Secure
                }
            ]
        };

        source = source with
        {
            Document = source.Document with
            {
                Scenes = [scene, scene with { Id = SceneId.New( ), Name = "Shared" }],
                DeletedScenes = [new( scene with { Id = SceneId.New( ) }, 0, DateTimeOffset.UtcNow )]
            },
            Histories = source.Histories.SetItem( scene.Id, new( [new( "Edit", source.Document.Scenes[0], scene )], [] ) )
        };

        var original = source;
        var copy = SanitizedCopyService.Prepare( source, new( 8, 8 ), asset => asset == id ? bytes : null, CancellationToken.None );
        Assert.Same( original, source );
        Assert.NotEqual( source.Info.Id, copy.Session.Info.Id );
        Assert.Equal( 2, copy.Session.Document.Scenes.Length );
        Assert.Empty( copy.Session.Document.DeletedScenes );
        Assert.DoesNotContain( id, copy.Session.Document.Assets.Keys );
        Assert.All( copy.Session.Histories.Values, history =>
        {
            Assert.Empty( history.Undo );
            Assert.Empty( history.Redo );
        } );

        foreach ( var flattened in copy.Session.Document.Scenes )
        {
            Assert.Empty( flattened.Shapes );
            var background = Assert.IsType<ImageBackground>( flattened.Background );
            Assert.NotNull( background.Frame );
            using var decoded = SKBitmap.Decode( copy.Assets[background.Asset] );
            Assert.NotNull( decoded );
            var viewport = new Viewport( new( background.Frame.Value.Width, background.Frame.Value.Height ) )
            {
                Pan = new( -background.Frame.Value.Left, -background.Frame.Value.Top )
            };

            var expected = DocumentRaster.Render( scene, Backdrop.Of( BoardLook.Transparent, scene.Background ), viewport, decoded.Width, decoded.Height,
                asset => asset == id ? bytes : null, asset => source.Document.Assets.GetValueOrDefault( asset ), stop: TestContext.Current.CancellationToken );

            using var rendered = SKBitmap.Decode( expected );
            Assert.Equal( rendered.Bytes, decoded.Bytes );
        }
    }

    [Fact]
    public void SanitizedPublicationIsPrivateAndASecondDestinationCannotOverwriteTheOriginal( )
    {
        var source = Session.Create( );
        var copy = SanitizedCopyService.Prepare( source, new( 8, 8 ), _ => null, CancellationToken.None );
        var path = Path.Combine( _root, "Sanitized.wayscriber" );
        var saved = new SessionOperations( ).Create( path, initial: copy.Session, newAssets: copy.Assets );
        using var state = saved.Active?.Value;
        Assert.True( saved.Success );
        if ( OperatingSystem.IsWindows( ) )
        {
            return;
        }

        Assert.Equal( UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode( path ) );
        foreach ( var asset in Directory.EnumerateFiles( Path.Combine( _root, state!.AssetsDir ) ) )
        {
            Assert.Equal( UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode( asset ) );
        }

        Assert.False( new SessionOperations( ).Create( path, initial: copy.Session, newAssets: copy.Assets )
            .Success );
    }

    [Fact]
    public void CancellationAndMissingImageRefuseBeforePublishingAnyCopy( )
    {
        using var stop = new CancellationTokenSource( );
        stop.Cancel( );
        Assert.Throws<OperationCanceledException>( ( ) => SanitizedCopyService.Prepare( Session.Create( ), new( 8, 8 ), _ => null, stop.Token ) );
        var (source, _, _) = SessionStoreTests.ImageSession( );
        Assert.Throws<InvalidOperationException>( ( ) => SanitizedCopyService.Prepare( source, new( 8, 8 ), _ => null, CancellationToken.None ) );
        Assert.Empty( Directory.EnumerateFiles( _root ) );
    }

    [Theory]
    [InlineData( "asset" )]
    [InlineData( "document" )]
    public void InterruptedSanitizedPublicationPreservesTheSourceAndCanBeRetried( string stage )
    {
        var source = Session.Create( );
        var copy = SanitizedCopyService.Prepare( source, new( 8, 8 ), _ => null, CancellationToken.None );
        var path = Path.Combine( _root, "Copy.wayscriber" );
        var durable = SharpMarker.Config.Storage.FileOperations.Durable;
        var files = durable with
        {
            Move = ( from, to, replace ) =>
            {
                if ( stage == "document" && to == path ||
                     stage == "asset" &&
                     Path.GetFileName( to )
                         .Length ==
                     64 &&
                     Path
                         .GetFileName( to )
                         .All( char.IsAsciiHexDigit ) )
                {
                    throw new IOException( "Interrupted publication" );
                }

                durable.Move( from, to, replace );
            }
        };

        Assert.False( new SessionOperations( files ).Create( path, initial: copy.Session, newAssets: copy.Assets )
            .Success );

        Assert.False( File.Exists( path ) );
        Assert.Empty( source.Document.Assets );
        var retried = new SessionOperations( ).Create( path, initial: copy.Session, newAssets: copy.Assets );
        using var restored = retried.Active?.Value;
        Assert.True( retried.Success );
        Assert.NotEqual( source.Info.Id, restored!.Session.Info.Id );
    }

    [Fact]
    public void TransparentPixelsOutsideOpaqueRedactionsStayTransparentInTheCopy( )
    {
        var source = Session.Create( );
        var shape = new RedactionShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 2, 2 ), 0 ),
            Style = source.Tools.StyleFor( Tool.Pen ),
            Area = new( RedactionAreaKind.Rectangle, new( 4, 4 ) ),
            Mode = RedactionMode.BlackOut
        };

        source = source with { Document = source.Document with { Scenes = [source.Document.Scenes[0] with { Shapes = [shape] }] } };
        var copy = SanitizedCopyService.Prepare( source, new( 10, 10 ), _ => null, CancellationToken.None );
        var image = Assert.IsType<ImageBackground>( copy.Session.Document.Scenes[0].Background );
        Assert.Equal( 0, image.Underlay!.Value.A );
        using var pixels = SKBitmap.Decode( copy.Assets[image.Asset] );
        Assert.Equal( 0, pixels.GetPixel( 0, 0 )
            .Alpha );

        Assert.Equal( SKColors.Black, pixels.GetPixel( 4, 4 ) );
    }

    public void Dispose( ) => Directory.Delete( _root, true );
}
