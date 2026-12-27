using System.Collections.Immutable;
using System.Globalization;
using Wayscriber.Config;

namespace Wayscriber.Services.Diagnostics;

/// <summary>One fact of the report: a label, the value a copy button copies, how it reads and an optional explanation.</summary>
public sealed record DoctorRow( string Label, string Value, DoctorStatus Status, string? Detail = null )
{
    public DoctorFix Fix { get; init; }
}

public sealed record DoctorSection( DoctorSectionId Id, string Title, ImmutableArray<DoctorRow> Rows );

/// <summary>
/// The report as sections of rows in a language. The text report and Settings › Diagnostics both read these rows, so a row's status and value
/// are decided once.
/// </summary>
public static partial class DoctorRows
{
    private const string TimeFormat = "yyyy-MM-dd HH:mm 'UTC'";

    private const string SecondsTimeFormat = "yyyy-MM-dd HH:mm:ss 'UTC'";

    private const int SecondsPerMinute = 60;

    private const int MinutesPerHour = 60;

    private const long BytesPerKiB = 1024;

    private const long BytesPerMiB = 1024 * 1024;

    public static ImmutableArray<DoctorSection> Build( DoctorReport report, DoctorText text )
    {
        ArgumentNullException.ThrowIfNull( report );
        ArgumentNullException.ThrowIfNull( text );

        return
        [
            Section( DoctorSectionId.CommandsReceived, text, CommandsRows( report.CommandsReceived, text ) ),
            Section( DoctorSectionId.Performance, text, PerformanceRows( report.Performance, text ) ),
            Section( DoctorSectionId.Build, text, BuildRows( report.Build, text ) ),
            Section( DoctorSectionId.Desktop, text, DesktopRows( report.Desktop, text ) ),
            Section( DoctorSectionId.Wayland, text, WaylandRows( report.Wayland, text ) ),
            Section( DoctorSectionId.Portals, text, PortalRows( report.Portals, text ).AddRange( ToggleRows( report, text ) ) ),
            Section( DoctorSectionId.Tools, text, [.. report.Tools.Select( tool => ToolRow( tool, text ) )] ),
            Section( DoctorSectionId.Background, text, BackgroundRows( report.Background, text ) ),
            Section( DoctorSectionId.HyprlandKeys, text, HyprlandRows( report.HyprlandKeys, text ) ),
            Section( DoctorSectionId.Files, text, [.. report.Paths.Select( path => PathRow( path, text ) ), .. RecordingRows( report, text )] ),
            Section( DoctorSectionId.Language, text, LanguageRows( report.Language, text ) )
        ];
    }

    /// <summary>The time a report was generated, as its text heading shows it.</summary>
    public static string GeneratedTime( DateTimeOffset generated ) =>
        generated
            .ToUniversalTime( )
            .ToString( SecondsTimeFormat, CultureInfo.InvariantCulture );

    private static DoctorSection Section( DoctorSectionId id, DoctorText text, ImmutableArray<DoctorRow> rows ) => new( id, text.Sections[id], rows );

    private static ImmutableArray<DoctorRow> BuildRows( DoctorBuild build, DoctorText text )
    {
        var labels = text.Labels;
        var known = build.Version != BuildInfo.UnknownVersion;
        var rows = ImmutableArray.CreateBuilder<DoctorRow>( );
        rows.Add( new( labels[DoctorLabel.Version], known ? build.Version : text.Unknown, known ? DoctorStatus.Ok : DoctorStatus.Warning ) );
        rows.Add( Commit( build.Commit, text ) );
        rows.Add( new( labels[DoctorLabel.RuntimeIdentifier], build.RuntimeIdentifier, DoctorStatus.Info ) );
        rows.Add( new( labels[DoctorLabel.NativeAot], build.NativeAot ? text.Yes : text.No, DoctorStatus.Info ) );
        rows.Add( new( labels[DoctorLabel.Runtime], build.Runtime, DoctorStatus.Info ) );
        if ( build.Executable is { } executable )
        {
            rows.Add( new( labels[DoctorLabel.Executable], executable, DoctorStatus.Info ) );
        }

        return rows.ToImmutable( );
    }

    private static DoctorRow Commit( string? commit, DoctorText text )
    {
        var label = text.Labels[DoctorLabel.Commit];

        return commit is null ? new( label, text.CommitUnavailable, DoctorStatus.Warning ) : new( label, commit, DoctorStatus.Ok );
    }

    private static ImmutableArray<DoctorRow> DesktopRows( DoctorDesktop desktop, DoctorText text )
    {
        var labels = text.Labels;
        var wayland = desktop.SessionType == LocalNames.WaylandSession;
        var rows = ImmutableArray.CreateBuilder<DoctorRow>( );
        rows.Add( new( labels[DoctorLabel.CurrentDesktop], desktop.CurrentDesktop ?? text.NotSet, DoctorStatus.Info ) );
        rows.Add( new( labels[DoctorLabel.SessionType], desktop.SessionType ?? text.NotSet, wayland ? DoctorStatus.Ok : DoctorStatus.Warning ) );
        rows.Add( WaylandDisplay( desktop.WaylandDisplay, text ) );
        if ( desktop.Compositor is { } compositor )
        {
            rows.Add( new( labels[DoctorLabel.Compositor], text.Compositor( compositor.Kind, compositor.Version ), DoctorStatus.Info ) );
        }

        return rows.ToImmutable( );
    }

    private static DoctorRow WaylandDisplay( string? display, DoctorText text )
    {
        var label = text.Labels[DoctorLabel.WaylandDisplay];

        return display is null ? new( label, text.NotSet, DoctorStatus.Missing ) : new( label, display, DoctorStatus.Ok );
    }

    private static ImmutableArray<DoctorRow> WaylandRows( DoctorWayland wayland, DoctorText text )
    {
        if ( wayland.Reach != DoctorReach.Reached )
        {
            return [new( text.Labels[DoctorLabel.Registry], Unreached( wayland.Reach, wayland.Detail, text, text.WaylandUnset ), DoctorStatus.Missing )];
        }

        var overlay = wayland.Protocols.Any( protocol => protocol is { Need: DoctorNeed.Alternative, Version: not null } );
        var scrollPassthrough = HasScrollPassthrough( wayland );

        return [.. wayland.Protocols.Select( protocol => ProtocolRow( protocol, overlay, scrollPassthrough, text ) )];
    }

    private static DoctorRow ProtocolRow( DoctorProtocol protocol, bool overlayPresent, bool scrollPassthroughPresent, DoctorText text )
    {
        var value = protocol.Version is { } version ? text.ProtocolVersion( version ) : text.Missing;
        var detail = Join( text.PartSeparator, Features( protocol.Features, text ), NeedNote( protocol.Need, text ) );

        return new( protocol.Interface, value, ProtocolStatus( protocol, overlayPresent, scrollPassthroughPresent ), detail );
    }

    /// <summary>
    /// A missing required global stops the overlay; a missing shell or scroll-passthrough backend matters only when its alternative is missing too.
    /// </summary>
    private static DoctorStatus ProtocolStatus( DoctorProtocol protocol, bool overlayPresent, bool scrollPassthroughPresent )
    {
        if ( protocol.Version is not null )
        {
            return DoctorStatus.Ok;
        }

        return protocol.Need switch
        {
            DoctorNeed.Required => DoctorStatus.Missing,
            DoctorNeed.Alternative when !overlayPresent => DoctorStatus.Missing,
            DoctorNeed.Alternative => DoctorStatus.Info,
            _ when scrollPassthroughPresent && IsScrollPassthroughOnly( protocol ) => DoctorStatus.Info,
            _ => DoctorStatus.Warning
        };
    }

    private static bool HasScrollPassthrough( DoctorWayland wayland )
    {
        return wayland.Protocols.Any( protocol => protocol.Version is not null && protocol.Features.Contains( DoctorFeature.ScrollPassthrough ) );
    }

    private static bool IsScrollPassthroughOnly( DoctorProtocol protocol ) => protocol.Features is [DoctorFeature.ScrollPassthrough];

    private static string? NeedNote( DoctorNeed need, DoctorText text ) => need switch
    {
        DoctorNeed.Required => text.Required,
        DoctorNeed.Alternative => text.OverlayNeedsOne,
        _ => null
    };

    private static ImmutableArray<DoctorRow> PortalRows( DoctorPortals portals, DoctorText text )
    {
        if ( portals.Reach != DoctorReach.Reached )
        {
            return [new( text.Labels[DoctorLabel.PortalService], Unreached( portals.Reach, portals.Detail, text, text.BusUnset ), DoctorStatus.Warning )];
        }

        return [.. portals.Interfaces.Select( portal => PortalRow( portal, text ) )];
    }

    private static ImmutableArray<DoctorRow> ToggleRows( DoctorReport report, DoctorText text )
    {
        var state = report.CommandsReceived.ToggleShortcut;
        if ( state is null )
        {
            return [];
        }

        var value = state.Registered ? text.ShortcutUnassigned : text.Missing;
        if ( state.Bound )
        {
            value = state.TriggerDescription ?? text.Yes;
        }

        var detail = Join( text.PartSeparator, state.PreferredTrigger, state.Failure );
        if ( state.Registered && !state.Bound )
        {
            detail = Join( text.PartSeparator, detail, text.ShortcutAssignment );
        }

        return [new( text.Labels[DoctorLabel.ToggleShortcut], value, state.Bound ? DoctorStatus.Ok : DoctorStatus.Warning, detail )];
    }

    private static DoctorRow PortalRow( DoctorPortal portal, DoctorText text )
    {
        var value = portal.Version is { } version ? text.ProtocolVersion( version ) : text.Missing;
        var status = portal.Version is null ? DoctorStatus.Warning : DoctorStatus.Ok;

        return new( portal.Interface, value, status, Features( portal.Features, text ) );
    }

    private static string Unreached( DoctorReach reach, string? detail, DoctorText text, string unset ) => reach switch
    {
        DoctorReach.Unset => unset,
        _ => text.Failed( detail ?? text.Unknown )
    };

    private static string Features( ImmutableArray<DoctorFeature> features, DoctorText text ) =>
        string.Join( text.ListSeparator, features.Select( feature => text.Features[feature] ) );

    private static string Join( string separator, params string?[] parts ) =>
        string.Join( separator, parts.Where( part => !string.IsNullOrEmpty( part ) ) );

    private static string Time( DateTimeOffset time ) =>
        time
            .ToUniversalTime( )
            .ToString( TimeFormat, CultureInfo.InvariantCulture );
}

file static class LocalNames
{
    internal const string WaylandSession = "wayland";
}
