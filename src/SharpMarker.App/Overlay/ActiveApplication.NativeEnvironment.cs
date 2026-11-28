using System.Collections.Immutable;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using SharpMarker.App.Logging;
using SharpMarker.Config;
using SharpMarker.Platform.Wayland;
using SharpMarker.Rendering;
using SharpMarker.Services;
using SharpMarker.Services.Persistence;
using SharpMarker.Services.Portals;
using ConfigTokens = global::SharpMarker.Config;
using LoggingLevel = Microsoft.Extensions.Logging.LogLevel;

namespace SharpMarker.App;

internal static partial class NativeEnvironment
{
    [LibraryImport( ConfigTokens.NativeNames.Libc, EntryPoint = LocalNames.Unsetenv, StringMarshalling = StringMarshalling.Utf8 )]
    internal static partial int Unset( string name );
}

file static class LocalNames
{
    internal const string Unsetenv = "unsetenv";
}
