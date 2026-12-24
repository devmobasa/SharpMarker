using System.Collections.Immutable;
using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Interaction.Widgets;
using PropertyNames = SharpMarker.Interaction.Names.PropertyNames;
using ProtocolNames = SharpMarker.Interaction.Names.ProtocolNames;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Boards;

/// <summary>
/// The board editor: a board's name, colour, paper, pen and pin, changed in a draft the canvas shows at once. Done, Enter or a press
/// outside keeps the draft, a right press then going on to open the menu where it was; Cancel, Escape, the overlay losing focus, and any
/// other way it closes, such as another panel opening or the shown page changing, give it up. The colour picker and the name prompt open
/// over it and write into the draft. The live desktop's board keeps its look, so only its name and pin change here.
/// </summary>
internal sealed class BoardEditorSurface : WidgetSurface<IBoardEditorWidgetsContext>
{
    internal static readonly SurfaceId SurfaceId = new( SurfaceNames.BoardEditor );

    internal const float Width = 320;

    private const float HeaderHeight = 40;

    private const float Inset = 8;

    private static readonly Rgba Clear = new( 0, 0, 0, 0 );

    private readonly IBoardEditorContext _editor;

    private readonly Board _board;

    private Board _draft;

    private ImmutableArray<Widget> _rows = [];

    private readonly ScrollAccumulator _wheel = new( );

    /// <summary>The first row shown, where the panel is shorter than its rows; kept as the draft changes and the output resizes.</summary>
    private int _scroll;

    private int _visible;

    private DisplayNode? _header;

    public BoardEditorSurface( IBoardEditorWidgetsContext app, IBoardEditorContext editor, Board board )
        : base( app, SurfaceId.Value, new Column( SurfaceId.Value, [] ), default, modal: true )
    {
        _editor = editor;
        _board = board;
        _draft = board;
        Refresh( );
    }

    public override SurfaceTraits Traits => base.Traits | SurfaceTraits.Context | SurfaceTraits.ClosesOnLanguageChange;

    public override bool WantsKeys => true;

    public override void Reflow( ) => Refresh( );

    public override void Closed( ) => _editor.Closed( );

    protected override Rect2 ContentBounds( Rect2 bounds ) => new( bounds.Left + Inset, bounds.Top + HeaderHeight,
        MathF.Max( bounds.Left + Inset, bounds.Right - Inset ), MathF.Max( bounds.Top + HeaderHeight, bounds.Bottom - Inset ) );

    public override Outcome Handle( InputEvent input ) => input switch
    {
        InteractionCanceled { Reason: TokenNames.OutsidePress } => Keep( ),
        Scrolled scroll when Layout.Hit( scroll.Position )
            ?.Widget is not Slider => Scroll( scroll ),
        FocusChanged { Gained: false } => Close( ),
        KeyEvent { Pressed: true, Key: KeyCode.Enter } when !base.Traits.HasFlag( SurfaceTraits.AcceptsText ) => Done( ),
        _ => base.Handle( input )
    };

    protected override void Reveal( Widgets.List list, int row )
    {
        _scroll = row < _scroll ? row : row >= _scroll + _visible ? row - _visible + 1 : _scroll;
        Refresh( );
    }

    protected override int LastScrollOffset( Widgets.List list ) => LastOffset;

    private int LastOffset => Math.Max( 0, _rows.Length - _visible );

    private Outcome Scroll( Scrolled scroll )
    {
        _scroll = Math.Clamp( _scroll - _wheel.Take( scroll ), 0, LastOffset );
        Refresh( );

        return Outcome.Consumed;
    }

    /// <summary>The spacing slider changes the draft, which the canvas shows as it moves; letting it go keeps it in the draft.</summary>
    protected override IPropertyEdit BeginEdit( string property ) => new DraftEdit( this, _draft );

    protected override Outcome Activate( Widget widget )
    {
        var command = widget switch
        {
            Button button => button.Command,
            Toggle toggle => toggle.Command,
            ColorField field => field.Command,
            _ => null
        };

        var look = _draft.Look;

        return command switch
        {
            ProtocolNames.BoardName => _editor.Name( _draft.Name, name => Update( _draft with { Name = name } ) ),
            ProtocolNames.BoardCustom => Pick( look.Color ?? BoardColors.Whiteboard, widget, color => Colored( color ) ),
            ProtocolNames.BoardTransparent => Update( _draft with { Look = look with { Color = null } } ),
            ProtocolNames.BoardPenKeep => Update( _draft with { Pen = BoardPen.Keep } ),
            ProtocolNames.BoardPenContrast => Update( _draft with { Pen = BoardPen.Contrast } ),
            ProtocolNames.BoardPenOwn => Update( _draft with
            {
                Pen = new( _draft.Pen.Color ??
                           App.Session.Tools.StyleFor( Tool.Pen )
                               .Stroke, false )
            } ),
            ProtocolNames.BoardPenColor => Pick( _draft.Pen.Color ?? BoardColors.Whiteboard, widget, color => _draft with { Pen = new( color, false ) } ),
            ProtocolNames.BoardPinned => Update( _draft with { Pinned = !_draft.Pinned } ),
            ProtocolNames.BoardPersist => Update( _draft with { Persist = !_draft.Persist } ),
            ProtocolNames.BoardCancel => Close( ),
            ProtocolNames.BoardDone => Done( ),
            { } paper when paper.StartsWith( ProtocolNames.BoardPaper, StringComparison.Ordinal ) => Update( _draft with
            {
                Look = look with { Paper = look.Paper with { Kind = Enum.Parse<PaperKind>( paper[ProtocolNames.BoardPaper.Length..] ) } }
            } ),
            { } preset when preset.StartsWith( ProtocolNames.BoardColor, StringComparison.Ordinal ) => Update(
                Colored( BoardColors.Presets[int.Parse( preset[ProtocolNames.BoardColor.Length..], CultureInfo.InvariantCulture )].Color ) ),
            _ => base.Activate( widget )
        };
    }

    public override void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        base.Build( builder, layout );
        var bounds = ScreenBounds;
        if ( bounds.IsEmpty )
        {
            return;
        }

        var header = new Rect2( bounds.Left, bounds.Top, bounds.Right, bounds.Top + HeaderHeight );
        var title = _draft.Name;
        if ( _header is null || _header.Bounds != header || _header.Payload is not WidgetVisual { Label: var shown } || shown != title )
        {
            _header = new( new( NodeLayer.Chrome, SurfaceId.Value + NodeOwners.Header, 0 ), header, NodeSpace.Screen,
                new WidgetVisual( WidgetKind.PanelHeader, title ) { Detail = App.UiText.BoardEditor.ThisSessionSBoard } );
        }

        builder.Add( _header );
    }

    private Board Colored( Rgba color ) => _draft with { Look = _draft.Look with { Color = color } };

    /// <summary>
    /// Opens the colour picker over the editor: the colour it opens at, and what it shows after, go into the draft at once, so keeping it
    /// untouched keeps that colour; giving it up puts the draft back as it was.
    /// </summary>
    private Outcome Pick( Rgba color, Widget widget, Func<Rgba, Board> drafted )
    {
        var before = _draft;
        var anchor = Anchor( widget );
        Update( drafted( color ) );

        return _editor.PickColor( color, anchor, chosen => Update( drafted( chosen ) ), ( ) => Update( before ) );
    }

    /// <summary>Shows the changed draft on the canvas and in the rows, while the editor is open; its picker or prompt may answer later.</summary>
    private Outcome Update( Board draft )
    {
        if ( !_editor.IsOpen( this ) )
        {
            return Outcome.Consumed;
        }

        _draft = draft;
        _editor.Show( draft );
        _rows = [];
        Refresh( );

        return Outcome.Consumed;
    }

    /// <summary>Keeps the draft and closes; nothing changes for a draft that changed nothing.</summary>
    private Outcome Done( )
    {
        var outcome = Keep( );
        _editor.Close( Id );

        return outcome;
    }

    private Outcome Keep( ) => _draft == _board ? Outcome.Consumed : _editor.Keep( _draft );

    private Outcome Close( )
    {
        _editor.Close( Id );

        return Outcome.Consumed;
    }

    private Rect2 Anchor( Widget widget ) => Layout.Find( widget.Id )
                                                 ?.Bounds ??
                                             ScreenBounds;

    private void Refresh( )
    {
        if ( _rows.IsEmpty )
        {
            _rows = Rows( );
        }

        var free = App.FreeArea;
        var width = MathF.Min( Width, free.Width );
        var height = MathF.Min( free.Height, HeaderHeight + _rows.Sum( row => row.PreferredHeight ?? PanelGrid.RowHeight ) + Inset );
        var left = free.Left + (free.Width - width) / 2;
        var top = free.Top + (free.Height - height) / 2;
        _visible = Math.Min( _rows.Length, Math.Max( 1, ( int ) ((height - HeaderHeight - Inset) / PanelGrid.RowHeight) ) );
        _scroll = Math.Clamp( _scroll, 0, LastOffset );
        Arrange( new Widgets.List( SurfaceId.Value, _rows, _scroll, _visible ), new( left, top, left + width, top + height ) );
    }

    private ImmutableArray<Widget> Rows( )
    {
        var rows = new System.Collections.Generic.List<Widget>
        {
            Labeled( WidgetIds.Name, App.UiText.BoardEditor.Name,
                new Button( WidgetIds.BoardName, WidgetCommands.BoardName ) { Label = _draft.Name, Look = WidgetLook.Pill,
                     Hint = App.UiText.BoardEditor.RenameTheBoard } )
        };

        if ( _draft.Id == BoardId.Overlay )
        {
            rows.Add( new Caption( WidgetIds.Overlay ) { Label = App.UiText.BoardEditor.LiveDesktopBoardStaysClear, Muted = true } );
        }
        else
        {
            Look( rows );
            Pen( rows );
        }

        rows.Add( Check( WidgetIds.Pinned, App.UiText.BoardEditor.PinnedToTheTop, _draft.Pinned ) );
        rows.Add( Check( WidgetIds.Persist, App.UiText.BoardEditor.SaveItsPages, _draft.Persist ) );
        rows.Add( new Row( WidgetIds.Actions, [
            new Spacer( WidgetIds.ActionsIndent ) { PreferredWidth = Width - 2 * Inset - 2 * 72 - 2 * 8 },
            new Button( WidgetIds.BoardCancel, WidgetCommands.BoardCancel ) { Label = App.UiText.BoardEditor.Cancel,
                 Look = WidgetLook.Pill, PreferredWidth = 72 },
            new Button( WidgetIds.BoardDone, WidgetCommands.BoardDone ) { Label = App.UiText.BoardEditor.Done, Look = WidgetLook.Pill, PreferredWidth = 72 }
        ] )
        { Packed = true, Gap = 8 } );

        return [.. rows.Select( row => row.PreferredHeight is null ? row with { PreferredHeight = PanelGrid.RowHeight } : row )];
    }

    /// <summary>The colour chips, with a clear one for a board over the live desktop and Custom… for any other, then the paper and its spacing.</summary>
    private void Look( System.Collections.Generic.List<Widget> rows )
    {
        var color = _draft.Look.Color;
        rows.Add( new SectionHeader( WidgetIds.SectionColour ) { Label = App.UiText.BoardEditor.ColourHeading, PreferredHeight = PanelGrid.SectionHeight } );
        Widget[] chips =
        [
            new Toggle( WidgetIds.BoardTransparent, WidgetCommands.BoardTransparent, color is null )
            {
                Color = Clear, Hint = App.UiText.BoardEditor.ClearTheLiveDesktopShowsThrough
            },
            .. BoardColors.Presets.Select( ( preset, index ) =>
                new Toggle( WidgetIds.BoardColor + index, WidgetCommands.BoardColor + index, color == preset.Color )
                {
                    Color = preset.Color, Hint = App.UiText.Labels.Colors[preset.Color]
                } ),
            new ColorField( WidgetIds.BoardCustom, WidgetCommands.BoardCustom, color ) { Label = App.UiText.BoardEditor.Custom,
                 Hint = App.UiText.BoardEditor.ChooseAnyColour }
        ];

        Chips( rows, WidgetIds.Colours, [.. chips.Take( chips.Length - 1 )] );
        rows.Add( chips[^1] );
        rows.Add( new SectionHeader( WidgetIds.SectionPaper ) { Label = App.UiText.BoardEditor.PaperHeading, PreferredHeight = PanelGrid.SectionHeight } );
        var tile = color ?? new Rgba( 128, 128, 128 );
        Chips( rows, WidgetIds.Papers, [
            .. Enum
                .GetValues<PaperKind>( )
                .Select( kind => new Toggle( WidgetIds.BoardPaper + kind, WidgetCommands.BoardPaper + kind, _draft.Look.Paper.Kind == kind )
                {
                    Color = tile,
                    IconKey = ProtocolNames.Paper + kind,
                    Hint = UiLabels.PaperName( kind, _editor.UiText.Labels ),
                    Look = WidgetLook.Paper
                } )
        ] );

        rows.Add( new Slider( WidgetIds.Spacing, PropertyNames.Spacing, _draft.Look.Paper.Spacing, Paper.MinSpacing, Paper.MaxSpacing )
        {
            Label = App.UiText.BoardEditor.Spacing,
            Inline = true,
            Enabled = _draft.Look.Paper.Kind != PaperKind.Plain,
            WheelStep = 2,
            Snap = 1
        } );

        if ( color is null && _draft.Look.Paper.Kind != PaperKind.Plain )
        {
            rows.Add( new Caption( WidgetIds.PaperHidden ) { Label = App.UiText.BoardEditor.ClearBoardHidesItsPaper, Muted = true } );
        }
    }

    /// <summary>The pen the board gives: the user's own, a colour of the board's, or one that contrasts with it.</summary>
    private void Pen( System.Collections.Generic.List<Widget> rows )
    {
        var pen = _draft.Pen;
        rows.Add( new SectionHeader( WidgetIds.SectionPen ) { Label = App.UiText.BoardEditor.PenHeading, PreferredHeight = PanelGrid.SectionHeight } );
        rows.Add( new Row( WidgetIds.PenRow, [
            new Caption( WidgetIds.PenLabel ) { Label = App.UiText.BoardEditor.Pen, PreferredWidth = PanelGrid.ValueColumn - PanelGrid.ChipGap },
            Segment( WidgetIds.Keep, App.UiText.BoardEditor.KeepMine, pen is { Color: null, AutoContrast: false },
                 App.UiText.BoardEditor.KeepTheColourYouHave ),
            Segment( WidgetIds.Own, App.UiText.BoardEditor.ThisColour, pen.Color is not null, App.UiText.BoardEditor.GiveThePenAColourOfTheBoardS ),
            Segment( WidgetIds.Contrast, App.UiText.BoardEditor.Contrast, pen is { Color: null, AutoContrast: true },
                 App.UiText.BoardEditor.BlackOnALightBoardWhiteOnADark )
        ] )
        { Packed = true, Gap = PanelGrid.ChipGap } );

        if ( pen.Color is { } own )
        {
            rows.Add( new ColorField( WidgetIds.BoardPenColor, WidgetCommands.BoardPenColor, own ) { Label = App.UiText.BoardEditor.Colour } );
        }
    }

    private static Toggle Segment( string id, string label, bool chosen, string hint ) => new( WidgetIds.BoardPen + id, WidgetCommands.BoardPen + id, chosen )
    {
        Label = label,
        Hint = hint,
        Look = WidgetLook.Segment
    };

    /// <summary>An on/off option in the value column, such as the pin.</summary>
    private static Widget Check( string id, string label, bool on ) => new Row( id + WidgetIds.Row, [
        new Spacer( id + WidgetIds.Indent ) { PreferredWidth = PanelGrid.ValueColumn - PanelGrid.ChipGap },
        new Toggle( WidgetIds.Board + id, WidgetCommands.Board + id, on ) { Label = label, Look = WidgetLook.Check }
    ] )
    { Packed = true, Gap = PanelGrid.ChipGap };

    private static Widget Labeled( string id, string label, Widget value ) => new Row( id + WidgetIds.Row,
        [new Caption( id + WidgetIds.Label ) { Label = label, PreferredWidth = PanelGrid.ValueColumn - PanelGrid.ChipGap }, value] )
    {
        Packed = true,
        Gap = PanelGrid.ChipGap
    };

    /// <summary>Chips under their section's heading, from the panel's edge, wrapping as the panel needs.</summary>
    private static void Chips( System.Collections.Generic.List<Widget> rows, string id, ImmutableArray<Widget> chips )
    {
        var perRow = Math.Max( 1, ( int ) ((Width - 2 * Inset + PanelGrid.ChipGap) / (PanelGrid.ChipSize + PanelGrid.ChipGap)) );
        for ( var start = 0; start < chips.Length; start += perRow )
        {
            rows.Add( new Row( id + WidgetIds.Colon + start, [
                .. chips
                    .Skip( start )
                    .Take( perRow )
                    .Select( chip => chip with { PreferredWidth = PanelGrid.ChipSize, Look = chip.Look == WidgetLook.Default ? WidgetLook.Chip : chip.Look } )
            ] )
            { Packed = true, Gap = PanelGrid.ChipGap } );
        }
    }

    /// <summary>A slider's change to the draft: previewed on the canvas as it moves, given up to what it was if the slider is let go of.</summary>
    private sealed class DraftEdit( BoardEditorSurface editor, Board before ) : IPropertyEdit
    {
        public bool Preview( string id, PropertyValue value )
        {
            if ( id != TokenNames.Spacing || value is not PropertyValue.Number { Value: var spacing } || !float.IsFinite( spacing ) )
            {
                return false;
            }

            var paper = editor._draft.Look.Paper with { Spacing = Math.Clamp( ( int ) MathF.Round( spacing ), Paper.MinSpacing, Paper.MaxSpacing ) };
            editor.Update( editor._draft with { Look = editor._draft.Look with { Paper = paper } } );

            return true;
        }

        public Outcome Commit( ) => Outcome.Consumed;

        public void Cancel( ) => editor.Update( before );
    }
}
