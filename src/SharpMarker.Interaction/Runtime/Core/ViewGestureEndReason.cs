namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>How the owning view lease ends, shared by routing and Host's view/capture owner.</summary>
public enum ViewGestureEndReason : byte
{
    Lifted, ThirdFinger, Canceled, Escape, Epoch, OwnerChanged, Hidden, PageEdge, Command
}
