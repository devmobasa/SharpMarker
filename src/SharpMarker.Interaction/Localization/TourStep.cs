using System.Collections.Immutable;

namespace SharpMarker.Interaction.Localization;

/// <summary>A goal of the first-run tour, met by doing it whichever way: by key, toolbar, menu or palette.</summary>
public enum TourGoal
{
    Draw, Undo, Color, Size, Menu, Palette, Help, Hide
}

/// <summary>One thing a step asks for, and the command whose key it shows beside it.</summary>
internal sealed record TourTask( TourGoal Goal, string Label, string? Command = null );

/// <summary>A step of the tour: its title and the tasks that finish it.</summary>
internal sealed record TourStep( string Title, ImmutableArray<TourTask> Tasks, bool RequiresAnswer = false );

/// <summary>The tour's steps, in order: the key list each language names the step titles and texts by.</summary>
public enum TourStepId
{
    DrawAndUndo, ColourAndSize, Menus, FindAnything, HideAndComeBack
}
