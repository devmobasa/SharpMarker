using System.Runtime.InteropServices;

namespace SharpMarker.TestSupport;

/// <summary>
/// Sets or removes a variable from the native process environment until disposed, then restores its value.
/// Native libraries such as libwayland read the C environment, which
/// <see cref="Environment.SetEnvironmentVariable(string, string?)"/> does not change on Unix.
/// Use it only in the <c>Native environment</c> collection, because the C environment is not
/// thread-safe.
/// </summary>
internal sealed class NativeEnvironmentVariable : IDisposable
{
    private readonly string _name;

    private readonly string? _previous;

    private NativeEnvironmentVariable( string name )
    {
        _name = name;
        _previous = Marshal.PtrToStringUTF8( getenv( name ) );
    }

    public static NativeEnvironmentVariable Set( string name, string value )
    {
        var variable = new NativeEnvironmentVariable( name );
        Assert.Equal( 0, setenv( name, value, 1 ) );

        return variable;
    }

    public static NativeEnvironmentVariable Unset( string name )
    {
        var variable = new NativeEnvironmentVariable( name );
        Assert.Equal( 0, unsetenv( name ) );

        return variable;
    }

    public void Dispose( )
    {
        var restored = _previous is null ? unsetenv( _name ) : setenv( _name, _previous, 1 );
        Assert.Equal( 0, restored );
    }

    [DllImport( "libc", CharSet = CharSet.Ansi, ExactSpelling = true )]
    private static extern nint getenv( string name );

    [DllImport( "libc", CharSet = CharSet.Ansi, ExactSpelling = true )]
    private static extern int setenv( string name, string value, int overwrite );

    [DllImport( "libc", CharSet = CharSet.Ansi, ExactSpelling = true )]
    private static extern int unsetenv( string name );
}
