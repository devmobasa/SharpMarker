using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Nodes;
using Wayscriber.Config;
using Wayscriber.Config.Storage;

namespace Wayscriber.Config.Tests;

public sealed class ConfigurationTests : IDisposable
{
    [Theory]
    [InlineData( -1, 0 )]
    [InlineData( 0, 0 )]
    [InlineData( 3, 3 )]
    [InlineData( 99, 4 )]
    public void RecognitionSensitivityHasAnExplicitZeroToFourRange( int input, int expected )
    {
        Assert.Equal( expected, new DrawingConfig { RecognitionSensitivity = input }.Normalize( )
            .RecognitionSensitivity );
    }

    [Theory]
    [InlineData( "eng", "eng" )]
    [InlineData( " eng+deu ", "eng+deu" )]
    [InlineData( "chi_sim+chi-tra", "chi_sim+chi-tra" )]
    [InlineData( "", "eng" )]
    [InlineData( "-l", "eng" )]
    [InlineData( "eng+-c", "eng" )]
    [InlineData( "eng+", "eng" )]
    [InlineData( "eng deu", "eng" )]
    [InlineData( "eng;rm", "eng" )]
    public void TextRecognitionLanguagesFallBackToEnglishUnlessEveryCodeIsPlain( string input, string expected )
    {
        Assert.Equal( expected, new CaptureConfig { OcrLanguages = input }.Normalize( )
            .OcrLanguages );
    }

    /// <summary>The halo is written as off, on and auto, exactly; anything else is reported and falls back to off.</summary>
    [Theory]
    [InlineData( "\"on\"", StrokeHalo.On, false )]
    [InlineData( "\"auto\"", StrokeHalo.Auto, false )]
    [InlineData( "\"Auto\"", StrokeHalo.Off, true )]
    [InlineData( "\"always\"", StrokeHalo.Off, true )]
    [InlineData( "7", StrokeHalo.Off, false )]
    public void TheStrokeHaloIsReadAsOffOnOrAuto( string value, StrokeHalo expected, bool issue )
    {
        var store = Store( );
        Directory.CreateDirectory( Path.GetDirectoryName( store.WritePath )! );
        File.WriteAllText( store.WritePath, "{\"drawing\":{\"strokeHalo\":" + value + "}}" );

        var loaded = store.Load( );

        Assert.Equal( expected, loaded.Config.Drawing.StrokeHalo );
        Assert.Equal( issue, loaded.Issues.Any( found => found is { Key: "drawing.strokeHalo", Error: SettingsError.InvalidValue } ) );
        var written = JsonNode.Parse( ConfigurationStore.Format( loaded.Config ) )!["drawing"]!["strokeHalo"]!.GetValue<string>( );
        Assert.Equal( expected
            .ToString( )
            .ToLowerInvariant( ), written );
    }

    /// <summary>The shape size badge is on unless the file turns it off, and a choice made is written back under its own key.</summary>
    [Theory]
    [InlineData( "{}", true )]
    [InlineData( "{\"drawing\":{\"showShapeSize\":false}}", false )]
    [InlineData( "{\"drawing\":{\"showShapeSize\":true}}", true )]
    public void TheShapeSizeBadgeIsOnByDefaultAndRoundTrips( string json, bool expected )
    {
        var store = Store( );
        Directory.CreateDirectory( Path.GetDirectoryName( store.WritePath )! );
        File.WriteAllText( store.WritePath, json );

        var loaded = store.Load( );

        Assert.Equal( expected, loaded.Config.Drawing.ShowShapeSize );
        Assert.Empty( loaded.Issues );
        var written = JsonNode.Parse( ConfigurationStore.Format( loaded.Config ) )!["drawing"]!["showShapeSize"]!.GetValue<bool>( );
        Assert.Equal( expected, written );
    }

    [Theory]
    [InlineData( "{}", true )]
    [InlineData( "{\"drawing\":{\"dragToolHints\":false}}", false )]
    [InlineData( "{\"drawing\":{\"dragToolHints\":true}}", true )]
    public void DragToolHintsAreOnByDefaultAndRoundTrip( string json, bool expected )
    {
        var store = Store( );
        Directory.CreateDirectory( Path.GetDirectoryName( store.WritePath )! );
        File.WriteAllText( store.WritePath, json );

        var loaded = store.Load( );
        Assert.Equal( expected, loaded.Config.Drawing.DragToolHints );
        Assert.Empty( loaded.Issues );
        var written = JsonNode.Parse( ConfigurationStore.Format( loaded.Config ) )!["drawing"]!["dragToolHints"]!.GetValue<bool>( );
        Assert.Equal( expected, written );
    }

    [Theory]
    [InlineData( "{}", false )]
    [InlineData( "{\"passthrough\":{\"scrollPassthrough\":false}}", false )]
    [InlineData( "{\"passthrough\":{\"scrollPassthrough\":true}}", true )]
    public void ScrollPassthroughIsOffByDefaultAndRoundTrips( string json, bool expected )
    {
        var store = Store( );
        Directory.CreateDirectory( Path.GetDirectoryName( store.WritePath )! );
        File.WriteAllText( store.WritePath, json );

        var loaded = store.Load( );

        Assert.Equal( expected, loaded.Config.Passthrough.ScrollPassthrough );
        Assert.Empty( loaded.Issues );
        var written = JsonNode.Parse( ConfigurationStore.Format( loaded.Config ) )!["passthrough"]!["scrollPassthrough"]!.GetValue<bool>( );
        Assert.Equal( expected, written );
    }

    private readonly string _root = Directory.CreateTempSubdirectory( "sharp-next-config-" ).FullName;

    private ConfigurationStore Store( FileOperations? files = null, string? custom = null ) =>
        new( new AppPaths( Path.Combine( _root, "state" ), Path.Combine( _root, "config" ), _root, Path.Combine( _root, "data" ) ), custom, files );

    [Fact]
    public void MonitorSettingsKeepAuthoredOffAndAlwaysValuesThroughSaving( )
    {
        var store = Store( );
        Directory.CreateDirectory( Path.GetDirectoryName( store.WritePath )! );
        File.WriteAllText( store.WritePath, """{"overlay":{"multiMonitor":false,"showActiveOutput":false,"showActiveOutputAlways":true}}""" );
        var loaded = store.Load( );
        Assert.Empty( loaded.Issues );
        Assert.False( loaded.Config.Overlay.MultiMonitor );
        Assert.False( loaded.Config.Overlay.ShowActiveOutput );
        Assert.True( loaded.Config.Overlay.ShowActiveOutputAlways );
        File.WriteAllText( store.WritePath, ConfigurationStore.Format( loaded.Config ) );
        var restored = store.Load( );
        Assert.Empty( restored.Issues );
        Assert.Equal( loaded.Config.Overlay, restored.Config.Overlay );
    }

    [Fact]
    public void DefaultsCoverEveryRetainedKeyAndDisableNoAutosaveByAccident( )
    {
        var expected = JsonNode.Parse( """
                                       {"schemaVersion":1,
                                        "overlay":{"showFrozenBadge":true,"defaultMode":"Transparent","showStatusBar":true,"showFloatingBadge":true,"floatingBadgeAlways":false,"floatingBadgePosition":"TopLeft","showZoomPill":true,"animatePalette":true,"paletteLanding":"Rocket","paletteScale":1,"paletteRows":10,"paletteNoticeMs":0,"contextMenu":true,"colorProfile":"Normal","onboardingHints":true,"controlsDodge":true,"copyFlash":true,"preferredOutput":null,"multiMonitor":true,"useSeveralMonitors":false,"pagePerMonitor":false,"monitors":{"roles":[],"toolbar":null},"showActiveOutput":true,"showActiveOutputAlways":false,"showStatusSelectionInfo":true,"showStatusBoard":true,"showStatusPage":true,"showStatusColor":true,"showStatusTool":true,"showStatusSize":true,"showStatusContextIndicators":true,"showStatusToolbarHint":true,"showStatusHelp":true,"showStatusAbout":false,"statusBarInteractive":true,"statusBarPosition":"BottomLeft","statusBarFontSize":13,"statusBarPadding":8,"statusBarDotRadius":5,"statusBarBackground":null,"statusBarText":null,"helpFontSize":13,"helpLineHeight":28,"helpPadding":0,"helpBackground":null,"helpBorderColor":null,"helpBorderWidth":1,"helpTextColor":null,"laserColor":"#ff291f","laserWidth":6,"laserHoldMs":1200,"laserFadeMs":500,
                                         "presenterHideStatusBar":true,"presenterHideToolbar":true,"presenterToolbarMode":"Hidden","presenterHideToolPreview":true,"presenterCloseHelp":true,"presenterClickHighlights":true,"presenterInputHud":false,"presenterToolBehavior":"Keep","presenterNotice":true,"timerMinutes":15,"timerPosition":"TopRight","timerStartsWithPresenter":false},
                                        "renderProfiles":{"active":null,"applyToCanvas":true,"applyToUi":false,"export":"active","exportProfile":null,"profiles":[]},
                                        "toolbar":{"enabled":true,"layout":"Regular","display":"Full","visible":true,"pinned":false,"showAtStart":true,"scale":1,"idleFade":true,"useIcons":true,"shortcutHints":false,"quickColors":true,"presets":true,"history":true,"stepSection":false,"stepDelay":false,"showToolPreview":false,"showPresetToasts":true,"rememberState":true,"positionX":0.5,"positionY":0,"hiddenItems":[],"itemOrder":[]},
                                        "inputHud":{"enabled":false,"position":"BottomCenter","showMouse":true,"showBareModifiers":false,"displayMs":1600,"fadeMs":350,"fontSize":13,"maxEntries":6,"combineRepeats":true},
                                        "clickHighlight":{"enabled":false,"radius":48,"outlineThickness":4,"durationMs":500,"fillColor":"#00000000","outlineColor":"#ffc107ff","usePenColor":false},
                                        "drawing":{"dragTool":"Pen","shiftDragTool":"Line","ctrlDragTool":"Rectangle","ctrlShiftDragTool":"Arrow","tabDragTool":"Ellipse",
                                        "dragTools":{
                                        "left":{"dragTool":"default","dragColor":null,"shiftDragTool":"default","shiftDragColor":null,"ctrlDragTool":"default","ctrlDragColor":null,"ctrlShiftDragTool":"default","ctrlShiftDragColor":null,"tabDragTool":"default","tabDragColor":null},
                                        "right":{"dragTool":"default","dragColor":null,"shiftDragTool":"default","shiftDragColor":null,"ctrlDragTool":"default","ctrlDragColor":null,"ctrlShiftDragTool":"default","ctrlShiftDragColor":null,"tabDragTool":"default","tabDragColor":null},
                                        "middle":{"dragTool":"default","dragColor":null,"shiftDragTool":"default","shiftDragColor":null,"ctrlDragTool":"default","ctrlDragColor":null,"ctrlShiftDragTool":"default","ctrlShiftDragColor":null,"tabDragTool":"default","tabDragColor":null}},
                                        "defaultColor":"red","defaultThickness":6,"minThickness":1,"maxThickness":50,"fontFamily":"Sans","fontCycle":["Sans","Monospace","Serif"],"fontSize":20,"smoothingPasses":3,"recognitionSensitivity":3,"shapeRecognitionPaperSnap":true,"showShapeSize":true,"smartGuides":true,"arrowsAttach":true,"replayStepMs":600,"customUndoSteps":5,"customRedoSteps":5,"strokeHalo":"off","arrowHeadLength":32,"arrowHeadAngle":28,"arrowStyle":"Standard","arrowHeads":"End","highlighterOpacity":0.35,"polygonSides":5,"stampSize":48,"redactionStyle":"Secure","eraserMode":"Object","eraserSize":0,"eraserShape":"Round","fillShapes":false,"fontWeight":400,"fontItalic":false,"textBackground":false,"textHalo":true,"textHaloColor":"Ink","shapeRecognitionFeedback":true,"undoLimit":200,"hitTolerance":6,"replayHoldFirstSeconds":0,"replayHoldLastSeconds":2,"replaySize":"Automatic","replayLivePage":"White","replayPacing":"EvenSteps","replayPageTransition":"HardCut","replayAnimateStrokes":true,"replayLastSteps":10,"replayLastMinutes":10},
                                        "daemon":{"enabled":true,"tray":true,"activationSignal":"SIGUSR1","activationDebounceMs":250,"updateCheck":false,"updateNotify":true,"updateCheckHours":24,"updateFeedUrl":"","updateIncludePreReleases":false},
                                        "capture":{"enabled":true,"screenshotDirectory":"~/Pictures","filenameTemplate":"screenshot_%Y-%m-%d_%H%M%S","pdfFilenameTemplate":"{scene}_%Y-%m-%d_%H%M%S","format":"png","copyToClipboard":true,"regionReview":true,"includeDrawings":true,"showRegionSizeReadout":true,"showRegionLegend":true,"showRegionLoupe":false,"exitAfterCapture":false,"allowPortalFallback":true,"rememberRecordingScreen":false,"ocrLanguages":"eng"},
                                        "passthrough":{"chip":"Full","chipPosition":"Top","drawTool":"Pen","notice":true,"scrollPassthrough":false},
                                        "pdf":{"pageSize":"Screen","orientation":"Auto","fit":"Viewport","customWidth":800,"customHeight":600,"pageMargin":0,"contentSourcePadding":24,"labels":false,"labelPosition":"BottomCenter","labelContent":"CustomTemplate","labelTemplate":"{board_name} - {page_name} ({document_page}/{document_pages})","labelFontSize":10,"labelMargin":12,"importDpi":150},
                                        "performance":{"preferFractionalScaling":true,"bufferCount":3,"useFrameCallbacks":true,"lockShmPages":false,"enableAntialiasing":true},
                                        "session":{"save":true,"restoreOnStart":true,"autosaveSeconds":30,"path":null,"autosaveIdleMs":5000,"autosaveFailureBackoffMs":5000,"persistHistory":true,"restoreToolState":true,"backupRetention":1,"compress":"off","autoCompressThresholdKb":100,"maxFileSizeMb":128},
                                        "boards":{"maxCount":24,"start":null,"autoCreate":false,"panEnabled":true,"showPanBadge":true,"peekDelayMs":150,"templates":[]},
                                        "tablet":{"enabled":null,"pressure":true,"minimumWidth":25,"autoEraser":true},"keybindings":{},"logging":{"minimumLevel":"Information","fileEnabled":true}}
                                       """ );

        expected!["overlay"]!["holdHints"] = true;
        expected["overlay"]!["noticeMs"] = 6000;
        expected["overlay"]!["toastMs"] = 8000;
        expected["overlay"]!["toastPauseOnHover"] = true;
        expected["overlay"]!["decisionPosition"] = "bottomLeft";
        expected["overlay"]!["decisionLater"] = "untilRestart";
        expected["drawing"]!["dragToolHints"] = true;
        expected["drawing"]!["shapeDragModifierKeys"] = true;
        expected["overlay"]!["monitors"]!["includeNew"] = false;
        expected["overlay"]!["spotlightMagnification"] = 1;
        expected["ui"] = JsonNode.Parse( "{\"language\":\"auto\",\"theme\":\"auto\",\"accent\":\"default\",\"reducedMotion\":\"auto\"}" );
        expected["overlay"]!["spotlightDimOpacity"] = 160 / 255f;
        expected["overlay"]!["spotlightFeather"] = 0;
        expected["overlay"]!["zoomPillOnlyWhenZoomed"] = false;
        expected["overlay"]!["zoomPillPosition"] = "BottomRight";
        expected["overlay"]!["zoomPillFontSize"] = 13;
        expected["overlay"]!["zoomPillPadding"] = 2;
        expected["overlay"]!["zoomPillBackground"] = null;
        expected["overlay"]!["zoomPillText"] = null;
        expected["overlay"]!["zoomPillFontFamily"] = null;
        expected["overlay"]!["statusBarFontFamily"] = null;
        expected["touch"] = JsonNode.Parse(
            "{\"gestures\":null,\"touchpadPinch\":true,\"twoFingerTapUndo\":true,\"threeFingerTapRedo\":false,\"fingerDrawing\":\"unlessPenNearby\"}" );
        expected["daemon"]!["toggleShortcut"] = null;
        expected["daemon"]!["allowRemoteControl"] = true;
        expected["daemon"]!["showQuestionMarkNumbers"] = true;
        expected["toolbar"]!["strokeControls"] = "panel";
        expected["session"]!["maxShapesPerPage"] = 10000;
        expected["session"]!["maxPersistedUndoDepth"] = null;

        var loaded = Store( )
            .Load( );

        Assert.Empty( loaded.Issues );
        var actual = JsonNode.Parse( JsonSerializer.SerializeToUtf8Bytes( loaded.Config, ConfigJson.Default.AppConfig ) );
        Assert.True( JsonNode.DeepEquals( expected, actual ), actual!.ToJsonString( ) );
    }

    [Theory]
    [InlineData( "{\"overlay\":{\"preferredOutput\":\"  DP-1  \"}}", "overlay.preferredOutput", "\"DP-1\"" )]
    [InlineData( "{\"overlay\":{\"floatingBadgePosition\":99}}", "overlay.floatingBadgePosition", "\"TopLeft\"" )]
    [InlineData( "{\"pdf\":{\"customWidth\":0}}", "pdf.customWidth", "1" )]
    [InlineData( "{\"pdf\":{\"pageMargin\":-1}}", "pdf.pageMargin", "0" )]
    [InlineData( "{\"pdf\":{\"pageSize\":99}}", "pdf.pageSize", "\"Screen\"" )]
    [InlineData( "{\"overlay\":{\"preferredOutput\":\"  \"}}", "overlay.preferredOutput", "null" )]
    [InlineData( "{\"toolbar\":{\"layout\":99,\"display\":99}}", "toolbar.layout", "\"Regular\"" )]
    [InlineData( "{\"toolbar\":{\"display\":99}}", "toolbar.display", "\"Full\"" )]
    [InlineData( "{\"toolbar\":{\"positionX\":2}}", "toolbar.positionX", "1" )]
    [InlineData( "{\"overlay\":{\"paletteNoticeMs\":100}}", "overlay.paletteNoticeMs", "300" )]
    [InlineData( "{\"overlay\":{\"paletteNoticeMs\":9000}}", "overlay.paletteNoticeMs", "5000" )]
    [InlineData( "{\"overlay\":{\"paletteNoticeMs\":-5}}", "overlay.paletteNoticeMs", "0" )]
    [InlineData( "{\"toolbar\":{\"positionY\":-1}}", "toolbar.positionY", "0" )]
    [InlineData( "{\"toolbar\":{\"hiddenItems\":[\" tool.pen \",\"tool.pen\",\"\"]}}", "toolbar.hiddenItems", "[\"tool.pen\"]" )]
    [InlineData( "{\"toolbar\":{\"itemOrder\":[\" tool.pen \",\"tool.pen\",\" \" ]}}", "toolbar.itemOrder", "[\"tool.pen\"]" )]
    [InlineData( "{\"drawing\":{\"defaultColor\":\" BLUE \"}}", "drawing.defaultColor", "\"blue\"" )]
    [InlineData( "{\"drawing\":{\"defaultColor\":\"unknown\"}}", "drawing.defaultColor", "\"red\"" )]
    [InlineData( "{\"drawing\":{\"minThickness\":0}}", "drawing.minThickness", "0.5" )]
    [InlineData( "{\"drawing\":{\"minThickness\":100}}", "drawing.minThickness", "12" )]
    [InlineData( "{\"drawing\":{\"minThickness\":12,\"maxThickness\":1}}", "drawing.maxThickness", "12" )]
    [InlineData( "{\"drawing\":{\"maxThickness\":1000}}", "drawing.maxThickness", "96" )]
    [InlineData( "{\"drawing\":{\"defaultThickness\":0}}", "drawing.defaultThickness", "1" )]
    [InlineData( "{\"drawing\":{\"defaultThickness\":1000}}", "drawing.defaultThickness", "50" )]
    [InlineData( "{\"drawing\":{\"fontFamily\":\" \"}}", "drawing.fontFamily", "\"Sans\"" )]
    [InlineData( "{\"drawing\":{\"fontFamily\":\" Sans Serif \"}}", "drawing.fontFamily", "\"Sans Serif\"" )]
    [InlineData( "{\"drawing\":{\"fontSize\":1}}", "drawing.fontSize", "8" )]
    [InlineData( "{\"drawing\":{\"fontSize\":300}}", "drawing.fontSize", "96" )]
    [InlineData( "{\"drawing\":{\"smoothingPasses\":-1}}", "drawing.smoothingPasses", "0" )]
    [InlineData( "{\"drawing\":{\"smoothingPasses\":20}}", "drawing.smoothingPasses", "6" )]
    [InlineData( "{\"capture\":{\"screenshotDirectory\":\" \"}}", "capture.screenshotDirectory", "\"~/Pictures\"" )]
    [InlineData( "{\"capture\":{\"filenameTemplate\":\" \"}}", "capture.filenameTemplate", "\"screenshot_%Y-%m-%d_%H%M%S\"" )]
    [InlineData( "{\"capture\":{\"pdfFilenameTemplate\":\" \"}}", "capture.pdfFilenameTemplate", "\"{scene}_%Y-%m-%d_%H%M%S\"" )]
    [InlineData( "{\"capture\":{\"format\":\" .JPEG \"}}", "capture.format", "\"jpeg\"" )]
    [InlineData( "{\"capture\":{\"format\":\"...\"}}", "capture.format", "\"png\"" )]
    [InlineData( "{\"daemon\":{\"activationSignal\":\" usr2 \"}}", "daemon.activationSignal", "\"USR2\"" )]
    [InlineData( "{\"daemon\":{\"activationSignal\":\" \"}}", "daemon.activationSignal", "\"SIGUSR1\"" )]
    [InlineData( "{\"daemon\":{\"activationDebounceMs\":-5}}", "daemon.activationDebounceMs", "0" )]
    [InlineData( "{\"daemon\":{\"activationDebounceMs\":10001}}", "daemon.activationDebounceMs", "10000" )]
    [InlineData( "{\"performance\":{\"bufferCount\":0}}", "performance.bufferCount", "1" )]
    [InlineData( "{\"performance\":{\"bufferCount\":5}}", "performance.bufferCount", "4" )]
    [InlineData( "{\"session\":{\"autosaveSeconds\":0}}", "session.autosaveSeconds", "0" )]
    [InlineData( "{\"session\":{\"autosaveSeconds\":-1}}", "session.autosaveSeconds", "0" )]
    [InlineData( "{\"inputHud\":{\"displayMs\":50}}", "inputHud.displayMs", "300" )]
    [InlineData( "{\"inputHud\":{\"maxEntries\":40}}", "inputHud.maxEntries", "12" )]
    [InlineData( "{\"inputHud\":{\"fadeMs\":-1}}", "inputHud.fadeMs", "0" )]
    [InlineData( "{\"inputHud\":{\"fadeMs\":6000}}", "inputHud.fadeMs", "5000" )]
    [InlineData( "{\"inputHud\":{\"fontSize\":1}}", "inputHud.fontSize", "6" )]
    [InlineData( "{\"inputHud\":{\"fontSize\":100}}", "inputHud.fontSize", "72" )]
    [InlineData( "{\"session\":{\"autosaveSeconds\":3601}}", "session.autosaveSeconds", "3600" )]
    [InlineData( "{\"session\":{\"path\":\"  \"}}", "session.path", "null" )]
    [InlineData( "{\"session\":{\"path\":\" /tmp/custom.wayscriber \"}}", "session.path", "\"/tmp/custom.wayscriber\"" )]
    [InlineData( "{\"keybindings\":{\" TOOL.PEN \":[\" P \",\"\",\" \"],\"history.undo\":[]}}", "keybindings", "{\"tool.pen\":[\"P\"],\"history.undo\":[]}" )]
    public void NormalizationUsesIndependentLiteralExpectations( string json, string property, string expected )
    {
        var store = Store( );
        Directory.CreateDirectory( Path.GetDirectoryName( store.WritePath )! );
        File.WriteAllText( store.WritePath, json );
        var result = store.Load( );
        Assert.Empty( result.Issues );
        var node = JsonNode.Parse( JsonSerializer.SerializeToUtf8Bytes( result.Config, ConfigJson.Default.AppConfig ) );
        foreach ( var part in property.Split( '.' ) )
        {
            node = node![part];
        }

        Assert.True( JsonNode.DeepEquals( JsonNode.Parse( expected ), node ), node?.ToJsonString( ) );
    }

    [Fact]
    public void InvalidBadgeValuesReportTheirKeysAndRetainOtherOverlayChoices( )
    {
        var store = Store( );
        Directory.CreateDirectory( Path.GetDirectoryName( store.WritePath )! );
        File.WriteAllText( store.WritePath, """
                                            {"overlay":{"showFloatingBadge":"yes","floatingBadgeAlways":null,"floatingBadgePosition":"middle","showStatusBar":false}}
                                            """ );

        var result = store.Load( );
        Assert.Equal( ["overlay.showFloatingBadge", "overlay.floatingBadgeAlways", "overlay.floatingBadgePosition"],
            result.Issues.Select( issue => issue.Key ) );

        Assert.All( result.Issues, issue => Assert.Equal( SettingsError.InvalidValue, issue.Error ) );
        Assert.Equal( new PresentationConfig { ShowStatusBar = false }, result.Config.Overlay );
    }

    [Fact]
    public void InvalidPdfKeysAreReportedIndependentlyAndValidOptionsSurvive( )
    {
        var store = Store( );
        Directory.CreateDirectory( Path.GetDirectoryName( store.WritePath )! );
        File.WriteAllText( store.WritePath, """
                                            {"pdf":{"pageSize":"wrong","labels":null,"labelTemplate":"{missing}","customWidth":"wide","orientation":"Portrait","unknown":true}}
                                            """ );

        var result = store.Load( );

        Assert.Equal( ["pdf.pageSize", "pdf.labels", "pdf.customWidth", "pdf.unknown"], result.Issues.Select( issue => issue.Key ) );
        Assert.All( result.Issues.Take( 3 ), issue => Assert.Equal( SettingsError.InvalidValue, issue.Error ) );
        Assert.Equal( SettingsError.UnknownKey, result.Issues[^1].Error );
        Assert.Equal( new PdfConfig( ) with { Orientation = PdfOrientation.Portrait }, result.Config.Pdf );
    }

    [Fact]
    public void NonFiniteNumbersAndLongToolbarListsNormalizeAtTheBoundary( )
    {
        var config = new AppConfig
        {
            Drawing = new( )
            {
                MinThickness = float.NaN,
                MaxThickness = float.PositiveInfinity,
                DefaultThickness = float.NaN,
                FontSize = float.NegativeInfinity
            },
            Toolbar = new( )
            {
                PositionX = float.NaN,
                PositionY = float.PositiveInfinity,
                HiddenItems = new[] { new string( 'x', 81 ), " ", " item.keep " }
                    .Concat( Enumerable
                        .Range( 0, 300 )
                        .Select( i => "item." + i ) )
                    .ToImmutableArray( ),
                ItemOrder = [" a ", "a", new string( 'x', 80 ), new string( 'x', 81 )]
            }
        }.Normalize( );

        Assert.Equal( 1, config.Drawing.MinThickness );
        Assert.Equal( 50, config.Drawing.MaxThickness );
        Assert.Equal( 6, config.Drawing.DefaultThickness );
        Assert.Equal( 20, config.Drawing.FontSize );
        Assert.Equal( 0.5f, config.Toolbar.PositionX );
        Assert.Equal( 0, config.Toolbar.PositionY );
        Assert.Equal( 256, config.Toolbar.HiddenItems.Length );
        Assert.Equal( "item.keep", config.Toolbar.HiddenItems[0] );
        Assert.Equal( new[] { "a", new string( 'x', 80 ) }, config.Toolbar.ItemOrder );
    }

    [Fact]
    public void MissingCustomPathStillSavesToCustomAndWriteFailureRetainsLiveBytes( )
    {
        var custom = Path.Combine( _root, "custom.json" );
        var store = Store( custom: custom );
        var changed = new AppConfig { Session = new( ) { AutosaveSeconds = 0 } };
        Assert.True( store.Save( changed )
            .Success );

        Assert.Equal( custom, store.WritePath );
        Assert.False( File.Exists( Store( )
            .WritePath ) );

        var original = File.ReadAllBytes( custom );
        var files = FileOperations.Durable with
        {
            WriteNewFile = ( path, _ ) =>
            {
                using var partial = new FileStream( path, FileMode.CreateNew, FileAccess.Write );
                partial.WriteByte( 0x7b );
                partial.Flush( flushToDisk: true );

                throw new IOException( "No space" );
            }
        };

        Assert.Equal( SettingsError.Io, Store( files, custom )
            .Save( new( ) )
            .Error );

        Assert.Equal( original, File.ReadAllBytes( custom ) );
    }

    [Theory]
    [InlineData( "{\"schemaVersion\":999}", SettingsError.UnsupportedSchema )]
    [InlineData( "{\"SchemaVersion\":999}", SettingsError.UnsupportedSchema )]
    [InlineData( "{broken", SettingsError.InvalidJson )]
    public void InvalidCustomConfigFallsBackWithTypedIssueAndRetainsSelectedWritePath( string json, SettingsError error )
    {
        var primary = Store( );
        Assert.True( primary.Save( new( ) { Drawing = new( ) { FontSize = 24 } } )
            .Success );

        var custom = Path.Combine( _root, "custom.json" );
        File.WriteAllText( custom, json );
        var store = Store( custom: custom );
        var loaded = store.Load( );
        Assert.Equal( error, Assert.Single( loaded.Issues )
            .Error );

        Assert.Equal( 24, loaded.Config.Drawing.FontSize );
        Assert.Equal( custom, loaded.WritePath );
        Assert.Equal( primary.WritePath, loaded.ReadPath );
    }

    [Fact]
    public void CommentsTrailingCommasAndTypedBindingsRoundTrip( )
    {
        var store = Store( );
        Directory.CreateDirectory( Path.GetDirectoryName( store.WritePath )! );
        File.WriteAllText( store.WritePath, "{/*comment*/\"drawing\":{\"smoothingPasses\":4,},\"keybindings\":{\"selection.copy\":[\"Ctrl+C\"]},}" );
        var loaded = store.Load( );
        Assert.Empty( loaded.Issues );
        Assert.Equal( "Ctrl+C", Assert.Single( loaded.Config.Keybindings[new CommandId( "selection.copy" )] ) );
        Assert.True( store.Save( loaded.Config )
            .Success );

        Assert.Equal( 4, store.Load( )
            .Config.Drawing.SmoothingPasses );
    }

    [Fact]
    public void WayscriberSlotCommandNamesLoadAsRebindableCommandsAndRoundTrip( )
    {
        var store = Store( );
        Directory.CreateDirectory( Path.GetDirectoryName( store.WritePath )! );
        File.WriteAllText( store.WritePath,
            """{"keybindings":{"apply_preset_1":["Alt+1"],"save_preset_3":["Alt+3"],"clear_preset_5":[]}}""" );
        var loaded = store.Load( );
        Assert.Empty( loaded.Issues );
        Assert.Empty( BindingValidation.Issues( loaded.Config ) );
        Assert.Equal( "Alt+1", Assert.Single( loaded.Config.Keybindings[new( "style.apply-preset-1" )] ) );
        Assert.Equal( "Alt+3", Assert.Single( loaded.Config.Keybindings[new( "style.save-preset-3" )] ) );
        Assert.Empty( loaded.Config.Keybindings[new( "style.clear-preset-5" )] );
        Assert.True( store.Save( loaded.Config ).Success );

        var restored = store.Load( );
        Assert.Empty( restored.Issues );
        Assert.Equal( loaded.Config.Keybindings[new( "save_preset_3" )], restored.Config.Keybindings[new( "save_preset_3" )] );
    }

    [Fact]
    public void AuthoredBooleansAndValidModesSurviveLoadNormalizeAndSave( )
    {
        var json = """
                   {"overlay":{"defaultMode":"Blackboard","showStatusBar":false,"colorProfile":"HighContrast","controlsDodge":false,"copyFlash":false},"drawing":{"strokeHalo":"auto"},
                    "toolbar":{"enabled":false,"layout":"Advanced","display":"Hidden","visible":false,"pinned":true,"useIcons":false,"quickColors":false,"presets":false,"rememberState":false},
                    "capture":{"enabled":false,"copyToClipboard":false,"exitAfterCapture":true,"allowPortalFallback":false},
                    "daemon":{"enabled":false},"performance":{"useFrameCallbacks":false,"lockShmPages":true,"enableAntialiasing":false},
                    "session":{"save":false,"restoreOnStart":false},"logging":{"minimumLevel":"Debug","fileEnabled":false}}
                   """;

        var store = Store( );
        Directory.CreateDirectory( Path.GetDirectoryName( store.WritePath )! );
        File.WriteAllText( store.WritePath, json );
        var loaded = store.Load( );
        Assert.Empty( loaded.Issues );
        Assert.True( store.Save( loaded.Config )
            .Success );

        var actual = JsonNode.Parse( File.ReadAllBytes( store.WritePath ) )!;
        foreach ( var section in JsonNode.Parse( json )!.AsObject( ) )
        {
            foreach ( var field in section.Value!.AsObject( ) )
            {
                Assert.True( JsonNode.DeepEquals( field.Value, actual[section.Key]![field.Key] ), section.Key + "." + field.Key );
            }
        }
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
