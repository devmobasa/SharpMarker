using System.Globalization;

namespace SharpMarker.Configurator;

/// <summary>The search's sidebar of scopes and the way back from an opened result.</summary>
public abstract partial class SettingsSearchText
{
    /// <summary>The first scope in the search sidebar, which shows every result.</summary>
    public abstract string AllResults { get; }

    /// <summary>The accessible name of the search sidebar's list of scopes.</summary>
    public abstract string Scopes { get; }

    /// <summary>The button above an opened result's page.</summary>
    public abstract string BackToResults { get; }

    /// <summary>The Back button's tooltip, which names the keys.</summary>
    public abstract string BackHelp { get; }

    /// <summary>The accessible name of a scope: its title and how many results it holds.</summary>
    public abstract string ScopeName( string title, int count );

    /// <summary>The results' summary while a scope limits them, such as "Drawing · 3 results".</summary>
    public abstract string ScopeSummary( string title, int count );
}

public sealed partial class EnglishSettingsSearchText : SettingsSearchText
{
    private readonly string _oneScopeName;

    private readonly string _manyScopeName;

    private readonly string _oneScopeSummary;

    private readonly string _manyScopeSummary;

    public override string AllResults { get; }

    public override string Scopes { get; }

    public override string BackToResults { get; }

    public override string BackHelp { get; }

    public override string ScopeName( string title, int count ) =>
        string.Format( CultureInfo.InvariantCulture, count == 1 ? _oneScopeName : _manyScopeName, title, count );

    public override string ScopeSummary( string title, int count ) =>
        string.Format( CultureInfo.InvariantCulture, count == 1 ? _oneScopeSummary : _manyScopeSummary, title, count );
}
