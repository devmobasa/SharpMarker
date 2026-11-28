using System.Collections.Immutable;
using System.Globalization;

namespace SharpMarker.Configurator;

public abstract partial class SettingsSearchText
{
    public abstract string Unbound { get; }

    public abstract string TemplateCaption { get; }

    public abstract string Chords( ImmutableArray<string> chords );

    public abstract string TemplateDescription( string id );

    public abstract string CommandDescription( string category, string chords );

    public abstract string ChangedCommandDescription( string category, string chords, string defaults );
}

public sealed partial class EnglishSettingsSearchText : SettingsSearchText
{
    private readonly string _chordSeparator;

    private readonly string _templateDescription;

    private readonly string _commandDescription;

    private readonly string _changedCommandDescription;

    public override string Unbound { get; }

    public override string TemplateCaption { get; }

    public override string Chords( ImmutableArray<string> chords ) => chords.IsDefaultOrEmpty ? Unbound : string.Join( _chordSeparator, chords );

    public override string TemplateDescription( string id ) => string.Format( CultureInfo.InvariantCulture, _templateDescription, id );

    public override string CommandDescription( string category, string chords ) =>
        string.Format( CultureInfo.InvariantCulture, _commandDescription, category, chords );

    public override string ChangedCommandDescription( string category, string chords, string defaults ) =>
        string.Format( CultureInfo.InvariantCulture, _changedCommandDescription, category, chords, defaults );
}
