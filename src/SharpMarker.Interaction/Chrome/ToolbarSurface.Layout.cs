using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Widgets;
using ConfigTokens = global::SharpMarker.Config;
using FontNames = SharpMarker.Domain.FontNames;
using ProtocolNames = SharpMarker.Interaction.Names.ProtocolNames;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Chrome;

internal sealed partial class ToolbarSurface
{
    public override bool Contains( Point2 point ) => !App.ChromeHidesToolbar && Layout.Hit( point ) is not null;

    public override Claim ClaimPointer( Point2 point, MouseButton? button )
    {
        if ( button == MouseButton.Right && !App.ChromeHidesToolbar && Bounds.Contains( point ) )
        {
            return Claim.Consume;
        }

        return base.ClaimPointer( point, button );
    }

    /// <summary>A drag moves both rows together; once it ends they align again by the new position.</summary>
    protected override void GripReleased( )
    {
        _lastConfig = null;
        _lastToolbar = -1;
        Refresh( );
    }

    /// <summary>The settings the toolbar now has keep its current layout, as a drag moving it asks between rebuilds.</summary>
    internal void RetainPosition( )
    {
        _lastConfig = App.Toolbar;
        _lastToolbar = App.Revisions.Toolbar;
    }

    internal bool Shows( string id ) => Layout.Find( id ) is not null;

    private ImmutableArray<Widget> Tools( )
    {
        var toolbar = App.ShownToolbar;
        var names = ToolbarCatalog.LayoutTools( toolbar.Layout );
        if ( !App.Config.Toolbar.Enabled )
        {
            names =
            [
                CommandNames.OpenCommandPalette, CommandNames.ToggleLaserPointer, CommandNames.ToggleSpotlight, CommandNames.ToggleHighlightPointer,
                CommandNames.ToggleClickHighlights,
                CommandNames.EnterCalloutMode, CommandNames.EnterSelectMode,
                CommandNames.ToggleSceneList, CommandNames.SaveCanvasPng, CommandNames.CopyCanvasPng, CommandNames.SaveAnnotatedScreenPng,
                CommandNames.CaptureClipboardRegion,
                CommandNames.ReviewCanvasPng, CommandNames.ReviewAnnotatedScreenPng
            ];
        }

        return
        [
            .. Shown( names )
                .Select( name => ToolbarItems.IsShapes( name, toolbar ) ? ShapesButton( ) : CommandButton( name ) )
        ];
    }

    /// <summary>The names Customize leaves visible, in its order.</summary>
    private IEnumerable<string> Shown( IEnumerable<string> names )
    {
        var toolbar = App.ShownToolbar;

        return ToolbarCatalog
            .Ordered( names, toolbar )
            .Where( name => !ToolbarCatalog.Hidden( name, toolbar ) );
    }

    private string Shortcut( string name ) => string.Join( " / ", App
        .Commands.Bindings( App.Commands.Get( name )
            .Id )
        .Select( chord => chord.Display ) );

    /// <summary>
    /// The key shown under a button when shortcut keys are on: the shortest binding, so Redo shows Ctrl+Y. Escape is left out, since
    /// it closes menus first and the overlay only when nothing else is open; Exit shows Ctrl+Q. A key longer than eight characters, such as
    /// Ctrl+Alt+P, does not fit under an icon and stays in the tooltip.
    /// </summary>
    private string? KeyCaption( string name ) => App.ShownToolbar.ShortcutHints
        ? App
            .Commands.Bindings( App.Commands.Get( name )
                .Id )
            .Select( chord => chord.Display )
            .Where( display => display is not ConfigTokens.KeyNames.Escape and { Length: <= 8 } )
            .OrderBy( display => display.Length )
            .FirstOrDefault( )
        : null;

    /// <summary>Icon buttons widen a little while they carry a key caption, so a caption such as Shift+F9 fits.</summary>
    private static float ItemWidth( ToolbarConfig toolbar ) => toolbar.UseIcons ? toolbar.ShortcutHints ? 40 : 36 : 112;

    /// <summary>The button that names itself in words is wider than the icons; every other item of the strip has the same width.</summary>
    private static float ItemWidth( Widget item, float width ) => item.Id == WidgetIds.SaveStyle ? MathF.Max( SaveStyleWidth( item ), width ) : width;

    private Widget CommandButton( string name )
    {
        var command = App.Commands.Get( name );
        var binding = string.Join( " / ", App
            .Commands.Bindings( command.Id )
            .Select( chord => chord.Display ) );

        binding = ToolDragShortcuts.WithKeys( App.Config.Drawing, command.Id, App.UiText.Drag.Shortcuts, binding );

        var availability = App.Availability( name );
        Widget item =
            name.StartsWith( ProtocolNames.Enter, StringComparison.Ordinal ) ||
            name is CommandNames.ToggleShapePen or CommandNames.ToggleLaserPointer or CommandNames.ToggleSpotlight or CommandNames.ToggleHighlightPointer
                ? new Toggle( command.Id.Value, name, App.IsChecked( name ) || IsDragHint( command.Id ) )
                : new Button( command.Id.Value, name );

        return item with
        {
            Label = command.Label,
            IconKey = App.ShownToolbar.UseIcons ? ToolbarItems.Icon( name ) : null,
            Enabled = availability.Available,
            Shortcut = KeyCaption( name ),
            Hint = availability.Text ?? (binding.Length > 0 ? command.Label + " · " + binding : command.Label)
        };
    }

    private Tool? _lastDragHint;

    private bool IsDragHint( CommandId command ) => DragShortcutBindings.ToolFor( command ) is { } tool &&
        CanvasSurface.ToTool( tool ) == App.DragHintTool;

    /// <summary>The toolbar was built for these, and for the text editor's controls and the drag-tool hint as they are now.</summary>
    private bool IsBuiltFor(
        (long, long, long, long) state, long toolbar, bool hints, Size2 size, (bool, bool, PresentationMode, bool, bool, float) activity ) =>
        _lastState == state && _lastToolbar == toolbar && _lastHoldHints == hints && _lastSize == size && _lastActivity == activity &&
        _lastTyped == App.TypedControls && _lastDragHint == App.DragHintTool;

    /// <summary>
    /// Rebuilds the toolbar when what it shows changed: the session, the tools, the selection, the chrome or the toolbar's settings, as their
    /// revisions count them, or what the state does not hold: its size, the held hints, a running operation, a gesture, the presentation mode,
    /// the frozen desktop, Pen feel, ring size, the text editor's controls and the drag-tool hint. The viewport's revision counts every pan, so only
    /// the size and whether the desktop is frozen are compared.
    /// </summary>
    internal void Refresh( )
    {
        var size = LayoutSize;
        var toolbar = App.Toolbar;
        var hints = App.HoldHintsShown;
        var revisions = App.Revisions;
        var state = (revisions.Session, revisions.Tools, revisions.Selection, revisions.Chrome);
        var activity = (App.OperationBusy, App.HasGesture, App.PresentationMode, App.Viewport.Frozen is not null, App.PenFeelOpen, App.ClickRadius);
        if ( IsBuiltFor( state, revisions.Toolbar, hints, size, activity ) )
        {
            return;
        }

        _lastDragHint = App.DragHintTool;
        BeginLayoutMotion( toolbar );
        _lastActivity = activity;
        _lastState = state;
        _lastToolbar = revisions.Toolbar;
        _lastConfig = toolbar;
        _lastHoldHints = hints;
        _lastSize = size;
        _lastTyped = App.TypedControls;
        _reduced = true;
        if ( toolbar is { Visible: false } or { Display: ToolbarDisplay.Hidden } || App.ChromeHidesToolbar || size.Width < 64 || size.Height < 124 )
        {
            Arrange( new Row( SurfaceNames.Toolbar, [] ), default );

            return;
        }

        if ( ShouldUseRestore( toolbar, size ) )
        {
            ArrangeRestore( size );

            return;
        }

        _reduced = false;
        if ( !App.Config.Toolbar.Enabled )
        {
            Arrange( new Row( SurfaceNames.Toolbar, Tools( ) ), new( 0, 0, size.Width, 36 ) );

            return;
        }

        var shown = App.ShownToolbar;
        var strip = Strip( shown, size );
        var styles = StyleRow( ) with { VerticalPadding = ToolbarStyles.Padding };
        var islands = Islands( strip, shown );
        var stripWidth = Measure( strip, shown ).Width;
        var styleWidth = styles.Children.Sum( item => item.PreferredWidth ?? 48 );
        var width = MathF.Min( size.Width, MathF.Max( stripWidth, styleWidth ) );
        var stripHeight = ToolbarSpacing.StripHeightPixels;
        var fullHeight = stripHeight + ToolbarSpacing.IslandGapPixels + ToolbarSpacing.StyleHeightPixels;
        var height = styles.Children.IsEmpty ? stripHeight : fullHeight;

        // The saved position places the icon row alone, so a tool whose style row is wider, narrower or absent never moves it. Both
        // rows align by the same fraction: left-docked rows share their left edge, centred rows their centre, right-docked rows their
        // right edge, and each stays on the output.
        // An 8 px margin keeps the toolbar floating clear of the output's edges, like its panels.
        var margin = MathF.Min( ToolbarSpacing.OutputMarginPixels, MathF.Max( 0, (size.Width - width) / 2 ) );
        _anchor = new( MathF.Min( size.Width, stripWidth ) + 2 * margin, fullHeight + 2 * margin );
        var left = margin + toolbar.PositionX * MathF.Max( 0, size.Width - 2 * margin - width );
        var top = margin + toolbar.PositionY * MathF.Max( 0, size.Height - _anchor.Height );
        var tools = new Row( WidgetIds.Strip, islands )
        {
            FitContent = true,
            Gap = ToolbarSpacing.IslandGapPixels,
            Align = toolbar.PositionX,
            PreferredHeight = stripHeight
        };

        Widget content = styles.Children.IsEmpty ? tools : new Column( SurfaceNames.Toolbar, [tools, styles with { Align = toolbar.PositionX }] )
        {
            Gap = ToolbarSpacing.IslandGapPixels
        };

        Arrange( content, new( left, top, left + width, top + height ) );
    }

    private System.Collections.Generic.List<Widget> Strip( ToolbarConfig toolbar, Size2 size )
    {
        var tools = Tools( );
        var strip = new System.Collections.Generic.List<Widget>
        {
            new Button( WidgetIds.Grip, "" )
            {
                Label = App.UiText.Toolbar.Move,
                IconKey = toolbar.UseIcons ? ProtocolNames.ChromeDrag : null,
                Hint = toolbar.Pinned
                    ? App.UiText.Toolbar.UnpinToMoveTheToolbar
                    : App.UiText.Toolbar.DragHideDisplayKeyboard( Shortcut( CommandNames.ToggleToolbar ),
                         Shortcut( CommandNames.CycleToolbarDisplay ), Shortcut( CommandNames.FocusToolbar ) )
            }
        };

        strip.AddRange( tools );
        // The History setting hides its island as a whole; More then lists what it held, as it lists what a narrow toolbar dropped.
        var history = toolbar.History ? ToolbarCatalog.History : [];
        foreach ( var name in Shown( history )
                     .Concat( Shown( ToolbarCatalog.Window ) ) )
        {
            strip.Add( CommandButton( name ) );
        }

        strip.Add( new Button( WidgetIds.Layout, WidgetCommands.ToolbarLayout )
        {
            Label = App.UiText.Toolbar.Layout,
            IconKey = toolbar.UseIcons ? ProtocolNames.ChromeLayout : null
        } );

        strip.Add( new Toggle( WidgetIds.Pin, WidgetCommands.ToolbarPin, toolbar.Pinned )
        {
            Label = App.UiText.Toolbar.Pin,
            Hint = App.UiText.Toolbar.LockPosition,
            IconKey = toolbar.UseIcons ? ProtocolNames.ChromePin : null
        } );

        if ( toolbar.Presets )
        {
            strip.AddRange( PresetButtons( ) );
            strip.Add( CommandButton( CommandNames.ChooseStylePreset ) );
        }

        strip.Add( new Button( WidgetIds.Overflow, WidgetCommands.ToolbarOverflow )
        {
            Label = App.UiText.Toolbar.More,
            IconKey = toolbar.UseIcons ? ProtocolNames.HistoryMore : null
        } );

        Trim( strip, tools, toolbar, size.Width );

        return strip;
    }

    /// <summary>
    /// Takes items off a strip wider than <paramref name="available"/>, measuring it as they go. Highlight pointer and the palette move to More
    /// first. Numbered slots give way together before the named preset button and tools. Select, Pen and the eraser, the grip and More always stay.
    /// </summary>
    private static void Trim( System.Collections.Generic.List<Widget> strip, ImmutableArray<Widget> tools, ToolbarConfig toolbar, float available )
    {
        var measure = Measure( strip, toolbar );
        if ( measure.Width > available )
        {
            RemoveAll( strip, measure, static item => item.Id == CommandIds.PresentToggleHighlightPointer );
        }

        if ( measure.Width > available )
        {
            RemoveAll( strip, measure, static item => item.Id == CommandIds.InputOpenCommandPalette );
        }

        if ( measure.Width > available )
        {
            RemoveAll( strip, measure, IsPresetButton );
        }

        if ( measure.Width > available )
        {
            RemoveAll( strip, measure, static item => item.Id == CommandIds.StyleChooseStylePreset );
        }

        for ( var index = tools.Length - 1; index >= 0 && measure.Width > available; index-- )
        {
            if ( !IsCore( tools[index].Id ) )
            {
                Remove( strip, measure, tools[index] );
            }
        }

        for ( var index = strip.Count - 1; index >= 0 && measure.Width > available; index-- )
        {
            if ( strip[index].Id is not (TokenNames.Grip or TokenNames.Overflow) && !IsCore( strip[index].Id ) )
            {
                measure.Remove( strip[index] );
                strip.RemoveAt( index );
            }
        }
    }

    /// <summary>The tools a narrow toolbar keeps to the last: Select, Pen and the object eraser.</summary>
    private static bool IsCore( string id ) => id is CommandIds.ToolSelect or CommandIds.ToolPen or CommandIds.ToolEraser;

    /// <summary>
    /// The style row as wide as the output allows. Quick colours give way first, six, then four, then none, since the colour chip
    /// still opens the whole palette; only then do the last controls move into "More styles…".
    /// </summary>
    private Row StyleRow( )
    {
        var styles = ToolbarStyles.Create( App );
        var available = MathF.Max( 0, LayoutSize.Width - 16 - 2 * styles.Padding );
        if ( styles.Children.Sum( item => item.PreferredWidth ?? 48 ) <= available )
        {
            return styles;
        }

        var swatches = styles
            .Children.OfType<Swatch>( )
            .ToList( );

        foreach ( var keep in new[] { 6, 4, 0 }.Where( keep => keep < swatches.Count ) )
        {
            var fewer = styles
                .Children.Where( item => item is not Swatch swatch || swatches.IndexOf( swatch ) < keep )
                .ToArray( );

            if ( fewer.Sum( item => item.PreferredWidth ?? 48 ) <= available )
            {
                return styles with { Items = [.. fewer] };
            }
        }

        var items = styles
            .Children.Where( item => item is not Swatch )
            .ToList( );

        while ( items.Count > 0 && items.Sum( item => item.PreferredWidth ?? 48 ) + 112 > available )
        {
            items.RemoveAt( items.Count - 1 );
        }

        items.Add( new Button( WidgetIds.StyleMore, WidgetCommands.ToolbarStyle ) { Label = App.UiText.Toolbar.MoreStyles, PreferredWidth = 112 } );

        return styles with { Items = [.. items] };
    }

    /// <summary>
    /// A tooltip lines up with the control it describes and sits below the whole toolbar, sized to its text: right under a style row
    /// control, as in Wayscriber, and never over the style row for a button above it.
    /// </summary>
    protected override Rect2 TooltipAnchor( string owner ) => OwnerBounds( owner ) is { } control
        ? new( control.Left, Bounds.Top, control.Right, MathF.Max( control.Bottom, Bounds.Bottom ) )
        : Bounds;

    protected override Size2 TooltipSize( string text ) =>
        new( MathF.Ceiling( App.ShapeContext.TextLayout.Layout( text, new( FontNames.Sans, 12 ), null, App.UiText.Language )
                 .Size.Width ) +
             24, 28 );

    protected override Outcome Activate( Widget widget )
    {
        if ( widget is Button { Command: ProtocolNames.ToolbarOverflow or ProtocolNames.ToolbarLayout or ProtocolNames.ToolbarStyle } button )
        {
            return App.OpenToolbarMenu( button.Command[ProtocolNames.Toolbar.Length..], Shown( Layout.Find( button.Id )!.Bounds ) );
        }

        if ( widget is Button { Command: StampNames.OpenMenu } stamp )
        {
            return App.OpenToolbarMenu( StampNames.Pane, Shown( Layout.Find( stamp.Id )!.Bounds ) );
        }

        if ( widget is Toggle { Command: ProtocolNames.ToolbarPenFeel } feel )
        {
            return App.OpenPenFeel( Shown( Layout.Find( feel.Id )!.Bounds ) );
        }

        if ( widget is Button { Command: ProtocolNames.ToolbarPicker or WidgetCommands.ToolbarFillColor or WidgetCommands.ToolbarNoteColor } chip )
        {
            return App.ActivateToolbar( chip.Command, Shown( Layout.Find( chip.Id )!.Bounds ) );
        }

        if ( widget is Toggle { Command: ProtocolNames.ToolbarShapes } shapes )
        {
            return ActivateShapes( shapes );
        }

        return base.Activate( widget );
    }

    public override Outcome Handle( InputEvent input )
    {
        if ( TrySettleLayoutMotion( input ) )
        {
            return Outcome.Consumed;
        }

        if ( ResizeWheel( input ) is { } resized )
        {
            return resized;
        }

        if ( input is not (PointerMoved or PointerFrame or Tick) )
        {
            Refresh( );
        }

        if ( input is PointerMoved moved )
        {
            _pointerInside = Bounds.Contains( moved.Position );
        }
        else if ( input is PointerLeft )
        {
            _pointerInside = false;
        }
        else if ( input is FocusChanged { Keyboard: true, Gained: true } shown )
        {
            _fade.Show( shown.Timestamp );
        }
        else if ( input is Tick tick )
        {
            _fade.Tick( tick.Timestamp, App.DrawnAt, Held );
            TickLayoutMotion( tick.Timestamp );
        }

        if ( input is PointerButton { Button: MouseButton.Right, Pressed: true } right && OpensToolbarMenu( right.Position ) )
        {
            return App.OpenChromeMenu( ChromeMenuNames.Toolbar, Shown( Bounds ) );
        }

        return base.Handle( input );
    }

    /// <summary>A right press on no widget opens the toolbar's menu, unless the toolbar is shrunk or a value entry or a drag holds it.</summary>
    private bool OpensToolbarMenu( Point2 point ) => !App.ChromeShrinksToolbar && !HoldsGesture && Layout.Hit( point ) is null;
}
