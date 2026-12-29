# Independent tooling reference fixtures

Expected values were produced by the Python implementations at source `55698b0`
before their callers were migrated. Tests compare every field, with exact counts,
pass/fail and eligibility, and at most `1e-9` numeric difference.

- `python-release-manifest.json`: Python-written release inventory with Unicode
  filenames and an empty directory. The C# recorder must reproduce its bytes once
  the test gives the release marker and the overlay the names they have since
  the app took Wayscriber's (`.wayscriber-release`, `wayscriber`); the fixture keeps
  its original pre-rename manifest keys for byte-level compatibility, and the same applies to the nested one.
- `python-release-nested-manifest.json`: Python-written inventory of nested
  folders beside `x-…`, `x.…`, `x …` and `x0` siblings. Python sorts pathlib
  components, so `x/…` precedes those siblings in both arrays. It was produced
  once with `release_bundle.py` from `55698b0` on a temporary tree.
- `toolbar.trace` and `toolbar-expected.json`: a trimmed 0.15-second toolbar
  recording from the accepted physical campaign at `103c905`, 10k shapes,
  fractional 3840×2160. Only protocol and numeric diagnostic lines are retained.
- `attribution-*.trace` and `attribution-expected.json`: a 0.15-second slice from
  the final tmpfs G-2 campaign, with 50 ms of preceding/following owner phases.
  It includes compositor sends, client receives and owner-loop timing; the
  expected receipt is complete and has 12 changed inputs.
- `phase5-runs.json`: the final five-run G-1 sweep's Wayscriber runs, reduced to
  gate inputs. `phase5-expected.json` keeps Python's value for every field the
  gate still reports; the older app's runs and the comparison with them are gone.
- `memory-samples.json`: 100 post-sharp samples from the final G-1 memory sweep,
  reduced to barrier, managed bytes and smaps-rollup data.
- `gestures.json`: Python's whole-pixel positions and preparation commands at
  six steps for every pointer gesture.

There are no screenshots, desktop contents or private filesystem paths here.

`mapping-startup.trace` is a trimmed owned-compositor startup at the same
application revision. It proves the real ordering where the frame request precedes
ack_configure. It contains no owner desktop or screenshot data.
