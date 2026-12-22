using System.Runtime.InteropServices;
using System.Text;

namespace SharpMarker.Platform.Wayland;

/// <summary>What one key press does to a sequence of dead keys or Compose-key input.</summary>
internal enum ComposeStep
{
    /// <summary>The key is no part of a sequence and keeps its own text. A sequence that was open is dropped, unless the key only modifies others.</summary>
    None,
    Started,
    Continued,
    Completed
}

/// <summary>
/// Joins dead keys and the Compose key with the keys that follow, by the Compose table of the user's locale, their own ~/.XCompose first.
/// The table loads at the first key typed into a text field. Without one, every key keeps its own text.
/// </summary>
internal sealed class ComposeSequence : IDisposable
{
    private const string DefaultLocale = "C";

    /// <summary>Longer than any text that the Compose tables give.</summary>
    private const int MaximumTextBytes = 256;

    /// <summary>The variables that name the locale for characters, the strongest first.</summary>
    private static readonly string[] LocaleVariables = ["LC_ALL", "LC_CTYPE", "LANG"];

    private XkbHandle? _context;

    private XkbHandle? _table;

    private XkbHandle? _state;

    private bool _loaded;

    /// <summary>A sequence has begun and waits for its next key.</summary>
    internal bool IsOpen => _state is { IsInvalid: false } state && ComposeNative.Status( state ) == ComposeStatus.Composing;

    /// <summary>Takes a pressed key's keysym. <paramref name="text"/> is what a completed sequence types.</summary>
    internal ComposeStep Feed( uint keysym, out string text )
    {
        text = "";
        LoadOnce( );
        if ( _state is not { IsInvalid: false } state )
        {
            return ComposeStep.None;
        }

        var open = IsOpen;
        if ( ComposeNative.Feed( state, keysym ) == ComposeFeed.Ignored )
        {
            return ComposeStep.None;
        }

        switch ( ComposeNative.Status( state ) )
        {
            case ComposeStatus.Composing:
                return open ? ComposeStep.Continued : ComposeStep.Started;
            case ComposeStatus.Composed:
                text = ReadText( state );
                Reset( );

                return ComposeStep.Completed;
            default:
                Reset( );

                return ComposeStep.None;
        }
    }

    internal void Reset( )
    {
        if ( _state is { IsInvalid: false } state )
        {
            ComposeNative.Reset( state );
        }
    }

    private static string ReadText( XkbHandle state )
    {
        Span<byte> buffer = stackalloc byte[MaximumTextBytes];
        var length = ComposeNative.Text( state, buffer, ( nuint ) buffer.Length );

        // The call reports the whole length even when the buffer holds less, and always ends the text with a zero.
        return Encoding.UTF8.GetString( buffer[..Math.Clamp( length, 0, buffer.Length - 1 )] );
    }

    private void LoadOnce( )
    {
        if ( _loaded )
        {
            return;
        }

        _loaded = true;
        _context = new( XkbNative.ContextNew( 0 ), XkbResource.Context );
        if ( _context.IsInvalid )
        {
            return;
        }

        _table = new( ComposeNative.TableNew( _context, Locale( ), 0 ), XkbResource.ComposeTable );
        if ( !_table.IsInvalid )
        {
            _state = new( ComposeNative.StateNew( _table, 0 ), XkbResource.ComposeState );
        }
    }

    private static string Locale( )
    {
        foreach ( var variable in LocaleVariables )
        {
            var value = Environment.GetEnvironmentVariable( variable );
            if ( !string.IsNullOrEmpty( value ) )
            {
                return value;
            }
        }

        return DefaultLocale;
    }

    public void Dispose( )
    {
        _state?.Dispose( );
        _table?.Dispose( );
        _context?.Dispose( );
    }
}

/// <summary>xkb_compose_status.</summary>
internal enum ComposeStatus
{
    Nothing,
    Composing,
    Composed,
    Cancelled
}

/// <summary>xkb_compose_feed_result. Modifier keys are ignored, so Shift can be pressed inside a sequence.</summary>
internal enum ComposeFeed
{
    Ignored,
    Accepted
}

internal static partial class ComposeNative
{
    private const string Library = "libxkbcommon.so.0";

    private const string TableNewEntryPoint = "xkb_compose_table_new_from_locale";

    private const string TableUnrefEntryPoint = "xkb_compose_table_unref";

    private const string StateNewEntryPoint = "xkb_compose_state_new";

    private const string StateUnrefEntryPoint = "xkb_compose_state_unref";

    private const string FeedEntryPoint = "xkb_compose_state_feed";

    private const string ResetEntryPoint = "xkb_compose_state_reset";

    private const string StatusEntryPoint = "xkb_compose_state_get_status";

    private const string TextEntryPoint = "xkb_compose_state_get_utf8";

    [LibraryImport( Library, EntryPoint = TableNewEntryPoint, StringMarshalling = StringMarshalling.Utf8 )]
    internal static partial nint TableNew( XkbHandle context, string locale, uint flags );

    [LibraryImport( Library, EntryPoint = TableUnrefEntryPoint )]
    internal static partial void TableUnref( nint table );

    [LibraryImport( Library, EntryPoint = StateNewEntryPoint )]
    internal static partial nint StateNew( XkbHandle table, uint flags );

    [LibraryImport( Library, EntryPoint = StateUnrefEntryPoint )]
    internal static partial void StateUnref( nint state );

    [LibraryImport( Library, EntryPoint = FeedEntryPoint )]
    internal static partial ComposeFeed Feed( XkbHandle state, uint keysym );

    [LibraryImport( Library, EntryPoint = ResetEntryPoint )]
    internal static partial void Reset( XkbHandle state );

    [LibraryImport( Library, EntryPoint = StatusEntryPoint )]
    internal static partial ComposeStatus Status( XkbHandle state );

    [LibraryImport( Library, EntryPoint = TextEntryPoint )]
    internal static partial int Text( XkbHandle state, Span<byte> buffer, nuint size );
}
