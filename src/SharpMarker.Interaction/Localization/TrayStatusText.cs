using System.Globalization;

namespace SharpMarker.Interaction.Localization;

/// <summary>The short caption shared by the tray tooltip and the first row of its menu.</summary>
public abstract class TrayStatusText( string hidden, string drawing, string passthrough, string frozen, string starting, string recording,
    string finishing, string boardAndPage )
{
    internal string Hidden => hidden;

    internal string Frozen => frozen;

    internal string Starting => starting;

    internal string Finishing => finishing;

    internal string Recording( TimeSpan elapsed ) => string.Format( CultureInfo.InvariantCulture, recording, ChromeMenuText.RecordingClock( elapsed ) );

    internal string Drawing( string tool, string board ) => string.Format( CultureInfo.InvariantCulture, drawing, tool, board );

    internal string BoardAndPage( bool shown, string board, int number, int count, string page ) =>
        string.Format( CultureInfo.InvariantCulture, boardAndPage, shown ? passthrough : hidden, board, number, count, page );
}

public sealed class EnglishTrayStatusText( Func<string, string> transform ) : TrayStatusText(
    transform( "Hidden" ), transform( "Drawing · {0} · {1}" ), transform( "Passthrough" ), transform( "Frozen" ), transform( "Starting recording" ),
    transform( "Recording {0}" ), transform( "Saving recording" ), transform( "{0} · {1} · Page {2}/{3} · {4}" ) )
{
    public EnglishTrayStatusText( ) : this( static text => text )
    {
    }
}

internal sealed class SimplifiedChineseTrayStatusText( ) : TrayStatusText( "隐藏", "绘图 · {0} · {1}", "穿透", "已冻结", "正在开始录制", "录制 {0}", "正在保存录制",
    "{0} · {1} · 页面 {2}/{3} · {4}" );
