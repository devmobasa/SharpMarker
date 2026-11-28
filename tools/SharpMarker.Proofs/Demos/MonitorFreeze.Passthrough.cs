namespace SharpMarker.Proofs.Demos;

/// <summary>A monitor left passing input through passes it through again when the toolbar comes back, from a monitor frozen on its own.</summary>
internal static partial class MonitorFreeze
{
    private const string PassthroughReturnsName = "passthrough_returns";

    /// <summary>
    /// SECOND, with the toolbar, passes input through; the toolbar follows the pointer to TEST, which freezes on its own; Next monitor takes
    /// the toolbar back to SECOND, which ends TEST's freeze and passes input through again, as SECOND was left.
    /// </summary>
    private static async Task<bool> PassthroughReturns( OwnedOverlay overlay, OverlayApp app, CancellationToken cancellation )
    {
        await overlay
            .Press( PropertyNames.F6 )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => IsPassingThrough( snapshot ) && MonitorSteps.ActiveOutput( snapshot ) == overlay.SecondOutput,
                "SECOND passing input through", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Gesture( $"move 300 450\nsleep {RestMs}", LayoutWidth, Height, cancellation, desktop: true )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => MonitorSteps.ActiveOutput( snapshot ) == overlay.TestOutput, "The toolbar on TEST", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Palette( "Freeze this monitor" )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => FrozenAsset( snapshot ) is not null && Tiles( snapshot ) == 0, "TEST frozen alone again",
                cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Palette( "Next monitor" )
            .ConfigureAwait( false );

        var back = await app
            .SnapshotUntil( snapshot => MonitorSteps.ActiveOutput( snapshot ) == overlay.SecondOutput, "The toolbar back on SECOND",
                cancellation: cancellation )
            .ConfigureAwait( false );

        var returned = IsPassingThrough( back ) && FrozenAsset( back ) is null;
        Proof.Require( returned, "SECOND must pass input through again with TEST's freeze ended, as SECOND was left." );

        return returned;
    }

    private static bool IsPassingThrough( AppSnapshot snapshot ) => snapshot.State[PropertyNames.PassingThrough]?.GetValue<bool>( ) == true;
}
