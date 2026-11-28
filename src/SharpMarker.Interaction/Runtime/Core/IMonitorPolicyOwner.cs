namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>What the monitor policy asks of the display owner that hosts the monitors; every call is on the owner thread.</summary>
public interface IMonitorPolicyOwner
{
    /// <summary>
    /// Something under way ties the toolbar to its monitor, so neither the pointer nor Next and Previous monitor moves it: its surface is
    /// closed or unmapped for a dialog, a capture holds the overlay or a direct read runs, an effect waits for a sharp frame, or the
    /// controller holds an operation tied to the monitor, such as a paste still on its way.
    /// </summary>
    bool IsOutputBusy { get; }

    /// <summary>Carries out an outcome's effects, as input does.</summary>
    void Perform( Outcome outcome );
}
