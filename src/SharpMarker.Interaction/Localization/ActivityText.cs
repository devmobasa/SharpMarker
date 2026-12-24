using System.Collections.Frozen;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Localization;

/// <summary>Activity labels shared by the panel, status segment and tray's live row.</summary>
public abstract class ActivityText
{
    private readonly FrozenDictionary<OperationSlot, string> _names;

    private readonly FrozenDictionary<ActivityState, string> _states;

    private readonly FrozenDictionary<PdfScope, string> _pdfs;

    /// <param name="transform">The language's construction-time transform, applied once to each name.</param>
    /// <param name="names">The language's name for each <see cref="OperationSlot"/>.</param>
    /// <param name="states">The language's name for each <see cref="ActivityState"/>.</param>
    /// <param name="pdfs">The language's name for a PDF export of each <see cref="PdfScope"/>.</param>
    protected ActivityText( Func<string, string>? transform, IReadOnlyDictionary<OperationSlot, string> names,
        IReadOnlyDictionary<ActivityState, string> states, IReadOnlyDictionary<PdfScope, string> pdfs )
    {
        _names = TextTables.Translate( names, transform );
        _states = TextTables.Translate( states, transform );
        _pdfs = TextTables.Translate( pdfs, transform );
    }

    public abstract string Title { get; }

    public abstract string Empty { get; }

    public abstract string Now { get; }

    public abstract string NeedsVisibleChrome { get; }

    public abstract string Retry { get; }

    public string Name( OperationSlot slot ) => _names[slot];

    public string State( ActivityState state ) => _states[state];

    public abstract string Minutes( int minutes );

    public abstract string Progress( int done, int total );

    public abstract string Segment( int running, int unread );

    public string Pdf( PdfScope scope ) => _pdfs[scope];

    public abstract string Svg( bool wholeBoard );

    public abstract string Screenshot( string area );
}
