namespace SharpMarker.Configurator.Tests;

/// <summary>Runs every whole-window probe and its negative controls through the shipped Chinese selection.</summary>
public sealed class SettingsChineseLocaleTests : SettingsPseudoLocaleTests
{
    protected override bool IsChinese => true;
}
