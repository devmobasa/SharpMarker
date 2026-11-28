# Scenario harness

`Scenario.Start(config).Press(...).Move(...).Release().Key(...).Advance(ms)` drives the production interaction owner and router with deterministic time and independent fixed text metrics. It records effects without executing services, and exposes the committed session, open surfaces and display-list text.

Interaction tests assert model outcomes and use Verify.XunitV3 for node identity, kind, rounded bounds and layer. Generated document ids are normalized by draw order for stable snapshots. No raster, system fonts, compositor or fake document is involved.
