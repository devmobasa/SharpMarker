using System.Collections.Immutable;
using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Services.Integration;

namespace SharpMarker.Services.Diagnostics;

public static partial class DoctorRows
{
    private static DoctorRow ToolRow( DoctorTool tool, DoctorText text )
    {
        var value = tool.State switch
        {
            DoctorToolState.Found => tool.Version ?? text.Unknown,
            DoctorToolState.Missing => text.Missing,
            _ => text.Failed( tool.Detail ?? text.Unknown )
        };

        var languages = LanguagesPart( tool, text );
        var missing = tool.MissingLanguages.IsEmpty ? null : text.MissingLanguages( string.Join( text.ListSeparator, tool.MissingLanguages ) );
        var encoders = tool.MissingEncoders.IsEmpty ? null : text.MissingEncoders( string.Join( text.ListSeparator, tool.MissingEncoders ) );
        var detail = Join( text.PartSeparator, Features( tool.Features, text ), languages, missing, encoders );

        return new( tool.Name, value, ToolStatus( tool ), detail );
    }

    /// <summary>The installed languages, or why they are unknown when the program answered with its version but not with them.</summary>
    private static string? LanguagesPart( DoctorTool tool, DoctorText text )
    {
        if ( tool is { State: DoctorToolState.Found, Detail: { } failure } )
        {
            return text.Languages( text.Failed( failure ) );
        }

        return tool.Languages.IsEmpty ? null : text.Languages( string.Join( text.ListSeparator, tool.Languages ) );
    }

    private static DoctorStatus ToolStatus( DoctorTool tool ) => IsComplete( tool ) ? DoctorStatus.Ok : DoctorStatus.Warning;

    private static bool IsComplete( DoctorTool tool ) =>
        tool is { State: DoctorToolState.Found, MissingLanguages.IsEmpty: true, MissingEncoders.IsEmpty: true, Detail: null };

    private static ImmutableArray<DoctorRow> BackgroundRows( DoctorBackground background, DoctorText text )
    {
        var labels = text.Labels;
        var service = background.Service;

        return
        [
            TrayRow( background.Tray, text ),
            DaemonRow( background.Daemon, text ),
            ServiceFileRow( service.UnitFile, text ),
            new( labels[DoctorLabel.ServiceEnabled], ServiceState( service.Enabled, service.Detail, text ), ServiceStatus( service.Enabled ) ),
            new( labels[DoctorLabel.ServiceActive], ServiceState( service.Active, service.Detail, text ), ServiceStatus( service.Active ) ),
            FileRow( labels[DoctorLabel.DesktopEntry], service.DesktopEntry, text )
        ];
    }

    private static DoctorRow ServiceFileRow( SetupFileState state, DoctorText text )
    {
        var row = FileRow( text.Labels[DoctorLabel.ServiceFile], state, text );

        return state == SetupFileState.NotInstalled ? row with { Status = DoctorStatus.Warning, Fix = DoctorFix.Background } : row;
    }

    private static DoctorRow TrayRow( DoctorTray tray, DoctorText text )
    {
        var label = text.Labels[DoctorLabel.TrayHost];
        if ( tray.Reach != DoctorReach.Reached )
        {
            return new( label, Unreached( tray.Reach, tray.Detail, text, text.BusUnset ), DoctorStatus.Warning );
        }

        return tray.HostPresent is true ? new( label, text.TrayHostPresent, DoctorStatus.Ok ) : new( label, text.TrayHostMissing, DoctorStatus.Warning );
    }

    private static DoctorRow DaemonRow( DoctorDaemon daemon, DoctorText text )
    {
        var label = text.Labels[DoctorLabel.Daemon];
        if ( !daemon.Running )
        {
            return new( label, text.NotRunning, DoctorStatus.Info );
        }

        var uptime = daemon.UptimeSeconds is { } seconds ? Duration( seconds, text ) : null;

        return new( label, text.Running( daemon.ProcessId, uptime ), DoctorStatus.Ok );
    }

    private static string Duration( long seconds, DoctorText text )
    {
        var minutes = seconds / SecondsPerMinute;
        if ( minutes == 0 )
        {
            return text.Seconds( seconds );
        }

        return minutes < MinutesPerHour ? text.Minutes( minutes ) : text.Hours( minutes / MinutesPerHour, minutes % MinutesPerHour );
    }

    private static DoctorRow FileRow( string label, SetupFileState state, DoctorText text )
    {
        var status = state switch
        {
            SetupFileState.Installed => DoctorStatus.Ok,
            SetupFileState.NotInstalled => DoctorStatus.Info,
            _ => DoctorStatus.Warning
        };

        return new( label, text.FileStates[state], status );
    }

    private static string ServiceState( string? state, string? detail, DoctorText text )
    {
        if ( state is not null )
        {
            return state;
        }

        return detail is null ? text.Unknown : text.Failed( detail );
    }

    private static DoctorStatus ServiceStatus( string? state ) => state is LocalNames.Enabled or LocalNames.Active ? DoctorStatus.Ok : DoctorStatus.Info;

    private static DoctorRow PathRow( DoctorPath path, DoctorText text )
    {
        var label = text.Paths[path.Id];
        if ( !path.Exists )
        {
            return new( label, path.Path, DoctorStatus.Info, text.NotCreated );
        }

        var kind = path.Folder ? text.Folder : path.Bytes is { } bytes ? Size( bytes, text ) : null;
        var modified = path.Modified is { } time ? text.Modified( Time( time ) ) : null;

        return new( label, path.Path, DoctorStatus.Ok, Join( text.PartSeparator, kind, modified ) );
    }

    private static string Size( long bytes, DoctorText text )
    {
        if ( bytes < BytesPerKiB )
        {
            return text.Size( bytes.ToString( CultureInfo.InvariantCulture ), DoctorSizeUnit.Bytes );
        }

        if ( bytes < BytesPerMiB )
        {
            return text.Size( Fraction( bytes, BytesPerKiB ), DoctorSizeUnit.KiB );
        }

        return text.Size( Fraction( bytes, BytesPerMiB ), DoctorSizeUnit.MiB );
    }

    private static string Fraction( long bytes, long unit ) => (( double ) bytes / unit).ToString( LocalNames.OneDecimal, CultureInfo.InvariantCulture );

    private static ImmutableArray<DoctorRow> LanguageRows( DoctorLanguage language, DoctorText text )
    {
        var labels = text.Labels;

        return
        [
            new( labels[DoctorLabel.InterfaceLanguage], language.Code, DoctorStatus.Ok ),
            new( labels[DoctorLabel.LanguageSetting], language.Setting, DoctorStatus.Info ),
            new( labels[DoctorLabel.LanguageOverride], language.Override ?? text.NotSet, DoctorStatus.Info ),
            ChineseFontRow( language, text )
        ];
    }

    /// <summary>A missing Chinese font matters only when the interface is Chinese; otherwise the row only says what a switch would find.</summary>
    private static DoctorRow ChineseFontRow( DoctorLanguage language, DoctorText text )
    {
        var label = text.Labels[DoctorLabel.ChineseFont];
        if ( language.ChineseFont is { } font )
        {
            return new( label, font, DoctorStatus.Ok );
        }

        var chinese = language.Code == UiLanguageNames.SimplifiedChinese;

        return new( label, text.NoChineseFont, chinese ? DoctorStatus.Missing : DoctorStatus.Info );
    }
}

file static class LocalNames
{
    internal const string Active = "active";

    internal const string Enabled = "enabled";

    internal const string OneDecimal = "0.0";
}
