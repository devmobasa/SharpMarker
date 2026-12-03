namespace SharpMarker.App;

internal sealed class EnglishWayscriberText( ) : WayscriberText( new Dictionary<WayscriberCaption, string>
{
    [WayscriberCaption.Help] = """
                              --import-wayscriber [--dry-run]  Import Wayscriber settings and saved work; preview with --dry-run.
                              --language auto|en|zh-CN        Interface language for this run; does not change saved settings.
                              --verbose, -v                  Show every import mapping and missing catalogue entry.
                              """,
    [WayscriberCaption.InvalidLanguage] = "--language requires auto, en or zh-CN.",
    [WayscriberCaption.Capabilities] = "--runtime-capabilities: use --doctor --json.",
    [WayscriberCaption.ImportOptions] = "--import-wayscriber accepts only --dry-run, --verbose and --language; run other commands separately.",
    [WayscriberCaption.DryRunOnly] = "--dry-run requires --import-wayscriber.",
    [WayscriberCaption.Summary] = "Imported {0} sessions and {1} shapes.",
    [WayscriberCaption.Preview] = "Would import {0} sessions and {1} shapes; no files changed.",
    [WayscriberCaption.Failure] = "Import could not finish. Review the invalid entries and retry.",
    [WayscriberCaption.Mapped] = "Mapped",
    [WayscriberCaption.Skipped] = "Skipped",
    [WayscriberCaption.Unknown] = "Unknown",
    [WayscriberCaption.Invalid] = "Invalid",
    [WayscriberCaption.Existing] = "Already imported",
    [WayscriberCaption.Details] = "Skipped settings and objects: see docs/wayscriber-compatibility.md. Existing saved work is kept.",
    [WayscriberCaption.ControlOverrides] = "Control requests cannot be combined with overlay options; " +
                                          "use --active for launch overrides or --toggle --frozen to show frozen.",
    [WayscriberCaption.SessionFile] = "--session-file: first use --import-wayscriber, then open the imported session with --session.",
    [WayscriberCaption.Missing] = "Missing",
    [WayscriberCaption.MissingSummary] = "Missing: {0} catalogue entries point at files that no longer exist.",
    [WayscriberCaption.Settings] = "Settings",
    [WayscriberCaption.Keybindings] = "Keybindings",
    [WayscriberCaption.Sessions] = "Sessions",
    [WayscriberCaption.ShapeCount] = "{0} shapes",
    [WayscriberCaption.TranslatedColor] = "Translated colour name: {0}",
    [WayscriberCaption.FileAccess] = "Cannot access this file or directory. Check permissions and file type.",
    [WayscriberCaption.InvalidData] = "Unsupported, malformed or out-of-range source data.",
    [WayscriberCaption.ShutdownUnconfirmed] = "Wayscriber shutdown could not be confirmed."
} );
