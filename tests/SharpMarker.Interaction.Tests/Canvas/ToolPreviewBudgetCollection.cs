namespace SharpMarker.Interaction.Tests;

// Like the rendering budgets, the preview's allocation probe runs without parallel test contention.
[CollectionDefinition( DisableParallelization = true )]
public sealed class ToolPreviewBudgetCollection;
