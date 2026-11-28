using System.Collections.Frozen;

namespace SharpMarker.Services.Shortcuts;

/// <summary>Immutable portal descriptions supplied at registration, never a process-wide current language.</summary>
public abstract class ServiceText
{
    public static ServiceText English { get; } = new EnglishServiceText( );

    public abstract IReadOnlyDictionary<string, string> Shortcuts { get; }

    public abstract Images.FileChooserText FileChoosers { get; }

    public abstract string StartupFailureTitle { get; }
}

public sealed class EnglishServiceText : ServiceText
{
    public EnglishServiceText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        StartupFailureTitle = transform( "Wayscriber could not start" );
        FileChoosers = new Images.EnglishFileChooserText( transform );
        var captions = new Dictionary<string, string>( StringComparer.Ordinal )
        {
            [SharpMarker.Config.ToggleShortcut.Id] = "Show or hide overlay",
            [ProtocolNames.TogglePassthrough] = "Passthrough on or off",
            [ProtocolNames.DrawHold] = "Draw while held, in passthrough",
            [ProtocolNames.DrawToggle] = "Drawing on or off, in passthrough",
            [ProtocolNames.DrawStroke] = "Draw one stroke, in passthrough"
        };
        Shortcuts = captions.ToFrozenDictionary( pair => pair.Key, pair => transform( pair.Value ), StringComparer.Ordinal );
    }

    public override IReadOnlyDictionary<string, string> Shortcuts { get; }

    public override Images.FileChooserText FileChoosers { get; }

    public override string StartupFailureTitle { get; }
}
