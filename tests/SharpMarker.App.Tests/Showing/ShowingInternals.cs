using System.Reflection;
using SharpMarker.Platform.Wayland;

namespace SharpMarker.App.Tests;

/// <summary>
/// Reaches into the showing lifecycle where it has no surface of its own: a test that drives an overlay it made by hand installs it without
/// the opening a real showing runs, a fixture debounces requests as the owner loop's start would, and a test shows the overlay directly.
/// </summary>
internal static class ShowingInternals
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;

    /// <summary>
    /// Makes <paramref name="overlay"/> the overlay shown, open without the opening a real showing runs; null forgets it without the hide's
    /// steps.
    /// </summary>
    internal static void Install( ShowingLifecycle showing, WaylandOverlayRuntime? overlay ) =>
        typeof( ShowingLifecycle ).GetProperty( nameof( ShowingLifecycle.State ), Flags )!.SetValue( showing, Shown( overlay ) );

    private static ShowingState Shown( WaylandOverlayRuntime? overlay ) =>
        overlay is null ? new ShowingState.Hidden( ) : new ShowingState.Open( overlay, false );

    /// <summary>Puts the showing where a test needs it, as its writer would have.</summary>
    internal static void Move( ShowingLifecycle showing, ShowingState state ) =>
        typeof( ShowingLifecycle ).GetProperty( nameof( ShowingLifecycle.State ), Flags )!.SetValue( showing, state );

    internal static object? Field( ShowingLifecycle showing, string name ) => typeof( ShowingLifecycle ).GetField( name, Flags )!.GetValue( showing );

    internal static void Field( ShowingLifecycle showing, string name, object? value ) =>
        typeof( ShowingLifecycle ).GetField( name, Flags )!.SetValue( showing, value );

    internal static void Invoke( ShowingLifecycle showing, string method, params object[] arguments ) =>
        typeof( ShowingLifecycle ).GetMethod( method, Flags )!.Invoke( showing, arguments );
}
