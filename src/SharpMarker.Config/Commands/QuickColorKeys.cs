using System.Collections.Immutable;

namespace SharpMarker.Config;

/// <summary>
/// The colour commands that choose quick-colour slots, by slot: Wayscriber's eight colour keys, R, G, B, Y, O, P, W and K by default, in its
/// order. Purple, which Wayscriber does not have, keeps a colour of its own.
/// </summary>
public static class QuickColorKeys
{
    public static ImmutableArray<string> Commands { get; } =
    [
        CommandNames.SetColorRed, CommandNames.SetColorGreen, CommandNames.SetColorBlue, CommandNames.SetColorYellow, CommandNames.SetColorOrange,
        CommandNames.SetColorPink, CommandNames.SetColorWhite, CommandNames.SetColorBlack
    ];

    /// <summary>The slot a colour command chooses, or -1 for a command that sets a colour of its own.</summary>
    public static int Slot( string command ) => Commands.IndexOf( command );
}
