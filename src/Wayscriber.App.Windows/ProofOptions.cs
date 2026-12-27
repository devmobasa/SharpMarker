using Wayscriber.Config;
using Wayscriber.Desktop;

namespace Wayscriber.App.Windows;

/// <summary>Which Avalonia composition the proof asks for; Default leaves Avalonia's own order.</summary>
internal enum ProofComposition
{
    Default,
    WinUI,
    DirectComposition,
    Redirection,
    SwapChain
}

/// <summary>
/// How passthrough lets clicks reach other windows: a separate layered window shows the ink (Window), or the drawing window only gains
/// the transparent and no-activate styles (TransparentOnly), which Win32 does not document as click-through for other processes.
/// </summary>
internal enum ProofPassthrough
{
    Window,
    TransparentOnly
}

internal sealed record ProofOptions( string ProfileDirectory, ProofComposition Composition = ProofComposition.Default, bool Software = false,
    ProofPassthrough Passthrough = ProofPassthrough.Window, string? TracePath = null, bool Batches = false, bool Windowed = false,
    bool Help = false, bool TwoWayF6 = false, bool Background = false, bool OpenSettings = false, bool Controls = false )
{
    internal bool CanEnableTwoWayF6 => TwoWayF6 && !Windowed && Passthrough == ProofPassthrough.Window;

    internal PreviewActivation Activation => (Background, OpenSettings, Controls || Windowed) switch
    {
        (true, _, _ ) => PreviewActivation.Present,
        (_, true, _ ) => PreviewActivation.OpenSettings,
        (_, _, true ) => PreviewActivation.ShowControls,
        _ => PreviewActivation.ShowDrawing
    };

    internal bool StartsWithControls => Activation == PreviewActivation.ShowControls;

    internal bool RequiresProfile => Background || OpenSettings;

    internal ProofOptions WithoutProfile( ) => Activation == PreviewActivation.ShowDrawing ? this with { Controls = true } : this;

    internal string SettingsPath => Path.Combine( ProfileDirectory, ProofNames.SettingsFile );

    internal static string Usage => $$"""
        {{BuildInfo.ProductName}} [{{Switches.Composition}} {{Values.WinUI}}|{{Values.DirectComposition}}|{{Values.SwapChain}}|{{Values.Redirection}}]
          [{{Switches.Software}}] [{{Switches.Passthrough}} {{Values.Window}}|{{Values.Transparent}}] [{{Switches.Trace}} FILE.csv [{{Switches.Batches}}]]
          [{{Switches.Profile}} DIRECTORY] [{{Switches.Windowed}}] [{{Switches.TwoWayF6}}]
          [{{Switches.Background}}|{{Switches.OpenSettings}}|{{Switches.Controls}}]
        {{BuildInfo.ProductName}} {{PreviewBuild.VersionOption}} | {{PreviewBuild.ShortVersionOption}}
          {{Switches.Background}} starts in the tray with controls and recovered ink hidden.
          {{Switches.OpenSettings}} opens Settings for this profile.
          {{Switches.Controls}} opens the controls window instead of starting straight into drawing.

        {{Switches.TwoWayF6}}
          Experimental. Reserves F6 while the full-screen overlay passes clicks through.
          The active app cannot use F6 during that time.

        {{Switches.Composition}} {{Values.SwapChain}}
        {{ProofCompositionText.Bilingual( ProofCompositionTextKey.SwapChainHelp )}}
        """;

    internal static ProofParse Parse( IReadOnlyList<string> args, string defaultProfile )
    {
        var options = new ProofOptions( defaultProfile );
        for ( var index = 0; index < args.Count; index++ )
        {
            var name = args[index];
            var value = index + 1 < args.Count ? args[index + 1] : null;
            var next = Apply( options, name, value );
            if ( next.Options is not { } applied )
            {
                return next;
            }

            options = applied;
            if ( TakesValue( name ) )
            {
                index++;
            }
        }

        var startupModes = (options.Background ? 1 : 0) + (options.OpenSettings ? 1 : 0) + (options.Controls ? 1 : 0);
        if ( startupModes > 1 )
        {
            return new( null, $"{Switches.Background}, {Switches.OpenSettings} and {Switches.Controls} must be used separately." );
        }

        if ( options.TwoWayF6 && !options.CanEnableTwoWayF6 )
        {
            return new( null, $"{Switches.TwoWayF6} requires the full-screen overlay with {Switches.Passthrough} window." );
        }

        return new( options, null );
    }

    private static ProofParse Apply( ProofOptions options, string name, string? value )
    {
        if ( TakesValue( name ) && IsMissing( value ) )
        {
            return new( null, name + " needs a value. Use " + Switches.Help + "." );
        }

        return name switch
        {
            Switches.Help => new( options with { Help = true }, null ),
            Switches.Software => new( options with { Software = true }, null ),
            Switches.Windowed => new( options with { Windowed = true }, null ),
            Switches.TwoWayF6 => new( options with { TwoWayF6 = true }, null ),
            Switches.Batches => new( options with { Batches = true }, null ),
            Switches.Background => new( options with { Background = true }, null ),
            Switches.OpenSettings => new( options with { OpenSettings = true }, null ),
            Switches.Controls => new( options with { Controls = true }, null ),
            Switches.Trace => WithPath( value!, path => options with { TracePath = path } ),
            Switches.Profile => WithPath( value!, path => options with { ProfileDirectory = path } ),
            Switches.Composition => WithComposition( options, value! ),
            Switches.Passthrough => WithPassthrough( options, value! ),
            _ => new( null, "Unknown option " + name + ". Use " + Switches.Help + "." )
        };
    }

    private static ProofParse WithPath( string value, Func<string, ProofOptions> apply )
    {
        try
        {
            return new( apply( Path.GetFullPath( value ) ), null );
        }
        catch ( Exception error ) when ( error is ArgumentException or NotSupportedException or PathTooLongException )
        {
            return new( null, "Not a usable path: " + value + ". " + error.Message );
        }
    }

    private static ProofParse WithComposition( ProofOptions options, string value ) => value switch
    {
        Values.WinUI => new( options with { Composition = ProofComposition.WinUI }, null ),
        Values.DirectComposition => new( options with { Composition = ProofComposition.DirectComposition }, null ),
        Values.SwapChain => new( options with { Composition = ProofComposition.SwapChain }, null ),
        Values.Redirection => new( options with { Composition = ProofComposition.Redirection }, null ),
        _ => new( null, $"Unknown composition {value}. Use {Values.WinUI}, {Values.DirectComposition}, {Values.SwapChain} or {Values.Redirection}." )
    };

    private static ProofParse WithPassthrough( ProofOptions options, string value ) => value switch
    {
        Values.Window => new( options with { Passthrough = ProofPassthrough.Window }, null ),
        Values.Transparent => new( options with { Passthrough = ProofPassthrough.TransparentOnly }, null ),
        _ => new( null, $"Unknown passthrough {value}. Use {Values.Window} or {Values.Transparent}." )
    };

    private static bool TakesValue( string name ) => name is Switches.Trace or Switches.Profile or Switches.Composition or Switches.Passthrough;

    /// <summary>A missing value, or the next switch where a value should be, as in "--trace --software".</summary>
    private static bool IsMissing( string? value ) =>
        string.IsNullOrWhiteSpace( value ) || value.StartsWith( SwitchPrefix, StringComparison.Ordinal );

    private const string SwitchPrefix = "--";

    internal static class Switches
    {
        internal const string Help = "--help";

        internal const string Software = "--software";

        internal const string Windowed = "--windowed";

        internal const string TwoWayF6 = "--two-way-f6";

        internal const string Trace = "--trace";

        internal const string Batches = "--batches";

        internal const string Background = "--background";

        internal const string OpenSettings = "--open-settings";

        internal const string Controls = "--controls";

        internal const string Profile = "--profile";

        internal const string Composition = "--composition";

        internal const string Passthrough = "--passthrough";
    }

    private static class Values
    {
        internal const string WinUI = "winui";

        internal const string DirectComposition = "dcomp";

        internal const string SwapChain = "swapchain";

        internal const string Redirection = "redirection";

        internal const string Window = "window";

        internal const string Transparent = "transparent";
    }
}

internal sealed record ProofParse( ProofOptions? Options, string? Error );

internal static class ProofNames
{
    internal const string SettingsFile = "settings.json";
}
