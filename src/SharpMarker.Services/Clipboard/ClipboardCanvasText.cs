using System.Text;
using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Services.Clipboard;

/// <summary>Canvas paste accepts UTF-8 text without replacing damaged bytes with visible replacement characters.</summary>
public static class ClipboardCanvasText
{
    private static readonly UTF8Encoding Utf8 = new( false, true );

    public static PastedCanvasText Decode( SceneId scene, byte[] bytes, bool asNotes = false )
    {
        try
        {
            return new( scene, Utf8.GetString( bytes ), asNotes );
        }
        catch ( DecoderFallbackException )
        {
            return new( scene, null, asNotes );
        }
    }
}
