using global::Wayland;

namespace SharpMarker.Platform.Wayland;

// Until a seat adapter claims the keyboard, transferred descriptors still need an owner.
internal sealed class UnclaimedKeyboard : WlKeyboard.IEvents
{
    public void OnKeymap( WlKeyboard.KeymapFormatEnum format, int fd, uint size ) => PosixInterop.Close( fd );

    public void OnEnter( uint serial, WlSurface surface, ReadOnlySpan<int> keys )
    {
    }

    public void OnLeave( uint serial, WlSurface surface )
    {
    }

    public void OnKey( uint serial, uint time, uint key, WlKeyboard.KeyStateEnum state )
    {
    }

    public void OnModifiers( uint serial, uint depressed, uint latched, uint locked, uint group )
    {
    }

    public void OnRepeatInfo( int rate, int delay )
    {
    }
}
