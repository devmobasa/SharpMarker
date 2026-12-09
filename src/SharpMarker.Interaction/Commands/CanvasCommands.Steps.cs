using System.Collections.Frozen;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Boards;
using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Commands;

/// <summary>One run of a command: the command, the value it was given, the modifiers held, where it acts and whether its key ran it.</summary>
internal readonly record struct CommandCall( CommandDef Command, object? Value, Modifiers Mods, Point2? Anchor, bool FromKey )
{
    internal string Name => Command.Name;
}

internal sealed partial class CanvasCommands
{
    /// <summary>
    /// Runs a command through four steps, in this order:
    /// <list type="number">
    /// <item>The palette's own commands. A palette row or step hands its command a value no other step reads (a board, a colour, a preset,
    /// a language), and a palette command without one opens its step. They come first so that nothing else, a style preview's end included,
    /// happens on the way into the palette.</item>
    /// <item>A style preview ends, unless the command is one of <see cref="KeepStylePreview"/>. It comes before every handler, so no handler
    /// finds a preview it did not start, and after the palette, whose steps preview values of their own.</item>
    /// <item>The commands with a handler of their own, whatever their category: <see cref="OwnHandlers"/>. They come before the category
    /// handlers, which do not know them: the tools, the screenshots and other operations, peeking at boards, picking text from the screen,
    /// measuring and choosing a font family.</item>
    /// <item>The handler of the command's category.</item>
    /// </list>
    /// </summary>
    internal Outcome Run( CommandDef command, object? value, Modifiers mods, Point2? anchor, bool fromKey = false )
    {
        if ( ChangesBoardOrPage( command ) && _owner.Scenes.RefuseSceneChangeDuringQuestion( ) is { } refusal )
        {
            return refusal;
        }

        if ( _owner.PaletteCommands.Run( command.Name, value ) is { } palette )
        {
            return palette;
        }

        EndStylePreview( command );

        var call = new CommandCall( command, value, mods, anchor, fromKey );
        if ( OwnHandlers.TryGetValue( command.Id, out var handler ) )
        {
            return handler( this, call );
        }

        return command.Specification.CategoryId switch
        {
            CommandGroups.Style => _owner.Styles.StyleCommand( call ),
            CommandGroups.Edit => EditCommand( call ),
            CommandGroups.Pages => _owner.Scenes.SceneCommand( call ),
            CommandGroups.Boards => _owner.Scenes.BoardCommand( call ),
            CommandGroups.Present => _owner.Chrome.PresentationCommand( call ),
            CommandGroups.Toolbar => _owner.Chrome.ToolbarCommand( call ),
            CommandGroups.Zoom => _owner.Scenes.ZoomCommand( call ),
            CommandGroups.App => AppCommand( call ),
            _ => InputCommand( call )
        };
    }

    private static bool ChangesBoardOrPage( CommandDef command ) =>
        command.Specification.CategoryId is CommandGroups.Boards or CommandGroups.Pages &&
        command.Name is not (CommandNames.ToggleSceneList or CommandNames.PeekBoards);

    /// <summary>
    /// The commands that leave a style preview running. Undo, Redo, Undo all and Redo all end it themselves, and do nothing else then. Saving
    /// the session and the floating badge and zoom pill toggles leave the drawing alone. Focus next and previous output and Set font family
    /// ran ahead of this step before it had a name; availability refuses the font change during a preview anyway.
    /// </summary>
    internal static FrozenSet<CommandId> KeepStylePreview { get; } = Ids(
    [
        CommandNames.Undo, CommandNames.Redo, CommandNames.UndoAll, CommandNames.RedoAll, CommandNames.SaveSession, CommandNames.ToggleFloatingBadge,
        CommandNames.ToggleZoomChip, CommandNames.FocusNextOutput, CommandNames.FocusPrevOutput, CommandNames.SetFontFamily
    ] );

    private void EndStylePreview( CommandDef command )
    {
        if ( _owner.Styles.Active is not null && !KeepStylePreview.Contains( command.Id ) )
        {
            _owner.Styles.Active.Cancel( );
            Router.CancelCapture( "Command during style preview" );
        }
    }

    /// <summary>
    /// The commands whose handler is not their category's, by id: the tools and polygon modes, peeking at boards, picking a region for a
    /// screenshot, an image object or text, measuring, the replay exports, every other command that starts an operation, and choosing a font
    /// family. A region screenshot picks its region, Capture region as image picks one for an image object, and a replay export opens the
    /// replay while none is open, where the operation their metadata names would start at once.
    /// </summary>
    internal static FrozenDictionary<CommandId, Func<CanvasCommands, CommandCall, Outcome>> OwnHandlers { get; } = BuildOwnHandlers( );

    private static FrozenDictionary<CommandId, Func<CanvasCommands, CommandCall, Outcome>> BuildOwnHandlers( )
    {
        var handlers = new Dictionary<CommandId, Func<CanvasCommands, CommandCall, Outcome>>( );

        // tools
        AddPolygon( handlers, CommandNames.EnterTriangleMode, PolygonGeneratorKind.Triangle );
        AddPolygon( handlers, CommandNames.EnterParallelogramMode, PolygonGeneratorKind.Parallelogram );
        AddPolygon( handlers, CommandNames.EnterRhombusMode, PolygonGeneratorKind.Rhombus );
        AddPolygon( handlers, CommandNames.EnterPolygonMode, PolygonGeneratorKind.Regular );
        AddPolygon( handlers, CommandNames.EnterFreeformPolygonMode, PolygonGeneratorKind.Freeform );
        foreach ( var (name, tool) in ToolCommandNames.Tools )
        {
            handlers.Add( Id( name ), ( commands, call ) => commands.ChooseTool( tool, toggle: call.FromKey ) );
        }

        handlers.Add( Id( CommandNames.EnterStickyNoteMode ), static ( commands, call ) => commands.ChooseTool( Tool.Text, note: true, toggle: call.FromKey ) );
        handlers.Add( Id( CommandNames.ToggleRadialMenu ), static ( commands, call ) => commands.OpenRadialMenu( call.Anchor ) );
        handlers.Add( Id( CommandNames.HoldEraser ), static ( commands, call ) => commands.HoldEraser( call.FromKey ) );

        // boards
        handlers.Add( Id( BoardPeekSurface.Command ), static ( commands, call ) => commands.PeekBoards( call.FromKey ) );

        // regions picked on the screen
        AddRegionScreenshots( handlers );
        handlers.Add( Id( RegionPicking.CaptureRegionObjectCommand ), static ( commands, _ ) => commands.CaptureRegionObject( ) );

        // operations, which give way to the commands above; those below must not start one
        AddOperations( handlers );
        handlers.Add( Id( InteractionRuntime.CopyTextCommand ), static ( commands, _ ) => commands._owner.RegionPicking.Begin( new TextPurpose( ) ) );
        handlers.Add( Id( RegionPicking.MeasureCommand ), static ( commands, _ ) => commands._owner.RegionPicking.ToggleMeasure( ) );

        // styles
        handlers.Add( Id( CommandNames.SetFontFamily ), static ( commands, call ) => commands._owner.Styles.SetFontFamily( call.Value as string ?? "" ) );

        return handlers.ToFrozenDictionary( );
    }

    private static void AddPolygon( Dictionary<CommandId, Func<CanvasCommands, CommandCall, Outcome>> handlers, string name, PolygonGeneratorKind generator )
    {
        handlers.Add( Id( name ), ( commands, _ ) => commands.ChoosePolygon( generator ) );
    }

    /// <summary>With direct capture, a region is picked over the frozen desktop; without it, the portal leaves the choice to the user.</summary>
    private static void AddRegionScreenshots( Dictionary<CommandId, Func<CanvasCommands, CommandCall, Outcome>> handlers )
    {
        foreach ( var command in CommandDefinitions.All )
        {
            if ( command.Operation is CaptureCommand { Area: TokenNames.Region } region )
            {
                handlers.Add( command.Id, ( commands, call ) => commands._owner.RegionPicking.BeginScreenshot( call.Name, region ) );
            }
        }
    }

    /// <summary>
    /// Every command that starts an operation starts it, unless a command added before took it; a replay export opens the replay while none
    /// is open.
    /// </summary>
    private static void AddOperations( Dictionary<CommandId, Func<CanvasCommands, CommandCall, Outcome>> handlers )
    {
        foreach ( var command in CommandDefinitions.All )
        {
            if ( command.Operation is ReplayCommand replay )
            {
                handlers.Add( command.Id, ( commands, _ ) => commands.ExportReplay( replay ) );
            }
            else if ( command.Operation is { } operation )
            {
                handlers.TryAdd( command.Id, ( commands, _ ) => commands._owner.Chrome.StartOperation( operation ) );
            }
        }
    }

    private static CommandId Id( string name ) => CommandSpecifications.ByName[name].Id;

    private static FrozenSet<CommandId> Ids( string[] names ) => names
        .Select( Id )
        .ToFrozenSet( );

    private Outcome ChoosePolygon( PolygonGeneratorKind generator )
    {
        var result = ChooseTool( Tool.Polygon );
        var tools = State.Session.Tools with { Polygon = State.Session.Tools.Polygon with { Kind = generator } };
        _owner.Publisher.Publish( State.Session with { Tools = tools } );

        return result;
    }

    private Outcome OpenRadialMenu( Point2? anchor ) => _owner.OpenRadialMenu( anchor ?? _owner.Held.Pointer, flick: false );

    private Outcome HoldEraser( bool fromKey )
    {
        var key = fromKey ? _owner.ShortcutKey : null;
        var tool = fromKey ? _owner.ShortcutTool : null;

        return _owner.TemporaryEraser.Hold( key, tool );
    }

    /// <summary>Run by its key, the peek lasts while that key is held; run any other way, it stays until a choice.</summary>
    private Outcome PeekBoards( bool fromKey ) => _owner.Scenes.PeekBoards( fromKey ? _owner.ShortcutKey : null );

    /// <summary>An image object, which must be exact, is picked over the frozen desktop and refused without direct capture.</summary>
    private Outcome CaptureRegionObject( )
    {
        if ( _owner.RegionPicking.PicksRegions )
        {
            return _owner.RegionPicking.Begin( new ImageObjectPurpose( ) );
        }

        var notices = _owner.UiText.CanvasNotices;
        State.Notices.Tell( _owner.RegionPicking.DirectCapture ? notices.PickARegionOnTheLiveDesktop : notices.RegionNeedsDirectCapture );

        return Outcome.Consumed;
    }

    private Outcome ExportReplay( ReplayCommand replay )
    {
        if ( _owner.Playback.Replay is null )
        {
            return _owner.Playback.OpenReplay( replay.Format );
        }

        return _owner.Chrome.StartOperation( replay );
    }
}
