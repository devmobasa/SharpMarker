using SharpMarker.Platform.Wayland;

namespace SharpMarker.Platform.Tests;

/// <summary>Where each event leads what a monitor's surface shows, from each frame; nothing else changes it.</summary>
public sealed class HostFrameTests
{
    private static readonly HostFrameEvent[] Events =
    [
        HostFrameEvent.CommittedNormal, HostFrameEvent.CommittedTransparent, HostFrameEvent.TransparentDrawn, HostFrameEvent.Unmapped
    ];

    [Fact]
    public void EachEventLeadsFromEachStateWhereTheTableSays( )
    {
        // Each row lists the frame each event above leads to, in the same order: a commit replaces whatever showed, an unmap leaves nothing,
        // and the drawn callback counts only for the transparent frame it belongs to.
        (HostFrame From, HostFrame[] To)[] table =
        [
            (HostFrame.Unmapped, [HostFrame.Normal, HostFrame.HiddenCommitted, HostFrame.Unmapped, HostFrame.Unmapped]),
            (HostFrame.Normal, [HostFrame.Normal, HostFrame.HiddenCommitted, HostFrame.Normal, HostFrame.Unmapped]),
            (HostFrame.HiddenCommitted, [HostFrame.Normal, HostFrame.HiddenCommitted, HostFrame.HiddenShown, HostFrame.Unmapped]),
            (HostFrame.HiddenShown, [HostFrame.Normal, HostFrame.HiddenCommitted, HostFrame.HiddenShown, HostFrame.Unmapped])
        ];

        Assert.Equal( Enum.GetValues<HostFrame>( ), table.Select( row => row.From ) );
        Assert.Equal( Enum.GetValues<HostFrameEvent>( ), Events );

        foreach ( var (from, to) in table )
        {
            Assert.Equal( to, Events.Select( change => OverlayHost.After( from, change ) ) );
        }
    }
}
