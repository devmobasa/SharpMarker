using System.Reflection;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Rendering.Painters;
using SkiaSharp;
using FontNames = SharpMarker.Domain.FontNames;

namespace SharpMarker.Rendering.Tests;

public sealed partial class SimplifiedChineseChromeTests
{
    private readonly record struct LabelBox( string Value, float Width, float Size = 13, int Weight = 400, float? Wrap = null );

    private static void AuditNode( SkiaTextLayoutEngine text, DisplayNode english, DisplayNode chinese, HashSet<string> errors )
    {
        if ( chinese.Payload is WidgetVisual target && english.Payload is WidgetVisual source )
        {
            var targetBoxes = WidgetBoxes( text, chinese.Bounds, target, UiLanguageNames.SimplifiedChinese ).ToArray( );
            var sourceBoxes = WidgetBoxes( text, english.Bounds, source, UiLanguageNames.English ).ToArray( );
            Assert.Equal( sourceBoxes.Length, targetBoxes.Length );
            for ( var index = 0; index < targetBoxes.Length; index++ )
            {
                AuditLabel( text, chinese.Key.Owner, sourceBoxes[index], targetBoxes[index], errors );
                AuditHeight( text, chinese.Key.Owner, sourceBoxes[index], targetBoxes[index], chinese.Bounds.Height, errors );
            }
        }

        if ( chinese.Payload is TourCardVisual tour && english.Payload is TourCardVisual original )
        {
            AuditTour( text, original, tour, errors );
        }

        if ( chinese.Payload is StatusVisual status && english.Payload is StatusVisual sourceStatus )
        {
            AuditStatus( text, chinese, sourceStatus, status, errors );
        }

        if ( chinese.Payload is RadialMenuVisual radial && english.Payload is RadialMenuVisual sourceRadial )
        {
            AuditRadial( text, sourceRadial.Tools, radial.Tools, 11, errors );
            AuditRadial( text, sourceRadial.Children, radial.Children, 10, errors );
        }
    }

    private static void AuditStatus( SkiaTextLayoutEngine text, DisplayNode chinese,
        StatusVisual source, StatusVisual status, HashSet<string> errors )
    {
        var style = status.TextStyle;
        for ( var index = 0; index < status.Parts.Length; index++ )
        {
            var part = status.Parts[index];
            Assert.True( part.Hit.Left >= chinese.Bounds.Left && part.Hit.Right <= chinese.Bounds.Right );
            Assert.True( part.Hit.Top >= chinese.Bounds.Top && part.Hit.Bottom <= chinese.Bounds.Bottom );
            if ( index >= source.Parts.Length || part.Segment.IsDot )
            {
                continue;
            }

            var original = source.Parts[index];
            var sourceBox = new LabelBox( original.Segment.Label, original.Width + 1, source.TextStyle.Size, source.TextStyle.Weight );
            var targetBox = new LabelBox( part.Segment.Label, part.Width + 1, style.Size, style.Weight );
            AuditLabel( text, "status", sourceBox, targetBox, errors );
            AuditHeight( text, "status", sourceBox, targetBox, chinese.Bounds.Height, errors );
        }
    }

    private static void AuditRadial( SkiaTextLayoutEngine text, System.Collections.Immutable.ImmutableArray<RadialChoiceVisual> english,
        System.Collections.Immutable.ImmutableArray<RadialChoiceVisual> chinese, float size, HashSet<string> errors )
    {
        Assert.Equal( english.Length, chinese.Length );
        for ( var index = 0; index < chinese.Length; index++ )
        {
            var source = new LabelBox( english[index].Label, LocalLimits.RadialLabelWidth, size, english[index].Active ? 600 : 400 );
            var target = new LabelBox( chinese[index].Label, LocalLimits.RadialLabelWidth, size, chinese[index].Active ? 600 : 400 );
            AuditLabel( text, "radial-menu", source, target, errors );
            AssertRadialInkFits( text, chinese[index], size );
        }
    }

    private static void AssertRadialInkFits( SkiaTextLayoutEngine text, RadialChoiceVisual choice, float size )
    {
        var style = new TextStyle( FontNames.Sans, size, choice.Active ? 600 : 400 );
        var layout = text.Layout( choice.Label, style, null, UiLanguageNames.SimplifiedChinese );
        using var bitmap = new SKBitmap( LocalLimits.InkProbePixels, LocalLimits.InkProbePixels );
        using var canvas = new SKCanvas( bitmap );
        using var paint = new SKPaint { Color = SKColors.White };
        canvas.Clear( SKColors.Transparent );
        var center = LocalLimits.InkProbePixels / 2f;
        text.Draw( canvas, choice.Label, style, null, new( 0, center - layout.Size.Height / 2 ), paint, UiLanguageNames.SimplifiedChinese );
        var top = MathF.Floor( center - (size + 4) / 2 );
        var bottom = MathF.Ceiling( center + (size + 4) / 2 );
        for ( var y = 0; y < bitmap.Height; y++ )
        {
            if ( y >= top && y < bottom )
            {
                continue;
            }

            for ( var x = 0; x < bitmap.Width; x++ )
            {
                Assert.True( bitmap.GetPixel( x, y ).Alpha == 0, $"Radial label {choice.Label} clips ink at row {y}" );
            }
        }
    }

    private static void AuditHeight( SkiaTextLayoutEngine text, string owner, LabelBox english, LabelBox chinese, float height, HashSet<string> errors )
    {
        var source = text.Layout( english.Value, new( FontNames.Sans, english.Size, english.Weight ), english.Wrap, UiLanguageNames.English );
        var target = text.Layout( chinese.Value, new( FontNames.Sans, chinese.Size, chinese.Weight ), chinese.Wrap, UiLanguageNames.SimplifiedChinese );
        if ( source.Size.Height <= height && target.Size.Height > height + LocalLimits.FitTolerance )
        {
            errors.Add( $"{owner}: {chinese.Value} height {target.Size.Height:0.##} > {height:0.##}; English height {source.Size.Height:0.##}" );
        }
    }

    private static IEnumerable<LabelBox> WidgetBoxes( SkiaTextLayoutEngine text, Rect2 bounds, WidgetVisual widget, string language )
    {
        if ( widget.Kind == WidgetKinds.PanelHeader )
        {
            var detail = widget.Detail ?? "";
            var width = MathF.Min( Measure( text, detail, 12, 400, language ), (bounds.Width - 32) / 2 );
            yield return new( widget.Label, bounds.Width - 32 - (width > 0 ? width + 12 : 0), 14, 600 );
            yield return new( detail, width, 12 );

            yield break;
        }

        if ( widget.Kind == LocalNames.CaptionHint )
        {
            var width = bounds.Width - 2 * PanelGrid.TextInset;
            yield return new( widget.Label, width, 11, Wrap: width );

            yield break;
        }

        if ( widget.Slider is { Inline: true } slider )
        {
            yield return new( widget.Label, PanelGrid.ValueColumn - PanelGrid.TextInset - 4, 12 );
            var entry = Slider.Entry( bounds, inline: true );
            yield return new( slider.Readout, entry.Width - PanelGrid.TextInset, 12 );

            yield break;
        }

        if ( widget.Slider is { Compact: true } compact )
        {
            yield return new( compact.Readout, Slider.CompactEntry( bounds ).Width - 4, compact.Mixed ? 11 : 13, 700 );

            yield break;
        }

        if ( widget.Kind == WidgetKinds.Command && widget.Look is WidgetLook.Action or WidgetLook.Back )
        {
            foreach ( var box in MenuBoxes( text, bounds, widget, language ) )
            {
                yield return box;
            }

            yield break;
        }

        if ( widget.IconKey is not null && widget.Look == WidgetLook.Default )
        {
            // These toolbar cells paint only an icon/key. Their label is a tooltip, audited when its node is shown.
            yield break;
        }

        yield return SimpleWidgetBox( bounds, widget );
    }

    private static LabelBox SimpleWidgetBox( Rect2 bounds, WidgetVisual widget )
    {
        if ( widget.Kind == LocalNames.Caption || widget.Kind == LocalNames.ColorField )
        {
            var width = widget.Centered ? bounds.Width : PanelGrid.ValueColumn - PanelGrid.TextInset - 4;

            return new( widget.Label, width, 12 );
        }

        if ( widget.Kind == WidgetKinds.SectionHeader )
        {
            return new( widget.Label, bounds.Width - PanelGrid.TextInset, 10, 700 );
        }

        if ( widget.Kind is WidgetKinds.NoticeHeading or WidgetKinds.NoticeDetail )
        {
            var heading = widget.Kind == WidgetKinds.NoticeHeading;

            return new( widget.Label, bounds.Width - 16, heading ? 13 : 12, heading ? 600 : 400 );
        }

        return widget.Look switch
        {
            WidgetLook.Check or WidgetLook.Radio => new( widget.Label, bounds.Width - 30 - (widget.IconKey is null ? 0 : 24), 12 ),
            WidgetLook.Action => new( widget.Label, bounds.Width - (widget.IconKey is null ? 18 : 42) ),
            WidgetLook.Link or WidgetLook.Segment => new( widget.Label, bounds.Width, 12 ),
            WidgetLook.Pill => new( widget.Label, bounds.Width - (widget.Opens ? 21 : 0), widget.Opens ? 13 : 12, widget.Opens ? 700 : 400 ),
            _ => GenericWidgetBox( bounds, widget )
        };
    }

    private static LabelBox GenericWidgetBox( Rect2 bounds, WidgetVisual widget )
    {
        var width = bounds.Width;
        if ( widget.Shortcut is { Length: > 0 } shortcut )
        {
            width -= MathF.Min( bounds.Width * 0.45f, shortcut.Length * 6 + 16 ) + 10;
        }

        return new( widget.Label, width - (widget.Centered ? 8 : 16), widget.Kind == WidgetKinds.Hint ? 11 : 13 );
    }

    private static IEnumerable<LabelBox> MenuBoxes( SkiaTextLayoutEngine text, Rect2 bounds, WidgetVisual widget, string language )
    {
        var width = bounds.Width - 62 - (widget.Opens ? 18 : 0);
        if ( widget.Shortcut is { Length: > 0 } shortcut )
        {
            var keys = shortcut.Split( " / " );
            width -= keys.Sum( key => Measure( text, key, 11, 400, language ) + 12 ) + 4 * (keys.Length - 1) + 8;
        }

        var detail = widget.Detail ?? "";
        var detailWidth = MathF.Min( Measure( text, detail, 12, 400, language ), (bounds.Width - 40) * 0.45f );
        if ( detail.Length > 0 )
        {
            width -= detailWidth + 8;
        }

        yield return new( widget.Label, width, 13, widget.Look == WidgetLook.Back ? 600 : 400 );
        yield return new( detail, detailWidth, 12 );
    }

    private static float Measure( SkiaTextLayoutEngine text, string value, float size, int weight, string language ) =>
        text.Layout( value, new( FontNames.Sans, size, weight ), null, language ).Size.Width;

    private static void AuditLabel( SkiaTextLayoutEngine text, string owner, LabelBox english, LabelBox chinese, HashSet<string> errors )
    {
        if ( !chinese.Value.Any( character => character is >= '\u3400' and <= '\u9fff' ) )
        {
            return;
        }

        var style = new TextStyle( FontNames.Sans, chinese.Size, chinese.Weight );
        var layout = text.Layout( chinese.Value, style, chinese.Wrap, UiLanguageNames.SimplifiedChinese );
        if ( layout.Size.Width <= chinese.Width + LocalLimits.FitTolerance )
        {
            return;
        }

        var sourceWidth = Measure( text, english.Value, english.Size, english.Weight, UiLanguageNames.English );
        if ( sourceWidth <= english.Width + LocalLimits.FitTolerance )
        {
            errors.Add( $"{owner}: {chinese.Value} ({layout.Size.Width:0.##} > {chinese.Width:0.##}); English fits: {english.Value}" );

            return;
        }

        AssertPainterEllipsis( text, chinese.Value, style, chinese.Width );
    }

    private static void AssertPainterEllipsis( SkiaTextLayoutEngine text, string value, TextStyle style, float width )
    {
        // Invoke the existing painter with its real language context; no new production seam is needed for this audit.
        using var painter = new ChromePainter( text );
        using var bitmap = new SKBitmap( 1, 1 );
        using var canvas = new SKCanvas( bitmap );
        painter.Paint( canvas, new( new( NodeLayer.Chrome, "fit-probe", 0 ), new( 0, 0, 1, 1 ), NodeSpace.Screen,
            new WidgetVisual( WidgetKinds.Label, "" ) )
        { Language = UiLanguageNames.SimplifiedChinese } );
        var context = typeof( ChromePainter ).GetField( "_context", BindingFlags.Instance | BindingFlags.NonPublic )!.GetValue( painter );
        var method = typeof( ChromeContext ).GetMethod( "FitLabel", BindingFlags.Instance | BindingFlags.NonPublic )!;
        var fitted = Assert.IsType<string>( method.Invoke( context, [value, style, MathF.Max( 0, width )] ) );
        Assert.True( fitted.Length == 0 || fitted.EndsWith( '…' ) );
        Assert.True( text.Layout( fitted, style, null, UiLanguageNames.SimplifiedChinese ).Size.Width <= MathF.Max( 0, width ) );
    }

    private static void AuditTour( SkiaTextLayoutEngine text, TourCardVisual english, TourCardVisual chinese, HashSet<string> errors )
    {
        var width = TourCardLayout.TitleBox( chinese.Panel ).Width;
        AuditLabel( text, "tour:title", new( english.Title, width, 15, 700 ), new( chinese.Title, width, 15, 700 ), errors );
        AuditLabel( text, "tour:eyebrow", new( english.Eyebrow, width, 11, 600 ), new( chinese.Eyebrow, width, 11, 600 ), errors );
        foreach ( var line in chinese.Body )
        {
            Assert.True( Measure( text, line, TourCardLayout.BodyFont.Size, 400, UiLanguageNames.SimplifiedChinese ) <= width );
        }

        for ( var index = 0; index < chinese.Tasks.Length; index++ )
        {
            var task = chinese.Tasks[index];
            var source = english.Tasks[index];
            var available = width - 26;
            if ( task.Key is { Length: > 0 } key )
            {
                available -= Measure( text, key, 11, 400, UiLanguageNames.SimplifiedChinese ) + 22;
            }

            AuditLabel( text, "tour:task", new( source.Label, available ), new( task.Label, available ), errors );
        }

        var skip = TourCardLayout.SkipBox( chinese.Panel ).Width;
        var next = TourCardLayout.NextBox( chinese.Panel ).Width;
        AuditLabel( text, "tour:skip", new( english.SkipLabel, skip ), new( chinese.SkipLabel, skip ), errors );
        AuditLabel( text, "tour:next", new( english.NextLabel, next, 13, 700 ), new( chinese.NextLabel, next, 13, 700 ), errors );
    }

    private static class LocalLimits
    {
        internal const float FitTolerance = 0.01f;

        internal const float RadialLabelWidth = 62;

        internal const int InkProbePixels = 64;
    }
}
