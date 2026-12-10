using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using SharpMarker.Config;
using SharpMarker.Services.Styles;

namespace SharpMarker.DesktopPreview;

/// <summary>Whether two sets of profile preferences are the same, compared by what the profile would write for each part.</summary>
internal static class PreviewPreferenceComparison
{
    internal static bool AreSame( PreviewPreferences left, PreviewPreferences right ) =>
        left.DefaultSessionConfigReadable == right.DefaultSessionConfigReadable &&
        left.ReleaseNotice == right.ReleaseNotice &&
        ConfigurationStore.Format( left.Authored ) == ConfigurationStore.Format( right.Authored ) &&
        IsSameValue( left.Toolbar, right.Toolbar, ConfigJson.Default.ToolbarConfig ) &&
        IsSameValue( left.Overlay, right.Overlay, ConfigJson.Default.OverlayPreferences ) &&
        IsSameValue( left.Onboarding, right.Onboarding, OnboardingJson.Default.OnboardingDocument ) &&
        IsSameValue( left.Styles, right.Styles, StyleLibraryJson.Default.StyleLibrary );

    private static bool IsSameValue<T>( T left, T right, JsonTypeInfo<T> type ) =>
        JsonSerializer.Serialize( left, type ) == JsonSerializer.Serialize( right, type );
}
