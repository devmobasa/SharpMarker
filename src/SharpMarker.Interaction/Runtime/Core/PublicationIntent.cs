namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>New content needs admission once; started content, edits and history bypass the page limit at publication.</summary>
public enum PublicationIntent
{
    Edit,
    NewContent,
    AdmittedContent
}
