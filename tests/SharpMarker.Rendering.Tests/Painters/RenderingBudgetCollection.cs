namespace SharpMarker.Rendering.Tests;

// Frame budgets share the runner's CPU and memory bandwidth; never time them concurrently.
[CollectionDefinition( "Rendering frame budgets", DisableParallelization = true )]
public sealed class RenderingBudgetCollection;
