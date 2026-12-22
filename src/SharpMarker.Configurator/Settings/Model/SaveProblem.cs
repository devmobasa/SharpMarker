namespace SharpMarker.Configurator.Model;

/// <summary>Something the save bar lists because it stops a save or because the settings file holds it unused, and where Settings shows it.</summary>
/// <param name="Text">What is wrong, in the words of the page that shows it.</param>
/// <param name="Section">The section whose page has it.</param>
/// <param name="Key">What the page's <c>Reveal</c> takes to bring it into view.</param>
/// <param name="StopsSave">Whether nothing can be saved until it is solved.</param>
internal sealed record SaveProblem( string Text, string Section, string Key, bool StopsSave = true );
