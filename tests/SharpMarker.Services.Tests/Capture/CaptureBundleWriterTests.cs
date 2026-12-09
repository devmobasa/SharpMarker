using System.Collections.Immutable;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.Json;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Localization;
using SharpMarker.Rendering;
using SharpMarker.Services.Capture;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Services.Tests;

public sealed partial class CaptureBundleWriterTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory( "sm-question-" );

    private static readonly DateTimeOffset BundleNow = new( 2026, 12, 9, 12, 0, 0, TimeSpan.Zero );

    [Fact]
    public void AProblemReportAddsDiagnosticsBeforeTheExistingReadyMarker( )
    {
        var desktop = FakeDesktopCapture.Solid( 200, 160, 255, 0, 0 );
        var writes = new List<string>( );
        var files = SharpMarker.Config.Storage.FileOperations.Exports;
        var tracked = files with
        {
            WriteNewFile = ( path, write ) =>
            {
                writes.Add( Path.GetFileName( path ) );
                files.WriteNewFile( path, write );
            }
        };
        var details = new CaptureReportDetails( "debug info", "recent refusal" );
        var profile = Path.Combine( _root.FullName, "$HOME", "profile" );

        var bundle = new CaptureBundleWriter( BundleNow, tracked ).Save( profile, "Report a problem", desktop, Sample( ), new( new( 100, 80 ) ), null,
            _ => null, UiText.English.Capture, TestContext.Current.CancellationToken, diagnostics: details, directoryResolved: true );

        Assert.Equal( Path.Combine( profile, "problem-reports" ), Path.GetDirectoryName( bundle.Bundle ) );
        Assert.Equal( ["image.png", "marks.json", "summary.md", "debug-info.txt", "refusals.txt", "ready"], writes );
        Assert.Equal( details.DebugInfo, File.ReadAllText( Path.Combine( bundle.Bundle, "debug-info.txt" ) ) );
        Assert.Equal( details.Refusals, File.ReadAllText( Path.Combine( bundle.Bundle, "refusals.txt" ) ) );
        Assert.False( File.Exists( Path.Combine( bundle.Bundle, "log-tail.txt" ) ) );
        Assert.StartsWith( "Report a problem", File.ReadAllText( Path.Combine( bundle.Bundle, "summary.md" ) ) );
    }

    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void AProblemReportUsesTheBoardOrFrozenDesktopTheUserCanSee( bool board )
    {
        var desktop = FakeDesktopCapture.Solid( 200, 160, 255, 0, 0 );
        var frozen = new AssetId( new string( 'b', 64 ) );
        var visible = CapturePixels.Png( FakeDesktopCapture.Solid( 200, 160, 0, 0, 255 ) );
        var session = Session.Create( start: board ? BoardId.Whiteboard : BoardId.Overlay );
        var view = new Viewport( new( 100, 80 ) ) { Frozen = board ? null : new( frozen, true ) };
        var details = new CaptureReportDetails( "debug info", "recent refusal" );

        var bundle = new CaptureBundleWriter( BundleNow ).Save( Folder( ), "Report a problem", desktop, session, view, null, _ => visible,
            UiText.English.Capture, TestContext.Current.CancellationToken, diagnostics: details );

        using var image = SKBitmap.Decode( bundle.Image );
        var color = BoardColors.Whiteboard;
        var expected = board ? new SKColor( color.R, color.G, color.B ) : SKColors.Red;

        Assert.Equal( expected, image.GetPixel( 100, 80 ) );
    }

    [Theory]
    [InlineData( RedactionMode.BlackOut )]
    [InlineData( RedactionMode.Blur )]
    [InlineData( RedactionMode.Pixelate )]
    public void AProblemReportKeepsRedactedPixelsAndOmitsCoveredText( RedactionMode mode )
    {
        var desktop = FakeDesktopCapture.Solid( 200, 160, 255, 0, 0 );
        var session = Sample( );
        var scene = session.Document.Active;
        var note = StickyNotes.Create( session.Tools, StickyNotes.DefaultColor ) with
        {
            Text = "visible note",
            TextStyle = session.Tools.Text with { Size = 6, Background = StickyNotes.DefaultColor },
            WrapWidth = 29,
            Placement = new( new( 109, 38 ), 0 )
        };
        var cover = new RedactionShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 145, 15 ), 0 ),
            Area = new( RedactionAreaKind.Rectangle, new( 55, 40 ) ),
            Mode = mode,
            Style = session.Tools.StyleFor( Tool.Redaction )
        };
        var snapshot = session with { Document = session.Document with { Scenes = [scene with { Shapes = [.. scene.Shapes, note, cover] }] } };
        var view = new Viewport( new( 100, 80 ) ) { SurfaceOffset = new( 100, 0 ) };
        var details = new CaptureReportDetails( "debug info", "recent refusal" );

        var bundle = new CaptureBundleWriter( BundleNow ).Save( Folder( ), "Report a problem", desktop, snapshot, view, null, _ => null,
            UiText.English.Capture, TestContext.Current.CancellationToken, diagnostics: details );

        var marks = File.ReadAllText( bundle.Marks );
        var summary = File.ReadAllText( Path.Combine( bundle.Bundle, "summary.md" ) );
        using var image = SKBitmap.Decode( bundle.Image );
        Assert.DoesNotContain( "wrong", marks );
        Assert.DoesNotContain( "wrong", summary );
        Assert.Contains( "visible note", marks );
        Assert.Contains( "visible note", summary );
        Assert.False( File.Exists( Path.Combine( bundle.Bundle, "image-clean.png" ) ) );
        Assert.Equal( mode == RedactionMode.BlackOut ? SKColors.Black : new SKColor( 28, 31, 38 ), image.GetPixel( 185, 80 ) );
    }

    [Fact]
    public void TheSameCropContainsOnlyDesktopPixelsAndCommittedMarks( )
    {
        var desktop = FakeDesktopCapture.Solid( 200, 160, 255, 0, 0 );
        var session = Sample( );
        var viewport = new Viewport( new( 100, 80 ) ) { SurfaceOffset = new( 100, 0 ) };

        var bundle = new CaptureBundleWriter( BundleNow ).Save( Folder( ), "Which button?", desktop, session, viewport, new( 10, 10, 80, 70 ), _ => null,
            UiText.English.Capture, TestContext.Current.CancellationToken );

        Assert.Equal( Path.Combine( _root.FullName, "capture-bundles" ), Path.GetDirectoryName( bundle.Bundle ) );
        Assert.True( File.Exists( Path.Combine( bundle.Bundle, "ready" ) ) );
        using var clean = SKBitmap.Decode( Path.Combine( bundle.Bundle, "image-clean.png" ) );
        using var image = SKBitmap.Decode( bundle.Image );
        Assert.Equal( (140, 120), (clean.Width, clean.Height) );
        Assert.Equal( (clean.Width, clean.Height), (image.Width, image.Height) );
        Assert.All( clean.Pixels, pixel => Assert.Equal( SKColors.Blue, pixel ) );
        Assert.Equal( SKColors.Red, image.GetPixel( 56, 56 ) );
        // The offscreen writer has only the scene and raw desktop. Toolbar, notice and palette areas stay desktop pixels.
        Assert.Equal( SKColors.Blue, image.GetPixel( 0, 0 ) );
        Assert.Equal( SKColors.Blue, image.GetPixel( 139, 0 ) );
        Assert.Equal( SKColors.Blue, image.GetPixel( 139, 119 ) );

        using var manifest = JsonDocument.Parse( File.ReadAllBytes( bundle.Marks ) );
        Assert.Equal( 1, manifest.RootElement.GetProperty( "formatVersion" ).GetInt32( ) );
        var marks = manifest.RootElement.GetProperty( "marks" );
        Assert.Equal( 4, marks.GetArrayLength( ) );
        Assert.Equal( 1, marks[0].GetProperty( "number" ).GetInt32( ) );
        Assert.Equal( "rectangle", marks[0].GetProperty( "kind" ).GetString( ) );
        Assert.Equal( "#FF0000", marks[0].GetProperty( "color" ).GetString( ) );
        var left = marks[0].GetProperty( "pixels" ).GetProperty( "left" ).GetSingle( );
        Assert.InRange( left, 39, 40 );
        Assert.Equal( left / image.Width, marks[0].GetProperty( "fractions" ).GetProperty( "left" ).GetSingle( ) );
        Assert.Equal( "wrong\ncolor", marks[1].GetProperty( "text" ).GetString( ) );
        Assert.Equal( 7, marks[2].GetProperty( "callout" ).GetInt32( ) );
        Assert.Equal( 1, marks[3].GetProperty( "arrowTarget" ).GetInt32( ) );

        var summary = File.ReadAllText( Path.Combine( bundle.Bundle, "summary.md" ) );
        Assert.StartsWith( "Which button?\n", summary );
        Assert.Contains( "Open image.png first", summary, StringComparison.Ordinal );
        Assert.Contains( "#4 arrow", summary, StringComparison.Ordinal );
        Assert.Contains( "→ #1", summary, StringComparison.Ordinal );
    }

    [Theory]
    [InlineData( 1366, 768, 1093, 614 )]
    [InlineData( 2256, 1504, 902, 602 )]
    public void AFractionalScaleCropUsesTheSameVerticalBoundsAsTheInk( int width, int height, int logicalWidth, int logicalHeight )
    {
        var desktop = FakeDesktopCapture.Solid( width, height, 255, 0, 0 );
        var logical = new Size2( logicalWidth, logicalHeight );
        var region = new Rect2( 90, logicalHeight - 62, 200, logicalHeight - 4 );
        var output = new CaptureGeometry( null, 0, 0, logicalWidth, logicalHeight, width, height );
        var crop = Assert.IsType<PixelCrop>( PixelCrop.FromOutputRegion( output, region, desktop.Width, desktop.Height ) );
        var original = Sample( );
        var box = Assert.IsType<RectangleShape>( original.Document.Active.Shapes[0] ) with { Placement = new( new( 130, logicalHeight - 34 ), 0 ) };
        var scene = original.Document.Active with { Shapes = [box] };
        var snapshot = original with { Document = original.Document with { Scenes = [scene] } };

        var bundle = new CaptureBundleWriter( BundleNow ).Save( Folder( ), "Which button?", desktop, snapshot, new( logical ), region, _ => null,
            UiText.English.Capture, TestContext.Current.CancellationToken, antialiasing: false );

        using var manifest = JsonDocument.Parse( File.ReadAllBytes( bundle.Marks ) );
        var top = manifest.RootElement.GetProperty( "marks" )[0].GetProperty( "pixels" ).GetProperty( "top" ).GetSingle( );
        using var layout = new SkiaTextLayoutEngine( );
        var kinds = KindCatalog.Create( );
        var bounds = kinds.WorldBounds( box, new( layout, static _ => null ) );
        Assert.Equal( bounds.Top * height / logicalHeight - crop.Top, top, precision: 3 );

        using var image = SKBitmap.Decode( bundle.Image );
        var column = ( int ) (bounds.Center.X * width / logicalWidth) - crop.Left;
        var firstInk = Enumerable
            .Range( 0, image.Height )
            .First( row => image.GetPixel( column, row ) == SKColors.Red );

        Assert.Equal( (crop.Width, crop.Height), (image.Width, image.Height) );
        Assert.InRange( ( int ) MathF.Floor( top ), firstInk - 1, firstInk + 1 );
    }

    [Fact]
    public void SavingABundleCollectsAbandonedStagingAndKeepsPublishedBundles( )
    {
        var root = Directory.CreateDirectory( Path.Combine( _root.FullName, "capture-bundles" ) );
        var stale = WriteBundleFixture( root.FullName, ".0123456789abcdef0123456789abcdef", BundleNow.AddDays( -2 ) );
        var fresh = WriteBundleFixture( root.FullName, ".456789abcdef0123456789abcdef0123", BundleNow.AddHours( -1 ) );
        var published = WriteBundleFixture( root.FullName, "89abcdef0123456789abcdef01234567", BundleNow.AddDays( -2 ) );
        var desktop = FakeDesktopCapture.Solid( 100, 80, 255, 0, 0 );

        var bundle = new CaptureBundleWriter( BundleNow ).Save( Folder( ), "Which button?", desktop, Sample( ),
            new( new( 100, 80 ) ), null, _ => null, UiText.English.Capture, TestContext.Current.CancellationToken );

        Assert.False( Directory.Exists( stale ) );
        Assert.True( File.Exists( Path.Combine( fresh, "image-clean.png" ) ) );
        Assert.True( File.Exists( Path.Combine( published, "ready" ) ) );
        Assert.True( File.Exists( Path.Combine( bundle.Bundle, "ready" ) ) );
    }

    [Fact]
    public async Task ABundleWriterKeepsItsStageWhileAnotherWriterCollectsOldStages( )
    {
        var stop = TestContext.Current.CancellationToken;
        var guard = TimeSpan.FromSeconds( TestTimeouts.HandshakeGuardSeconds );
        var time = new ManualTimeProvider( utcNow: BundleNow );
        var staged = new TaskCompletionSource<string>( TaskCreationOptions.RunContinuationsAsynchronously );
        var waiting = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        using var publish = new ManualResetEventSlim( );
        var files = FileOperations.PrivateExports;
        var first = new CaptureBundleWriter( time.GetUtcNow( ), files with { WriteNewFile = PauseAtReady } );
        var folder = Folder( );
        var desktop = FakeDesktopCapture.Solid( 100, 80, 255, 0, 0 );
        var view = new Viewport( new( 100, 80 ) );
        var text = UiText.English.Capture;

        var saving = Task.Run( ( ) => first.Save( folder, "First question", desktop, Sample( ), view, null, _ => null, text, stop ), stop );

        Task<CaptureBundle>? collecting = null;
        try
        {
            var ready = await staged.Task.WaitAsync( guard, stop );
            Directory.SetLastWriteTimeUtc( Path.GetDirectoryName( ready )!, time.GetUtcNow( ).UtcDateTime );
            time.Advance( TimeSpan.FromDays( 2 ) );
            var next = new CaptureBundleWriter( time.GetUtcNow( ), files with { LockContended = ( ) => waiting.TrySetResult( ), LockRetryBudget = guard } );
            collecting = Task.Run( ( ) => next.Save( folder, "Second question", desktop, Sample( ), view, null, _ => null, text, stop ), stop );

            var reached = await Task.WhenAny( waiting.Task, collecting ).WaitAsync( guard, stop );

            Assert.Same( waiting.Task, reached );
            Assert.True( File.Exists( ready ) );
        }
        finally
        {
            publish.Set( );
            var saved = await saving.WaitAsync( guard, stop );
            Assert.True( File.Exists( Path.Combine( saved.Bundle, "ready" ) ) );
            if ( collecting is not null )
            {
                var collected = await collecting.WaitAsync( guard, stop );
                Assert.True( File.Exists( Path.Combine( collected.Bundle, "ready" ) ) );
            }
        }

        void PauseAtReady( string path, Action<Stream> write )
        {
            files.WriteNewFile( path, write );
            if ( Path.GetFileName( path ) == "ready" )
            {
                staged.SetResult( path );
                publish.Wait( stop );
            }
        }
    }

    private static string WriteBundleFixture( string root, string name, DateTimeOffset written )
    {
        var path = Directory.CreateDirectory( Path.Combine( root, name ) ).FullName;
        File.WriteAllBytes( Path.Combine( path, "image-clean.png" ), [1] );
        File.WriteAllBytes( Path.Combine( path, "ready" ), [] );
        Directory.SetLastWriteTimeUtc( path, written.UtcDateTime );

        return path;
    }

    [Fact]
    public void CancellationBeforePublicationLeavesNoBundle( )
    {
        var desktop = FakeDesktopCapture.Solid( 100, 80, 255, 0, 0 );

        Assert.Throws<OperationCanceledException>( ( ) => new CaptureBundleWriter( BundleNow ).Save( Folder( ), "Which button?", desktop, Sample( ),
            new( new( 100, 80 ) ), null, _ => null, UiText.English.Capture, new( true ) ) );

        Assert.Empty( _root.EnumerateFileSystemInfos( ) );
    }

    [Fact]
    public void TheManifestAndSummaryKeepDrawingOrderAcrossLayerChanges( )
    {
        var original = Sample( );
        var shapes = original.Document.Active.Shapes;
        var drawingOrder = shapes
            .Select( shape => shape.Id )
            .ToImmutableArray( );

        var scene = original.Document.Active with { Shapes = [.. shapes.Reverse( )] };
        var reordered = original with { Document = original.Document with { Scenes = [scene] } };
        var desktop = FakeDesktopCapture.Solid( 200, 160, 255, 0, 0 );
        var view = new Viewport( new( 100, 80 ) ) { SurfaceOffset = new( 100, 0 ) };

        var bundle = new CaptureBundleWriter( BundleNow ).Save( Folder( ), "Which button?", desktop, reordered, view, null, _ => null,
            UiText.English.Capture, TestContext.Current.CancellationToken, drawingOrder: drawingOrder );

        using var manifest = JsonDocument.Parse( File.ReadAllBytes( bundle.Marks ) );
        var marks = manifest.RootElement.GetProperty( "marks" );
        Assert.Equal( "rectangle", marks[0].GetProperty( "kind" ).GetString( ) );
        Assert.Equal( 1, marks[3].GetProperty( "arrowTarget" ).GetInt32( ) );
        Assert.Contains( "#1 rectangle", File.ReadAllText( Path.Combine( bundle.Bundle, "summary.md" ) ), StringComparison.Ordinal );
    }

    [Fact]
    public void ATightCropKeepsPlacedBadgesAndListsMarksWhoseBadgesDoNotFit( )
    {
        const int PlacedMarks = 2;
        const int CrowdedMarks = 5;
        var capture = FakeDesktopCapture.Solid( 25, 20, 255, 0, 0 );
        var original = Session.Create( );
        var ink = new Rgba( 0, 0, 255 );
        var box = new RectangleShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 0, 0 ), 0 ),
            Size = new( 4, 4 ),
            Style = original.Tools.StyleFor( Tool.Rectangle ) with { Stroke = ink, Fill = ink, Width = 1 }
        };

        var placed = Save( PlacedMarks );
        var crowded = Save( CrowdedMarks );

        using var image = SKBitmap.Decode( placed.Image );
        using var overflow = SKBitmap.Decode( crowded.Image );
        Assert.Equal( SKColors.Black, image.GetPixel( 1, 1 ) );
        Assert.Equal( SKColors.Black, image.GetPixel( 24, 1 ) );
        Assert.Equal( image.Pixels, overflow.Pixels );

        using var manifest = JsonDocument.Parse( File.ReadAllBytes( crowded.Marks ) );
        var marks = manifest.RootElement.GetProperty( "marks" );
        Assert.Equal( CrowdedMarks, crowded.MarkCount );
        Assert.Equal( CrowdedMarks, marks.GetArrayLength( ) );
        Assert.Equal( CrowdedMarks, marks[CrowdedMarks - 1].GetProperty( "number" ).GetInt32( ) );
        Assert.Contains( "#5 rectangle", File.ReadAllText( Path.Combine( crowded.Bundle, "summary.md" ) ), StringComparison.Ordinal );

        CaptureBundle Save( int count )
        {
            var shapes = Enumerable
                .Range( 0, count )
                .Select( _ => box with { Id = ShapeId.New( ) } );

            var scene = original.Document.Active with { Shapes = [.. shapes] };
            var snapshot = original with { Document = original.Document with { Scenes = [scene] } };
            var view = new Viewport( new( capture.Width, capture.Height ) );

            return new CaptureBundleWriter( BundleNow ).Save( Folder( ), "Which button?", capture, snapshot, view, null, _ => null, UiText.English.Capture,
                TestContext.Current.CancellationToken, antialiasing: false );
        }
    }

    [Fact]
    public void AFailedWriteNeverLeavesAReadyBundle( )
    {
        var desktop = FakeDesktopCapture.Solid( 200, 160, 255, 0, 0 );
        var writes = new List<string>( );
        var files = SharpMarker.Config.Storage.FileOperations.Exports;
        var broken = files with
        {
            WriteNewFile = ( path, write ) =>
        {
            writes.Add( Path.GetFileName( path ) );
            if ( writes.Count == 4 )
            {
                throw new IOException( "Disk full" );
            }

            files.WriteNewFile( path, write );
        }
        };

        Assert.Throws<IOException>( ( ) => new CaptureBundleWriter( BundleNow, broken ).Save( Folder( ), "Which button?", desktop, Sample( ),
            new( new( 100, 80 ) ) { SurfaceOffset = new( 100, 0 ) }, null, _ => null, UiText.English.Capture, TestContext.Current.CancellationToken ) );

        Assert.Equal( ["image.png", "image-clean.png", "marks.json", "summary.md"], writes );
        Assert.Empty( BundleEntries( ) );
    }

    [Fact]
    public void CancelingAsTheReadyMarkerIsWrittenLeavesNoPublishedBundle( )
    {
        using var stop = new CancellationTokenSource( );
        var desktop = FakeDesktopCapture.Solid( 200, 160, 255, 0, 0 );
        var files = SharpMarker.Config.Storage.FileOperations.Exports;
        var writer = new CaptureBundleWriter( BundleNow, files with { WriteNewFile = WriteAndCancelAtReady } );

        Assert.Throws<OperationCanceledException>( ( ) => writer.Save( Folder( ), "Which button?", desktop, Sample( ),
            new( new( 100, 80 ) ) { SurfaceOffset = new( 100, 0 ) }, null, _ => null, UiText.English.Capture, stop.Token ) );

        Assert.Empty( BundleEntries( ) );

        void WriteAndCancelAtReady( string path, Action<Stream> write )
        {
            files.WriteNewFile( path, write );
            if ( Path.GetFileName( path ) == "ready" )
            {
                stop.Cancel( );
            }
        }
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    [Trait( "Category", "Windows" )]
    [SupportedOSPlatform( "windows" )]
    public void AWindowsBundleDoesNotInheritReadAccessFromASharedFolder( bool report )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test checks Windows access rules." );

        var everyone = new SecurityIdentifier( WellKnownSidType.WorldSid, null );
        var shared = _root.GetAccessControl( AccessControlSections.Access );
        shared.AddAccessRule( new FileSystemAccessRule( everyone, FileSystemRights.ReadAndExecute,
            InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow ) );

        _root.SetAccessControl( shared );

        var desktop = FakeDesktopCapture.Solid( 200, 160, 255, 0, 0 );
        var details = report ? new CaptureReportDetails( "debug info", "recent refusal" ) : null;
        var view = new Viewport( new( 100, 80 ) ) { SurfaceOffset = new( 100, 0 ) };

        var bundle = new CaptureBundleWriter( BundleNow ).Save( Folder( ), "Which button?", desktop, Sample( ), view, null, _ => null,
            UiText.English.Capture, TestContext.Current.CancellationToken, diagnostics: details );

        var folderAcl = new DirectoryInfo( bundle.Bundle ).GetAccessControl( AccessControlSections.Access );
        var image = report ? bundle.Image : Path.Combine( bundle.Bundle, "image-clean.png" );
        var imageAcl = new FileInfo( image ).GetAccessControl( AccessControlSections.Access );

        Assert.True( folderAcl.AreAccessRulesProtected );
        Assert.False( GrantsReadTo( folderAcl, everyone ) );
        Assert.False( GrantsReadTo( imageAcl, everyone ) );
        if ( report )
        {
            Assert.True( imageAcl.AreAccessRulesProtected );
        }
    }

    [SupportedOSPlatform( "windows" )]
    private static bool GrantsReadTo( FileSystemSecurity acl, SecurityIdentifier identity ) => acl
        .GetAccessRules( includeExplicit: true, includeInherited: true, typeof( SecurityIdentifier ) )
        .OfType<FileSystemAccessRule>( )
        .Any( rule => rule.IdentityReference.Equals( identity ) && rule.AccessControlType == AccessControlType.Allow &&
            rule.FileSystemRights.HasFlag( FileSystemRights.ReadData ) );

    private string Folder( ) => Path.Combine( _root.FullName, "screenshots" );

    private IEnumerable<string> BundleEntries( ) => Directory
        .EnumerateFileSystemEntries( Path.Combine( _root.FullName, "capture-bundles" ) )
        .Where( path => Path.GetFileName( path ) != SharpMarker.Config.PathNames.Lock );

    private static Session Sample( )
    {
        var session = Session.Create( );
        var box = new RectangleShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 130, 30 ), 0 ),
            Size = new( 20, 20 ),
            Style = session.Tools.StyleFor( Tool.Rectangle ) with { Stroke = new( 255, 0, 0 ), Fill = new( 255, 0, 0 ), Width = 1 }
        };

        var note = StickyNotes.Create( session.Tools, StickyNotes.DefaultColor ) with
        {
            Text = "wrong\ncolor",
            TextStyle = session.Tools.Text with { Size = 6, Background = StickyNotes.DefaultColor },
            WrapWidth = 22,
            Placement = new( new( 152, 22 ), 0 )
        };

        var callout = new CalloutShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 120, 60 ), 0 ),
            Style = session.Tools.StyleFor( Tool.Callout ),
            Number = 7,
            Radius = 4
        };

        var arrow = new ArrowShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 112, 15 ), 0 ),
            End = new( 18, 15 ),
            Style = session.Tools.StyleFor( Tool.Arrow ),
            EndAttachment = box.Id
        };

        return session with { Document = session.Document with { Scenes = [session.Document.Active with { Shapes = [box, note, callout, arrow] }] } };
    }

    public void Dispose( ) => _root.Delete( recursive: true );
}
