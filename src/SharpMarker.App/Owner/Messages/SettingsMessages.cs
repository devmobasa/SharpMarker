using SharpMarker.Config;
using SharpMarker.Interaction.Notices;
using SharpMarker.Services.Portals;
using SharpMarker.Services.Styles;

namespace SharpMarker.App;

internal sealed record ConfigChanged( ConfigLoadResult Result ) : OwnerResult;

/// <summary>The style library file was read again after it changed on disk.</summary>
internal sealed record StyleLibraryChanged( SettingsReadResult<StyleLibrary> Read ) : OwnerResult;

internal sealed record SettingWritten(
    SettingsWriteKind Kind,
    SettingsWriteResult Result,
    AppConfig? Config = null,
    bool AnnounceSuccess = true,
    SettingsButton? Failure = null ) : OwnerResult;

internal sealed record FontsFound( FontCatalog Catalog ) : OwnerResult;

internal sealed record AppearanceObserved( DesktopAppearance Appearance, int Read ) : OwnerResult;
