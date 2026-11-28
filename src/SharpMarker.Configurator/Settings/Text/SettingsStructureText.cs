using System.Globalization;

namespace SharpMarker.Configurator;

/// <summary>Titles, summaries and prerequisite hints for the Settings cards.</summary>
public abstract class SettingsStructureText
{
    public abstract IReadOnlyDictionary<string, SectionText> Groups { get; }

    /// <summary>The titles of a long page's tabs, by tab.</summary>
    public abstract IReadOnlyDictionary<string, string> Tabs { get; }

    public abstract string UsedWhen( string parent );

    public abstract string Requires( string parent );

    /// <summary>Below a row that applies only while a choice holds one value.</summary>
    public abstract string UsedWhenChosen( string parent, string choice );

    /// <summary>A search result's note for a row that applies only while a choice holds one value.</summary>
    public abstract string RequiresChosen( string parent, string choice );

    /// <summary>A search result's note for a row that needs a switch on and a choice holding one value.</summary>
    public abstract string RequiresSwitchAndChoice( string parent, string chosen, string choice );

    public abstract string Advanced( int rows, int changed );

    /// <summary>The header of a card folded away, as Advanced is: its title, its rows and how many of them are changed.</summary>
    public abstract string Folded( string title, int rows, int changed );

    public abstract string RestartRendering { get; }

    /// <summary>Below the status bar's card: what the overlay's own choices of its items do to these settings.</summary>
    public abstract string StatusChoices { get; }

    public abstract string RestartDaemon { get; }

    public abstract string Running { get; }

    public abstract string NotInstalled { get; }

    public abstract string Conflicts( int count );

    public abstract string Taken( int count );

    public abstract string Warnings( int count );

    public abstract string Replay { get; }

    public abstract string AllFonts { get; }

    public abstract string MonospaceFonts { get; }

    public abstract string ChineseFonts { get; }

    public abstract string FindFont { get; }

    public abstract string SampleClick { get; }
}

public sealed class EnglishSettingsStructureText : SettingsStructureText
{
    private readonly Func<string, string> _transform;

    public EnglishSettingsStructureText( Func<string, string>? transform = null )
    {
        _transform = transform ?? (static value => value);
        Groups = Captions.ToDictionary( pair => pair.Key,
            pair => new SectionText( _transform( pair.Value.Title ), _transform( pair.Value.Description ) ) );

        Tabs = TabTitles.ToDictionary( pair => pair.Key, pair => _transform( pair.Value ) );
    }

    public override IReadOnlyDictionary<string, SectionText> Groups { get; }

    public override IReadOnlyDictionary<string, string> Tabs { get; }

    private static readonly Dictionary<string, string> TabTitles = new( )
    {
        [SettingsTabNames.Opening] = "Opening & monitors",
        [SettingsTabNames.Status] = "Status & badges",
        [SettingsTabNames.Zoom] = "Zoom pill",
        [SettingsTabNames.Palette] = "Palette & help",
        [SettingsTabNames.Presenting] = "Presenting",
        [SettingsTabNames.Ink] = "Ink & text",
        [SettingsTabNames.Shapes] = "Shapes & eraser",
        [SettingsTabNames.History] = "History & replay",
        [SettingsTabNames.Drag] = "Drag tools",
        [SettingsTabNames.Appearance] = "Appearance",
        [SettingsTabNames.Contents] = "Contents",
        [SettingsTabNames.Position] = "Position & memory"
    };

    private static readonly Dictionary<string, SectionText> Captions = new( )
    {
        [StructureNames.General] = new( "General", "Starting choices for this feature." ),
        [StructureNames.Tablet] = new( "Tablet", "Starting choices for this feature." ),
        [StructureNames.Opening] = new( "When it opens", "Starting background and colour profile." ),
        [StructureNames.Monitors] = new( "Several monitors", "Which monitor opens, moving between monitors, covering them all and a page for each." ),
        [StructureNames.Zoom] = new( "Zoom pill", "Zoom controls, corner, spacing, font and colours." ),
        [StructureNames.Status] = new( "Status bar", "What the status bar shows and whether it takes clicks." ),
        [StructureNames.Badges] = new( "Badges", "The frozen chip, the floating board badge and the active monitor's name." ),
        [StructureNames.StatusLook] = new( "Status bar look", "Corner, font, padding, dot and colours of the status bar." ),
        [StructureNames.Menus] = new( "Palette and menus", "Palette animation, notices, menus and shortcut hints." ),
        [StructureNames.Messages] = new( "Messages", "Info, result toasts and decisions that wait for your choice." ),
        [StructureNames.Spotlight] = new( "Spotlight", "Magnification, dimming and the feathered edge." ),
        [StructureNames.Presenter] = new( "Presenter", "Which controls presentation mode hides." ),
        [StructureNames.Help] = new( "Help", "Help overlay text, spacing and colours." ),
        [StructureNames.Laser] = new( "Laser", "Laser ink, width and fade timing." ),
        [StructureNames.Advanced] = new( "Advanced", "Less frequently changed options." ),
        [StructureNames.Saving] = new( "Saving", "Whether drawings are saved, when unsaved work is, and undo history." ),
        [StructureNames.Restoring] = new( "Restoring", "Which session opens at start and what it brings back." ),
        [StructureNames.SessionFiles] = new( "Files", "Backups, compression and the largest file a save writes." ),
        [StructureNames.Ink] = new( "Ink", "Starting colour, thickness, highlighter opacity and halo." ),
        [StructureNames.Shapes] = new( "Shapes and arrows", "Arrow heads, polygons, fills and redaction." ),
        [StructureNames.Text] = new( "Text", "Font families, size, weight and text halo." ),
        [StructureNames.Eraser] = new( "Eraser", "Object or pixel erasing, brush size and shape." ),
        [StructureNames.Recognition] = new( "Smoothing and recognition", "Pen smoothing and shape recognition." ),
        [StructureNames.TextRecognition] = new( "Text recognition", "Languages for recognizing text in captures." ),
        [StructureNames.History] = new( "History and replay", "Undo limits, step counts and replay speed." ),
        [StructureNames.Replay] = new( "Saved replays", "Holds, size, background, pacing and the lengths of the replay's ranges." ),
        [StructureNames.Gestures] = new( "Drag tools", "Tools and colours for drags." ),
        [StructureNames.Delivery] = new( "Files and delivery", "File names, formats, clipboard and output folder." ),
        [StructureNames.Region] = new( "Region picker", "Review, region size, legend and magnified pixels." ),
        [StructureNames.Appearance] = new( "Appearance", "Visibility, layout and toolbar styling." ),
        [StructureNames.Contents] = new( "Contents", "Visible toolbar items and tool order." ),
        [StructureNames.Position] = new( "Position and memory", "Toolbar placement, pinning and remembered state." ),
        [StructureNames.Paper] = new( "Paper and layout", "Page size, orientation, fit and margins." ),
        [StructureNames.Labels] = new( "Labels", "Optional page labels, placement and text." ),
        [StructureNames.Updates] = new( "Updates", "Automatic checks, notifications and pre-releases." )
    };

    public override string UsedWhen( string parent ) => _transform( $"Used when {parent} is on" );

    public override string Requires( string parent ) => _transform( $"Requires {parent}" );

    public override string UsedWhenChosen( string parent, string choice ) =>
        string.Format( CultureInfo.InvariantCulture, _transform( "Used when {0} is {1}" ), parent, choice );

    public override string RequiresChosen( string parent, string choice ) =>
        string.Format( CultureInfo.InvariantCulture, _transform( "Requires {0}: {1}" ), parent, choice );

    public override string RequiresSwitchAndChoice( string parent, string chosen, string choice ) =>
        string.Format( CultureInfo.InvariantCulture, _transform( "Requires {0} and {1}: {2}" ), parent, chosen, choice );

    public override string Advanced( int rows, int changed ) => _transform( changed == 0 ? $"Advanced · {rows}" : $"Advanced · {rows} · {changed} changed" );

    public override string Folded( string title, int rows, int changed )
    {
        if ( changed == 0 )
        {
            return string.Format( CultureInfo.InvariantCulture, _transform( "{0} · {1}" ), title, rows );
        }

        return string.Format( CultureInfo.InvariantCulture, _transform( "{0} · {1} · {2} changed" ), title, rows, changed );
    }

    public override string RestartRendering => _transform( "Buffer and scaling settings apply on the next show. Antialiasing applies live." );

    public override string StatusChoices =>
        _transform( "Items shown or hidden from the status bar's quick options on the overlay stay that way until their setting here changes." );

    public override string RestartDaemon => _transform( "Signal and debounce changes take effect after restarting the background service." );

    public override string Running => _transform( "Running" );

    public override string NotInstalled => _transform( "Not installed" );

    public override string Conflicts( int count ) => _transform( count == 1 ? "1 conflict" : $"{count} conflicts" );

    public override string Taken( int count ) => _transform( count == 1 ? "1 key taken by Hyprland" : $"{count} keys taken by Hyprland" );

    public override string Warnings( int count ) => _transform( count == 1 ? "1 warning" : $"{count} warnings" );

    public override string Replay => _transform( "▶ Replay" );

    public override string AllFonts => _transform( "All" );

    public override string MonospaceFonts => _transform( "Monospace" );

    public override string ChineseFonts => _transform( "中文" );

    public override string FindFont => _transform( "Find a font…" );

    public override string SampleClick => _transform( "Left click" );
}
