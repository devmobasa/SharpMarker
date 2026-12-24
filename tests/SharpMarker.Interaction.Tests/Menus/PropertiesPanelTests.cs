using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>The grouped Properties panel through the real router: sections, rows, hints, choices, keyboard and pointer paths.</summary>
public sealed class PropertiesPanelTests
{
    [Theory]
    [InlineData( "text", "Text", "Style,Text,Background,Transform,Arrange,Object,Presets" )]
    [InlineData( "note", "Sticky note", "Style,Text,Background,Transform,Arrange,Object,Presets" )]
    [InlineData( "arrow", "Arrow", "Style,Arrow,Transform,Arrange,Object,Presets" )]
    [InlineData( "rectangle", "Rectangle", "Style,Transform,Arrange,Object,Presets" )]
    [InlineData( "redaction", "Redaction", "Redaction,Transform,Arrange,Object" )]
    [InlineData( "image", "Image", "Style,Image,Transform,Arrange,Object" )]
    public void OnlyTheSectionsThatApplyToTheSelectionAppearUnderItsName( string kind, string title, string sections )
    {
        var s = Open( kind, tall: true );
        var nodes = s.App.Build( );
        Assert.Contains( nodes, node => node.Key.Owner == "properties:header" && node.Payload is WidgetVisual visual && visual.Label == title );
        var headers = nodes
            .Where( node => node.Payload is WidgetVisual { Kind: WidgetKind.SectionHeader } )
            .Select( node => (( WidgetVisual ) node.Payload).Label );

        Assert.Equal( sections, string.Join( ",", headers ) );
    }

    [Fact]
    public void ThePaletteChipsSitDirectlyUnderTheColourTheySetAndRecolourIt( )
    {
        var s = Open( "rectangle" );
        var nodes = s.App.Build( );
        var color = nodes.Single( node => node.Key.Owner == "properties:stroke" );
        var chip = nodes.Single( node => node.Key.Owner == "properties:color:2" );
        Assert.Equal( color.Bounds.Bottom, chip.Bounds.Top );
        Assert.Equal( color.Bounds.Left + PanelGrid.ValueColumn, nodes.Single( node => node.Key.Owner == "properties:color:0" )
            .Bounds.Left );

        s
            .Press( chip.Bounds.Center.X, chip.Bounds.Center.Y )
            .Release( );

        Assert.Equal( s
            .App.State.StyleLibrary.Palettes[0]
            .Colors[2], s.Scene.Shapes[0].Style.Stroke );

        Assert.Equal( "#409CFF", Assert.IsType<WidgetVisual>( s
                .App.Build( )
                .Single( node => node.Key.Owner == "properties:stroke" )
                .Payload )
            .Detail );
    }

    [Fact]
    public void GroupAndUngroupAppearOnlyWhenTheyCanApply( )
    {
        var single = Open( "rectangle" );
        Assert.DoesNotContain( single.App.Build( ), node => node.Key.Owner is "properties:group_selection" or "properties:ungroup_selection" );

        var pair = ContextSurfaceTests
            .TwoRectangles( )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.OpenSelectionProperties );

        Assert.Contains( pair.App.Build( ), node => node.Key.Owner == "properties:group_selection" );
        Assert.DoesNotContain( pair.App.Build( ), node => node.Key.Owner == "properties:ungroup_selection" );

        var group = pair
            .App.Build( )
            .Single( node => node.Key.Owner == "properties:group_selection" ).Bounds.Center;

        pair
            .Press( group.X, group.Y )
            .Release( );

        Assert.All( pair.Scene.Shapes, shape => Assert.NotNull( shape.Group ) );
        Assert.Contains( pair.App.Build( ), node => node.Key.Owner == "properties:ungroup_selection" );
        Assert.DoesNotContain( pair.App.Build( ), node => node.Key.Owner == "properties:group_selection" );
    }

    [Fact]
    public void UnavailableRowsExplainThemselvesInlineOnceAndShowNoDetachedBubble( )
    {
        var s = Open( "rectangle", tall: true );
        var hints = Hints( s );
        Assert.Equal( ["Choose a style preset first"], hints );

        var locked = Open( "rectangle", tall: true )
            .Command( CommandNames.LockSelection );

        // Every disabled row of a locked selection has the same reason, so the one hint at the top explains them all.
        Assert.Equal( ["Locked. Unlock it to change these settings."], Hints( locked ) );
        Assert.Contains( locked.App.Build( ), node => node.Key.Owner == "properties:duplicate_selected" && node.Payload is WidgetVisual { Enabled: false } );

        var apply = locked
            .App.Build( )
            .Single( node => node.Key.Owner == "properties:apply_style_preset" ).Bounds.Center;

        locked
            .Move( apply.X, apply.Y )
            .Advance( 1000 );

        Assert.DoesNotContain( locked.App.Build( ), node => node.Key.Owner == "properties:tooltip" );
    }

    [Fact]
    public void ASegmentChoosesItsValueInOneStepInsteadOfCycling( )
    {
        var s = Open( "arrow" );
        var before = s.UndoCount;
        var both = s
            .App.Build( )
            .Single( node => node.Key.Owner == "properties:heads:Both" ).Bounds.Center;

        s
            .Press( both.X, both.Y )
            .Release( );

        Assert.Equal( ArrowHeads.Both, Assert.IsType<ArrowShape>( s.Scene.Shapes[0] )
            .Heads );

        Assert.Equal( before + 1, s.UndoCount );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "properties:heads:Both" && node.Payload is WidgetVisual { Checked: true } );

        // Choosing the chosen value again changes nothing.
        s
            .Press( both.X, both.Y )
            .Release( );

        Assert.Equal( before + 1, s.UndoCount );
    }

    [Fact]
    public void AddBackgroundAndAddFillApplyAColourFromTheirOwnRow( )
    {
        var text = Open( "text" );
        Assert.Contains( text.App.Build( ), node => node.Key.Owner == "properties:add-background" && node.Payload is WidgetVisual { Label: "Add" } );
        Click( text, "properties:add-background" );
        Assert.Equal( text.App.State.NextNoteColor, Assert.IsType<TextShape>( text.Scene.Shapes[0] )
            .TextStyle.Background );

        // The background link is short so the hex fits; its full name is its tooltip.
        var remove = text
            .App.Build( )
            .Single( node => node.Key.Owner == "properties:clear-background" );

        Assert.Equal( "Remove", Assert.IsType<WidgetVisual>( remove.Payload )
            .Label );

        text
            .Move( remove.Bounds.Center.X, remove.Bounds.Center.Y )
            .Advance( 300 );

        Assert.Contains( text.App.Build( ), node => node.Key.Owner == "properties:tooltip" && node.Payload is WidgetVisual { Label: "Remove background" } );

        var box = Open( "rectangle" );
        Click( box, "properties:add-fill" );
        Assert.Equal( box.Scene.Shapes[0].Style.Stroke, box.Scene.Shapes[0].Style.Fill );
        Click( box, "properties:clear-fill" );
        Assert.Null( box.Scene.Shapes[0].Style.Fill );
    }

    [Fact]
    public void TabReachesEveryControlOfARowInReadingOrderAndSkipsHeadersAndHints( )
    {
        var s = Open( "arrow", tall: true );
        var visited = new System.Collections.Generic.List<string>( );
        for ( var index = 0; index < 40; index++ )
        {
            s.Key( TestKeys.Tab );
            var focused = s
                .App.Build( )
                .Single( node => node.Key.Owner.StartsWith( "properties:", StringComparison.Ordinal ) && node.Payload is WidgetVisual { Focused: true } );

            var visual = Assert.IsType<WidgetVisual>( focused.Payload );
            Assert.DoesNotContain( visual.Kind, new[] { WidgetKind.SectionHeader, WidgetKind.Caption, WidgetKind.CaptionHint } );
            visited.Add( focused.Key.Owner["properties:".Length..] );
        }

        Assert.Equal( ["stroke", "color:0", "color:1"], visited.Take( 3 ) );
        Assert.True( visited.IndexOf( "arrowStyle:Standard" ) + 1 == visited.IndexOf( "arrowStyle:Pointy" ) );
        Assert.Contains( "rotate_selection_clockwise", visited );
        Assert.Contains( "delete_selected", visited );
    }

    [Fact]
    public void ArrowKeysReachTheSlidersInsideToolbarPopupRows( )
    {
        var s = Scenario.Start( );
        s.App.OpenToolbarMenu( "style", new( 20, 20, 60, 60 ) );
        for ( var step = 0;
             step < 6 &&
             !s
                 .App.Build( )
                 .Any( node => node.Key.Owner == "toolbar-popup:width" && node.Payload is WidgetVisual { Focused: true } );
             step++ )
        {
            s.Key( TestKeys.Down );
        }

        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "toolbar-popup:width" && node.Payload is WidgetVisual { Focused: true } );
        var before = s.Session.Tools.StyleFor( Tool.Pen ).Width;

        s.Key( TestKeys.Right );
        Assert.True( s.Session.Tools.StyleFor( Tool.Pen )
                         .Width >
                     before );
    }

    [Fact]
    public void IconButtonsShowTheirNameBesideThemAndRowsWithLabelsShowNoTooltip( )
    {
        var s = Open( "rectangle", tall: true );
        var icon = s
            .App.Build( )
            .Single( node => node.Key.Owner == "properties:bring_selection_to_front" ).Bounds;

        s
            .Move( icon.Center.X, icon.Center.Y )
            .Advance( 300 );

        var tooltip = s
            .App.Build( )
            .Single( node => node.Key.Owner == "properties:tooltip" );

        Assert.Equal( "Bring selection to front", Assert.IsType<WidgetVisual>( tooltip.Payload )
            .Label );

        Assert.Equal( icon.Left, tooltip.Bounds.Left );
        Assert.Equal( icon.Bottom + 8, tooltip.Bounds.Top );

        var color = s
            .App.Build( )
            .Single( node => node.Key.Owner == "properties:stroke" ).Bounds.Center;

        s
            .Move( color.X, color.Y )
            .Advance( 1000 );

        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "properties:tooltip" );
    }

    [Fact]
    public void PressingAnInlineSliderLabelFocusesTheRowWithoutChangingTheValue( )
    {
        var s = Open( "rectangle" );
        var opacity = s
            .App.Build( )
            .Single( node => node.Key.Owner == "properties:opacity" ).Bounds;

        var before = s.UndoCount;
        s
            .Press( opacity.Left + 12, opacity.Center.Y )
            .Move( opacity.Left + 20, opacity.Center.Y )
            .Release( );

        Assert.Equal( before, s.UndoCount );
        Assert.Equal( 1, s.Scene.Shapes[0].Style.Opacity );

        var track = Slider.Track( opacity, inline: true );
        s
            .Press( track.Left + track.Width / 2, track.Top )
            .Release( );

        Assert.Equal( before + 1, s.UndoCount );
        Assert.InRange( s.Scene.Shapes[0].Style.Opacity, 0.45f, 0.55f );
    }

    [Fact]
    public void ScrollingMovesWholeRowsWhileThePanelStaysInPlace( )
    {
        var s = Open( "arrow" );
        var panel = s
            .App.Build( )
            .Single( node => node.Key.Owner == "properties:panel" ).Bounds;

        var header = s
            .App.Build( )
            .Single( node => node.Key.Owner == "properties:header" ).Bounds.Center;

        var first = FirstRow( s );
        for ( var step = 0; step < 6; step++ )
        {
            s
                .Move( header.X, header.Y )
                .Scroll( -1 );

            Assert.Equal( panel, s
                .App.Build( )
                .Single( node => node.Key.Owner == "properties:panel" )
                .Bounds );
        }

        Assert.NotEqual( first, FirstRow( s ) );
        Assert.All( s
            .App.Build( )
            .Where( node => node.Key.Owner.StartsWith( "properties:", StringComparison.Ordinal ) &&
                            node.Payload is WidgetVisual &&
                            node.Key.Owner != "properties:tooltip" ), node => Assert.True( node.Bounds.Bottom <= panel.Bottom ) );
    }

    private static string FirstRow( Scenario s ) => s
        .App.Build( )
        .Where( node => node.Key.Owner.StartsWith( "properties:", StringComparison.Ordinal ) &&
                        node.Payload is WidgetVisual { Kind: not (WidgetKind.Panel or WidgetKind.PanelHeader) } &&
                        node.Key.Owner != "properties:scroll" )
        .MinBy( node => node.Bounds.Top )!.Key.Owner;

    private static string[] Hints( Scenario s ) =>
    [
        .. s
            .App.Build( )
            .Where( node => node.Payload is WidgetVisual { Kind: WidgetKind.CaptionHint } )
            .Select( node => (( WidgetVisual ) node.Payload).Label )
    ];

    private static void Click( Scenario s, string owner )
    {
        var center = s
            .App.Build( )
            .Single( node => node.Key.Owner == owner ).Bounds.Center;

        s
            .Press( center.X, center.Y )
            .Release( );
    }

    /// <summary>One object of a kind, selected, with Properties opened by the context key.</summary>
    private static Scenario Open( string kind, bool tall = false )
    {
        var session = Session.Create( );
        var style = session.Tools.StyleFor( Tool.Pen );
        var assets = ImmutableDictionary<AssetId, AssetInfo>.Empty;
        Shape shape = kind switch
        {
            "text" or "note" => new TextShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 120, 200 ), 0 ),
                Style = style,
                Text = "Agenda",
                TextStyle = session.Tools.Text with { Background = kind == "note" ? new Rgba( 255, 240, 140 ) : null },
                WrapWidth = kind == "note" ? 220 : null
            },
            "arrow" => new ArrowShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 120, 200 ), 0 ),
                Style = style,
                End = new( 160, 40 )
            },
            "redaction" => new RedactionShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 120, 200 ), 0 ),
                Style = style,
                Area = new( RedactionAreaKind.Rectangle, new( 120, 60 ) ),
                Mode = RedactionMode.Secure,
                Strength = 12
            },
            "image" => ImageEditingTests
                .ImageSession( )
                .Document.Scenes[0]
                .Shapes[0],
            _ => new RectangleShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 120, 200 ), 0 ),
                Style = style,
                Size = new( 100, 60 )
            }
        };

        if ( kind == "image" )
        {
            assets = ImageEditingTests.ImageSession( ).Document.Assets;
        }

        session = session with { Document = session.Document with { Scenes = [session.Document.Scenes[0] with { Shapes = [shape] }], Assets = assets } };

        return Scenario
            .Start( session: session, size: new( 1000, tall ? 1200 : 640 ) )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Key( TestKeys.Menu );
    }
}
