using System.Globalization;
using SharpMarker.Interaction.Names;

namespace SharpMarker.Interaction.Localization;

/// <summary>Compositor capability and output notices reported through the controller boundary.</summary>
public abstract class PlatformNoticesText
{
    /// <param name="transform">The language's construction-time transform, applied once to each message.</param>
    /// <param name="messages">The language's text for each <see cref="PlatformNoticeId"/>.</param>
    protected PlatformNoticesText( Func<string, string>? transform, IReadOnlyDictionary<PlatformNoticeId, string> messages ) =>
        Messages = TextTables.Translate( messages, transform );

    public IReadOnlyDictionary<PlatformNoticeId, string> Messages { get; }

    public abstract string MovedToOutput( string? name );

    public abstract string OutputName( uint id );
}

public sealed class EnglishPlatformNoticesText : PlatformNoticesText
{
    private readonly string _movedToOutput;

    private readonly string _outputName;

    private static readonly Dictionary<PlatformNoticeId, string> MessageCaptions = new( )
    {
        [PlatformNoticeId.MonitorMoveBusy] = "Finish the current operation before moving to another monitor",
        [PlatformNoticeId.ResizeFailed] = "Display buffers could not be resized; the previous size is retained.",
        [PlatformNoticeId.ScaleChanged] = "Display scale changed.",
        [PlatformNoticeId.PaintFailed] = "A shape or preview could not be painted; saved shapes can still be edited or removed.",
        [PlatformNoticeId.CaptureRestoreTimeout] = "Screenshot restore acknowledgement timed out · saving continues"
    };

    public EnglishPlatformNoticesText( Func<string, string>? transform = null ) : base( transform, MessageCaptions )
    {
        transform ??= static value => value;
        _movedToOutput = transform( "Moved to {0}" );
        _outputName = transform( "Output {0}" );
    }

    public override string MovedToOutput( string? name ) => string.Format( CultureInfo.InvariantCulture, _movedToOutput, name );

    public override string OutputName( uint id ) => string.Format( CultureInfo.InvariantCulture, _outputName, id );
}
