namespace SharpMarker.Interaction.Tests;

/// <summary>The existing overlay surface scenarios also exercise the complete shipped Chinese snapshot.</summary>
public sealed class InterfaceChineseSurfaceTests : InterfaceLanguageSurfaceTests
{
    protected override UiText Text => UiText.SimplifiedChinese;
}
