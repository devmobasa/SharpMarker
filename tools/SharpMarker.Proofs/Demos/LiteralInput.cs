using System.Text.Json.Nodes;
using SharpMarker.Tooling;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>Checks literal text delivery separately from editor conversion, through the real wtype and application keyboard path.</summary>
internal static class LiteralInput
{
    private const string Name = "literal-input";

    private const string Configuration = "literal-input.json";

    private const string TextInput = "TextInput";

    private const string NamedMinusFrame = "named-minus.png";

    private const string NamedBulletFrame = "named-bullet.png";

    private const string EmptyFrame = "empty.png";

    private const string LiteralFramePrefix = "literal-";

    internal static readonly Proof Proof = new( ProofGroups.Demo, Name, "Deliver literal hyphens and option-like text through the real keyboard.",
        [ProofOptions.AppOption], [], [], Run );

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, 1280, 800, cancellation: cancellation )
            .ConfigureAwait( false );

        var config = overlay.Config( Configuration, new JsonObject
        {
            [ToolingTokens.PropertyNames.SchemaVersion] = 1,
            [PropertyNames.Overlay] = new JsonObject { [PropertyNames.DefaultMode] = "whiteboard", [PropertyNames.OnboardingHints] = false },
            [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false }
        } );

        var app = await overlay
            .Launch( Name, [CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config], cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Press( "t" )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 300 300\ndown\nup", cancellation )
            .ConfigureAwait( false );

        // A named Minus key is an independent control for the same physical key that text typing must send.
        await overlay
            .Press( "minus" )
            .ConfigureAwait( false );

        await Expect( app, "-", NamedMinusFrame, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Press( "space" )
            .ConfigureAwait( false );

        await Expect( app, "• ", NamedBulletFrame, cancellation )
            .ConfigureAwait( false );

        foreach ( var text in new[] { "-", "--", "-k A" } )
        {
            await overlay
                .Chord( "a", "ctrl" )
                .ConfigureAwait( false );

            await overlay
                .Press( "BackSpace" )
                .ConfigureAwait( false );

            await Expect( app, "", EmptyFrame, cancellation )
                .ConfigureAwait( false );

            await overlay
                .Type( text )
                .ConfigureAwait( false );

            await Expect( app, text, LiteralFramePrefix + text.Length + StorageNames.Png, cancellation )
                .ConfigureAwait( false );
        }

        await app
            .Stop( )
            .ConfigureAwait( false );

        return new JsonObject { [TextInput] = "-k A" };
    }

    private static async Task Expect( OverlayApp app, string text, string file, CancellationToken cancellation )
    {
        await app
            .SnapshotUntil( snapshot => snapshot.State[TextInput]?.GetValue<string>( ) == text,
                "Literal keyboard text must equal " + JsonValue.Create( text ), cancellation: cancellation )
            .ConfigureAwait( false );

        await app
            .Snapshot( file, cancellation )
            .ConfigureAwait( false );
    }
}
