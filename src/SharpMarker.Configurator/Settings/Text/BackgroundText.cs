using System.Collections.Frozen;
using System.Globalization;

namespace SharpMarker.Configurator;

/// <summary>Selected captions and structured integration results for the Background page.</summary>
public abstract partial class BackgroundText
{
    public abstract string Title { get; }

    public abstract string InitialStatus { get; }

    public abstract string Refresh { get; }

    public abstract string InstallService { get; }

    public abstract string InstallServiceOnly { get; }

    public abstract string RemoveService { get; }

    public abstract string InstallDesktop { get; }

    public abstract string RemoveDesktop { get; }

    public abstract string OpenShortcuts { get; }

    public abstract string Working { get; }
}

public sealed partial class EnglishBackgroundText : BackgroundText
{
    public EnglishBackgroundText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        _shortcutText = transform;
        Title = transform( "Background" );
        InitialStatus = transform( "Choose Refresh to read service and desktop entry status." );
        Refresh = transform( "Refresh" );
        InstallService = transform( "Install, enable and start service" );
        InstallServiceOnly = transform( "Install service only" );
        RemoveService = transform( "Remove service and restore previous setup" );
        InstallDesktop = transform( "Install desktop entry" );
        RemoveDesktop = transform( "Remove desktop entry and restore previous file" );
        OpenShortcuts = transform( "Set up the show or hide shortcut" );
        Working = transform( "Working…" );
        InitializeMessages( transform );
        FileStates = FileCaptions.ToFrozenDictionary( pair => pair.Key, pair => transform( pair.Value ) );
        Results = ResultCaptions.ToFrozenDictionary( pair => pair.Key, pair => transform( pair.Value ) );
        Failures = FailureCaptions.ToFrozenDictionary( pair => pair.Key, pair => transform( pair.Value ) );
        ProcessFailures = ProcessCaptions.ToFrozenDictionary( pair => pair.Key, pair => transform( pair.Value ) );
        ServiceStates = ServiceCaptions.ToFrozenDictionary( pair => pair.Key, pair => transform( pair.Value ), StringComparer.Ordinal );
    }

    public override string Title { get; }

    public override string InitialStatus { get; }

    public override string Refresh { get; }

    public override string InstallService { get; }

    public override string InstallServiceOnly { get; }

    public override string RemoveService { get; }

    public override string InstallDesktop { get; }

    public override string RemoveDesktop { get; }

    public override string OpenShortcuts { get; }

    public override string Working { get; }
}
