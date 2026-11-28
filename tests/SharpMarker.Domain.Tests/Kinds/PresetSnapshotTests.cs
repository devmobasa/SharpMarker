using SharpMarker.Domain.Kinds;

namespace SharpMarker.Domain.Tests;

public sealed class PresetSnapshotTests
{
    [Fact]
    public void PlainTextWithABackgroundIsNotCapturedAsAStickyNote( )
    {
        var tools = ToolSettings.Create( );
        var shape = Text( tools, wrap: null );

        var slot = PresetSnapshots.Capture( tools, shape );

        Assert.Equal( Tool.Text, slot.Tool );
        Assert.False( slot.StickyNote );
        Assert.Null( slot.NoteColor );
        Assert.Equal( shape.TextStyle.Background, slot.Text.Background );
    }

    [Fact]
    public void WrappedTextWithABackgroundIsCapturedAsAStickyNoteWithItsColour( )
    {
        var tools = ToolSettings.Create( );
        var shape = Text( tools, wrap: StickyNotes.DefaultWrapWidth );

        var slot = PresetSnapshots.Capture( tools, shape );

        Assert.True( slot.StickyNote );
        Assert.Equal( StickyNotes.DefaultColor, slot.NoteColor );
    }

    private static TextShape Text( ToolSettings tools, float? wrap ) => StickyNotes.Create( tools, StickyNotes.DefaultColor ) with
    {
        WrapWidth = wrap
    };
}
