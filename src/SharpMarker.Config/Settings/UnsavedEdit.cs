namespace SharpMarker.Config;

/// <summary>An edited settings value that is not saved, and the version of the file it was edited from, which a save of it must still find.</summary>
public sealed record UnsavedEdit<T>( T Value, SettingsVersion Version ) where T : class;
