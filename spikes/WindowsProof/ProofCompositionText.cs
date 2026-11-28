namespace SharpMarker.WindowsProof;

internal enum ProofCompositionTextKey
{
    SwapChainHelp,
    SwapChainSoftware
}

internal static class ProofCompositionText
{
    internal static string Bilingual( ProofCompositionTextKey key ) => English[key] + "\n" + SimplifiedChinese[key];

    private static readonly Dictionary<ProofCompositionTextKey, string> English = new( )
    {
        [ProofCompositionTextKey.SwapChainHelp] = "DirectComposition with the composition swap chain. Requires ANGLE EGL.",
        [ProofCompositionTextKey.SwapChainSoftware] =
            $"Composition swap chain unavailable with {ProofOptions.Switches.Software}. Using the software redirection surface."
    };

    private static readonly Dictionary<ProofCompositionTextKey, string> SimplifiedChinese = new( )
    {
        [ProofCompositionTextKey.SwapChainHelp] = "使用 DirectComposition 合成交换链。需要 ANGLE EGL。",
        [ProofCompositionTextKey.SwapChainSoftware] = $"使用 {ProofOptions.Switches.Software} 时无法启用合成交换链。将使用软件渲染和重定向表面。"
    };
}
