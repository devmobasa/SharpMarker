using System.Text;
using Microsoft.Win32.SafeHandles;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.Platform.Wayland;

internal readonly record struct KeyboardLayoutLoadResult( WorkerNotice? Feedback, Exception? Error )
{

    public bool Loaded => Error is null;
}

/// <summary>Owns layout replacement and retains a working map when a replacement fails.</summary>
internal sealed class KeyboardLayoutLoader : IDisposable
{
    public const uint XkbV1Format = 1;

    private const uint MaximumMapBytes = 16 * 1024 * 1024;

    public KeyboardLayout? Current { get; private set; }

    internal bool HasHeldTab( ReadOnlySpan<int> keys )
    {
        foreach ( var key in keys )
        {
            var code = Current?.ResolveChord( ( uint ) key ).Key ?? EvdevKeys.Resolve( ( uint ) key );
            if ( code == KeyCode.Tab )
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Consumes the transferred descriptor even when its format or contents are invalid.</summary>
    public KeyboardLayoutLoadResult Load( uint format, int fd, uint size )
    {
        using var descriptor = new SafeFileHandle( fd, ownsHandle: true );
        try
        {
            if ( format != XkbV1Format || size == 0 || size > MaximumMapBytes )
            {
                throw new InvalidDataException( "Unsupported compositor keyboard map format or size." );
            }

            var bytes = new byte[size];
            var offset = 0;

            // Wayland may share this open-file description with other clients. A
            // positional read neither depends on nor moves its shared seek position.
            while ( offset < bytes.Length )
            {
                var read = RandomAccess.Read( descriptor, bytes.AsSpan( offset ), offset );
                if ( read == 0 )
                {
                    throw new EndOfStreamException( "The compositor keyboard map is truncated." );
                }

                offset += read;
            }

            var replacement = new KeyboardLayout( Encoding
                .UTF8.GetString( bytes )
                .TrimEnd( '\0' ) );

            Current?.Dispose( );
            Current = replacement;

            return default;
        }
        catch ( Exception exception ) when ( exception is IOException
                                                or InvalidDataException
                                                or DllNotFoundException
                                                or ArgumentException
                                                or UnauthorizedAccessException
                                                or EntryPointNotFoundException )
        {
            var fallback = Current is null;
            try
            {
                Current ??= new KeyboardLayout( """
                                                xkb_keymap {
                                                    xkb_keycodes { include "evdev+aliases(qwerty)" };
                                                    xkb_types { include "complete" };
                                                    xkb_compatibility { include "complete" };
                                                    xkb_symbols { include "pc+us+inet(evdev)" };
                                                };
                                                """ );
            }
            catch ( Exception failure ) when ( failure is InvalidDataException or DllNotFoundException or EntryPointNotFoundException )
            {
                return new( WorkerNoticeId.KeyboardEmergencyKeys, new AggregateException( exception, failure ) );
            }

            WorkerNotice notice = fallback ? WorkerNoticeId.KeyboardFallback : WorkerNoticeId.KeyboardPreviousLayout;

            return new KeyboardLayoutLoadResult( notice, exception );
        }
    }

    public void Dispose( )
    {
        Current?.Dispose( );
        Current = null;
    }
}
