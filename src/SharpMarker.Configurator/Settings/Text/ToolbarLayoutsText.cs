using System.Collections.Frozen;
using System.Globalization;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>Selected text for the ToolbarLayouts controls and their feedback.</summary>
public abstract class ToolbarLayoutsText
{
    public abstract IReadOnlyDictionary<ToolbarLayoutSetting, string> Settings { get; }

    public abstract IReadOnlyDictionary<string, string> Groups { get; }

    public abstract string Title { get; }

    public abstract string Note { get; }

    public abstract string Presets { get; }

    public abstract string QuickColors { get; }

    public abstract string History { get; }

    public abstract string ShortcutHints { get; }

    public abstract string UseIcons { get; }

    public abstract string Items { get; }

    public abstract string Shapes { get; }

    public abstract string ItemsAlias { get; }

    public abstract string Description { get; }

    public abstract string ShowAll { get; }

    public abstract string RestoreOrder { get; }

    public abstract string NoTools { get; }

    public abstract string BuiltInOrder { get; }

    public abstract string DefaultHidden { get; }

    public abstract string NoneHidden { get; }

    public abstract string SeveralHidden { get; }

    public abstract string Absent { get; }

    public abstract string TurnOn { get; }

    public abstract string TurnOff { get; }

    public abstract string Current { get; }

    public abstract string ToolsGroup { get; }

    public abstract string HistoryGroup { get; }

    public abstract string WindowGroup { get; }

    public abstract string InLayout( string label, string layout );

    public abstract string EveryLayout( string label );

    public abstract string NotInLayout( string label, string layout );

    public abstract string HiddenIn( int count, string layout );

    public abstract string UnknownItems( string ids );

    public abstract string SearchLabel( string label );

    public abstract string LayoutWords( string layout );

}

/// <summary>The immutable English ToolbarLayouts catalogue.</summary>
public sealed class EnglishToolbarLayoutsText : ToolbarLayoutsText
{
    private readonly string _inLayout;

    private readonly string _everyLayout;

    private readonly string _notInLayout;

    private readonly string _hiddenIn;

    private readonly string _unknownItems;

    private readonly string _searchLabel;

    private readonly string _layoutWords;

    public EnglishToolbarLayoutsText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        Title = transform( "Shown in each layout" );
        Note = transform( "Click a name to set it in every layout. In the overlay, the toolbar's More menu › Settings and " +
                         "Customize items… show the same grid." );
        Presets = transform( "Show presets" );
        QuickColors = transform( "Quick colours" );
        History = transform( "History" );
        ShortcutHints = transform( "Shortcut keys" );
        UseIcons = transform( "Icons" );
        Items = transform( "Toolbar items" );
        Shapes = transform( "Shapes" );
        ItemsAlias = transform( "Visible items" );
        Description = transform( "Choose which toolbar settings Simple, Regular and Advanced show, one check box for each layout." );
        ShowAll = transform( "Show all" );
        RestoreOrder = transform( "Restore built-in order" );
        NoTools = transform( "No tools." );
        BuiltInOrder = transform( "built-in order" );
        DefaultHidden = transform( "none hidden" );
        NoneHidden = transform( "None hidden" );
        SeveralHidden = transform( "Hidden in several layouts" );
        Absent = transform( "—" );
        TurnOn = transform( "Turn on in every layout" );
        TurnOff = transform( "Turn off in every layout" );
        Current = transform( "current" );
        ToolsGroup = transform( "Tools" );
        HistoryGroup = transform( "History" );
        WindowGroup = transform( "Window" );
        _inLayout = transform( "{0} in {1}" );
        _everyLayout = transform( "{0} in every layout" );
        _notInLayout = transform( "{0} is not in {1}" );
        _hiddenIn = transform( "{0} hidden in {1}" );
        _unknownItems = transform( "Kept in the file, though no toolbar item has them: {0}" );
        _searchLabel = transform( "{0} — shown in each layout" );
        _layoutWords = transform( "{0} layout" );
        Settings = new Dictionary<ToolbarLayoutSetting, string>
        {
            [ToolbarLayoutSetting.Presets] = Presets,
            [ToolbarLayoutSetting.QuickColors] = QuickColors,
            [ToolbarLayoutSetting.History] = History,
            [ToolbarLayoutSetting.ShortcutHints] = ShortcutHints,
            [ToolbarLayoutSetting.UseIcons] = UseIcons
        }.ToFrozenDictionary( );

        Groups = new Dictionary<string, string>
        {
            [ToolbarCatalog.ToolsId] = ToolsGroup,
            [ToolbarCatalog.HistoryId] = HistoryGroup,
            [ToolbarCatalog.WindowId] = WindowGroup
        }.ToFrozenDictionary( );
    }

    public override IReadOnlyDictionary<ToolbarLayoutSetting, string> Settings { get; }

    public override IReadOnlyDictionary<string, string> Groups { get; }

    public override string Title { get; }

    public override string Note { get; }

    public override string Presets { get; }

    public override string QuickColors { get; }

    public override string History { get; }

    public override string ShortcutHints { get; }

    public override string UseIcons { get; }

    public override string Items { get; }

    public override string Shapes { get; }

    public override string ItemsAlias { get; }

    public override string Description { get; }

    public override string ShowAll { get; }

    public override string RestoreOrder { get; }

    public override string NoTools { get; }

    public override string BuiltInOrder { get; }

    public override string DefaultHidden { get; }

    public override string NoneHidden { get; }

    public override string SeveralHidden { get; }

    public override string Absent { get; }

    public override string TurnOn { get; }

    public override string TurnOff { get; }

    public override string Current { get; }

    public override string ToolsGroup { get; }

    public override string HistoryGroup { get; }

    public override string WindowGroup { get; }

    public override string InLayout( string label, string layout ) => string.Format( CultureInfo.InvariantCulture, _inLayout, label, layout );

    public override string EveryLayout( string label ) => string.Format( CultureInfo.InvariantCulture, _everyLayout, label );

    public override string NotInLayout( string label, string layout ) => string.Format( CultureInfo.InvariantCulture, _notInLayout, label, layout );

    public override string HiddenIn( int count, string layout ) => string.Format( CultureInfo.InvariantCulture, _hiddenIn, count, layout );

    public override string UnknownItems( string ids ) => string.Format( CultureInfo.InvariantCulture, _unknownItems, ids );

    public override string SearchLabel( string label ) => string.Format( CultureInfo.InvariantCulture, _searchLabel, label );

    public override string LayoutWords( string layout ) => string.Format( CultureInfo.InvariantCulture, _layoutWords, layout );

}
