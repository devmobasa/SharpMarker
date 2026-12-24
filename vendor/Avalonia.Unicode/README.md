# Avalonia Unicode source for line breaking

Copied with trailing whitespace and UTF-8 BOM normalized; algorithms/data unchanged from Avalonia 12.1.1, commit `e33eaed9c106846b200680751022385d9cc5dc6f`,
`src/Avalonia.Base/Media/TextFormatting/Unicode/`, under the enclosed MIT license. Four dependencies retain their upstream RichTextKit Apache-2.0 notices; `Apache-2.0.txt` and `NOTICE` are also enclosed.
Only line breaking and its codepoint/table dependencies are included; no Avalonia UI dependency.
The generated Unicode tables retain their upstream source. Rendering uses it for UAX #14 line breaking, and `SharpMarker.AotChecks`
measures it. It moved here from the earlier `Avalonia.Unicode` prototype on 2026-11-05. The twelve types upstream declares public
are internal here, visible only to Rendering, Rendering's tests and `SharpMarker.AotChecks`, so Settings, which loads Rendering,
sees no second set of Avalonia Unicode types beside Avalonia.Base's own.

Source: <https://github.com/AvaloniaUI/Avalonia/tree/e33eaed9c106846b200680751022385d9cc5dc6f/src/Avalonia.Base/Media/TextFormatting/Unicode>.
