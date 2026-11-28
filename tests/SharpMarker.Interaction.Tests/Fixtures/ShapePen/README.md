# Shape Pen reference strokes

MIT-licensed Wayscriber 0.9 `src/input/tool/live_shape/tests.rs`, commit
`a9e324b156f1b4f25e18561f85cdd6eb0a4185bd`; license in
[Wayscriber-MIT.txt](../../../../licenses/Wayscriber-MIT.txt).

A throwaway Rust runner executed all 17 original recognizer tests successfully.
The test helper additionally recorded every no-grid invocation: 519 verdicts,
146 deduplicated point lists, sensitivity 0–4. The two grid tests also passed
in the reference runner but are excluded from this fixture, as this version has
no grid paper. The C# tests consume only the recorded points and verdicts;
Rust and the reference checkout are not build or test dependencies.

The fixtures include clockwise/counterclockwise and every starting position,
triangles with overshoot, leaning rectangles, rounded rectangles, spirals,
retraces, drifting overlap and departing tails. Zero recognition is an explicit
Ink verdict. The port's exact-circle adjustment is a product choice and preserves
the Ellipse verdict.

Two independent product fixtures, a 400 px line bowed by 10 px and an
amplitude-12/wavelength-80 underline, are checked at each sensitivity from 0 to 4. There are now
529 verdicts and 148 point lists. These ten verdicts follow the F7 tolerance plus its chord-crossing rejection,
not output captured from the reference recognizer. Geometry tests separately
check triangle corners (including overshoot), levelled edges and the bounds of
all three quick-rectangle cases; an accepted kind alone is not sufficient.

The chord-crossing rule ignores distances below max(4 px, 1.5% of the chord) and
rejects three significant side changes. A single amplitude-30 S-curve over a
300 px chord is independently tested: ink at levels 0–2, line at 3–4. Additional
geometry checks port the right-triangle and dense staircase-triangle reference
contracts, requiring each fitted corner within 2 px of its intended corner.
