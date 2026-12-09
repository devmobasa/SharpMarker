using System.Globalization;

namespace SharpMarker.Interaction.Localization;

/// <summary>The short caption shared by the tray tooltip and the first row of its menu.</summary>
public abstract class TrayStatusText
{
    public enum Key
    {
        Hidden, Drawing, Passthrough, Frozen, Starting, Recording, Finishing, BoardAndPage
    }

    protected TrayStatusText( IReadOnlyDictionary<Key, string> strings, Func<string, string>? transform )
    {
        Words = TextTables.Translate( strings, transform );
        foreach ( var key in Enum.GetValues<Key>( ) )
        {
            _ = Words[key];
        }
    }

    internal IReadOnlyDictionary<Key, string> Words { get; }

    internal string Hidden => Words[Key.Hidden];

    internal string Frozen => Words[Key.Frozen];

    internal string Starting => Words[Key.Starting];

    internal string Finishing => Words[Key.Finishing];

    internal string Recording( TimeSpan elapsed ) =>
        string.Format( CultureInfo.InvariantCulture, Words[Key.Recording], ChromeMenuText.RecordingClock( elapsed ) );

    internal string Drawing( string tool, string board ) => string.Format( CultureInfo.InvariantCulture, Words[Key.Drawing], tool, board );

    internal string BoardAndPage( bool shown, string board, int number, int count, string page ) =>
        string.Format( CultureInfo.InvariantCulture, Words[Key.BoardAndPage], Words[shown ? Key.Passthrough : Key.Hidden], board, number, count, page );
}

public sealed class EnglishTrayStatusText( Func<string, string> transform ) : TrayStatusText( Strings, transform )
{
    private static readonly IReadOnlyDictionary<Key, string> Strings = new Dictionary<Key, string>
    {
        [Key.Hidden] = "Hidden",
        [Key.Drawing] = "Drawing · {0} · {1}",
        [Key.Passthrough] = "Passthrough",
        [Key.Frozen] = "Frozen",
        [Key.Starting] = "Starting recording",
        [Key.Recording] = "Recording {0}",
        [Key.Finishing] = "Saving recording",
        [Key.BoardAndPage] = "{0} · {1} · Page {2}/{3} · {4}"
    };

    public EnglishTrayStatusText( ) : this( static text => text )
    {
    }
}

internal sealed class SimplifiedChineseTrayStatusText( ) : TrayStatusText( Strings, null )
{
    private static readonly IReadOnlyDictionary<Key, string> Strings = new Dictionary<Key, string>
    {
        [Key.Hidden] = "隐藏",
        [Key.Drawing] = "绘图 · {0} · {1}",
        [Key.Passthrough] = "穿透",
        [Key.Frozen] = "已冻结",
        [Key.Starting] = "正在开始录制",
        [Key.Recording] = "录制 {0}",
        [Key.Finishing] = "正在保存录制",
        [Key.BoardAndPage] = "{0} · {1} · 页面 {2}/{3} · {4}"
    };
}
