using System.Collections.Immutable;

namespace SharpMarker.Config;

/// <summary>
/// Which monitors the overlay covers while <see cref="PresentationConfig.UseSeveralMonitors"/> is on, and whether the toolbar stays on one
/// of them. With IncludeNew off, the first showing with the switch on and no roles gives every connected monitor a role. Settings can
/// also assign roles from its live list, or remove them. Where a canvas sits is the session's own.
/// </summary>
public sealed record MonitorsConfig
{
    /// <summary>Unknown outputs join the shared canvas only while connected, without acquiring a saved role.</summary>
    public bool IncludeNew { get; init; }

    /// <summary>
    /// The monitors taking part, each found by its rule. A monitor without a role joins only when IncludeNew is on.
    /// </summary>
    public ImmutableArray<MonitorRole> Roles { get; init; } = [];

    /// <summary>
    /// The role whose monitor keeps the toolbar and keyboard: each showing starts there and they no longer follow the pointer. Empty, the
    /// default, they follow it; a role not connected leaves them following until it is.
    /// </summary>
    public string? Toolbar { get; init; }

    /// <summary>
    /// Roles without a name or a rule are dropped, and so is every later role with a name already taken; a blank toolbar role is none.
    /// </summary>
    public MonitorsConfig Normalize( )
    {
        var names = new HashSet<string>( StringComparer.Ordinal );
        var roles = ImmutableArray.CreateBuilder<MonitorRole>( );
        foreach ( var role in Roles.IsDefault ? [] : Roles )
        {
            if ( role is { HasRule: true, Name.Length: > 0 } && names.Add( role.Name ) )
            {
                roles.Add( role );
            }
        }

        var toolbar = string.IsNullOrWhiteSpace( Toolbar ) ? null : Toolbar.Trim( );

        return this with { Roles = ConfigValues.Kept( Roles, roles.ToImmutable( ) ), Toolbar = toolbar };
    }

    /// <summary>Equal when the toolbar role and the roles, in order, are equal: the roles compare as a list, not as one array instance.</summary>
    public bool Equals( MonitorsConfig? other ) =>
        other is not null && IncludeNew == other.IncludeNew && Toolbar == other.Toolbar && ConfigValues.SameItems( Roles, other.Roles );

    public override int GetHashCode( )
    {
        var hash = new HashCode( );
        hash.Add( IncludeNew );
        hash.Add( Toolbar );
        ConfigValues.AddItems( ref hash, Roles );

        return hash.ToHashCode( );
    }

    /// <summary>The settings without one role; the toolbar no longer stays on it.</summary>
    public MonitorsConfig Without( string role ) => this with
    {
        Roles = [.. Roles.Where( candidate => candidate.Name != role )],
        Toolbar = Toolbar == role ? null : Toolbar
    };
}

/// <summary>
/// A monitor taking part: a name of its own, such as <c>left</c>, and the output it is, by connector name such as <c>DP-1</c>, or by make
/// and model, which survive docking that renames connectors.
/// </summary>
public sealed record MonitorRole
{
    public string Name { get; init; } = "";

    public string? Output { get; init; }

    public string? Make { get; init; }

    public string? Model { get; init; }

    /// <summary>The role says which output it is: a connector name, or both a make and a model.</summary>
    internal bool HasRule => !string.IsNullOrEmpty( Output ) || !string.IsNullOrEmpty( Make ) && !string.IsNullOrEmpty( Model );

    /// <summary>
    /// Whether the role names the output called <paramref name="output"/> with <paramref name="make"/> and <paramref name="model"/>: a
    /// connector name matches exactly; otherwise both the make and the model must. The overlay and Settings ask the same rule.
    /// </summary>
    public bool Matches( string? output, string? make, string? model )
    {
        if ( !string.IsNullOrEmpty( Output ) )
        {
            return Output == output;
        }

        return !string.IsNullOrEmpty( Make ) && Make == make && Model == model;
    }
}

/// <summary>Authored monitor keys used by schema-based Settings metadata.</summary>
public static class MonitorSettingNames
{
    public const string IncludeNew = "includeNew";
}
