using System.Collections.Frozen;
using System.Globalization;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

public abstract class RenderProfilesText
{
    public abstract string Edit { get; }

    public abstract string BuiltIn { get; }

    public abstract string Duplicate { get; }

    public abstract string Undo { get; }

    public abstract string DeleteQuestion { get; }

    public abstract string ResetOverrides { get; }

    public abstract string Modified { get; }

    public abstract string CopyName( string name );

    public abstract string AddProfile { get; }

    public abstract string Name { get; }

    public abstract string Id { get; }

    public abstract string AddMapping { get; }

    public abstract string RemoveProfile { get; }

    public abstract string FromRgb { get; }

    public abstract string ToRgb { get; }

    public abstract string RemoveMapping { get; }

    public abstract IReadOnlyDictionary<string, string> BuiltIns { get; }

    public abstract IReadOnlyDictionary<RenderProfileExport, string> ExportChoices { get; }

    public abstract IReadOnlyDictionary<RenderProfileProblem, string> Problems { get; }

}

public sealed class EnglishRenderProfilesText : RenderProfilesText
{
    private readonly string _copyName;

    public EnglishRenderProfilesText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        Edit = transform( "Edit" );
        BuiltIn = transform( "Built-in profiles stay available. Duplicate makes a copy that you can edit." );
        Duplicate = transform( "Duplicate" );
        Undo = transform( "Undo" );
        DeleteQuestion = transform( "Delete this profile?" );
        ResetOverrides = transform( "Reset overrides" );
        Modified = transform( "Modified" );
        _copyName = transform( "{0} copy" );
        AddProfile = transform( "Add profile" );
        Name = transform( "Name" );
        Id = transform( "ID" );
        AddMapping = transform( "Add mapping" );
        RemoveProfile = transform( "Remove profile" );
        FromRgb = transform( "From RGB" );
        ToRgb = transform( "To RGB" );
        RemoveMapping = transform( "Remove mapping" );
        BuiltIns = BuiltInCaptions.ToFrozenDictionary( pair => pair.Key, pair => transform( pair.Value ), StringComparer.Ordinal );
        ExportChoices = ExportCaptions.ToFrozenDictionary( pair => pair.Key, pair => transform( pair.Value ) );
        Problems = ProblemCaptions.ToFrozenDictionary( pair => pair.Key, pair => transform( pair.Value ) );
    }

    public override string AddProfile { get; }

    public override string Edit { get; }

    public override string BuiltIn { get; }

    public override string Duplicate { get; }

    public override string Undo { get; }

    public override string DeleteQuestion { get; }

    public override string ResetOverrides { get; }

    public override string Modified { get; }

    public override string CopyName( string name ) => string.Format( CultureInfo.InvariantCulture, _copyName, name );

    public override string Name { get; }

    public override string Id { get; }

    public override string AddMapping { get; }

    public override string RemoveProfile { get; }

    public override string FromRgb { get; }

    public override string ToRgb { get; }

    public override string RemoveMapping { get; }

    public override IReadOnlyDictionary<string, string> BuiltIns { get; }

    public override IReadOnlyDictionary<RenderProfileExport, string> ExportChoices { get; }

    public override IReadOnlyDictionary<RenderProfileProblem, string> Problems { get; }


    private static readonly IReadOnlyDictionary<string, string> BuiltInCaptions = new Dictionary<string, string>( StringComparer.Ordinal )
    {
        [RenderProfileNames.Normal] = "Normal",
        [RenderProfileNames.Print] = "Print",
        [RenderProfileNames.HighContrast] = "High contrast"
    };

    private static readonly IReadOnlyDictionary<RenderProfileExport, string> ExportCaptions = new Dictionary<RenderProfileExport, string>
    {
        [RenderProfileExport.Off] = "Off",
        [RenderProfileExport.Active] = "Active",
        [RenderProfileExport.Profile] = "Profile"
    };

    private static readonly IReadOnlyDictionary<RenderProfileProblem, string> ProblemCaptions = new Dictionary<RenderProfileProblem, string>
    {
        [RenderProfileProblem.InvalidId] = "Choose a nonempty ID other than normal, print or high-contrast",
        [RenderProfileProblem.InvalidMapping] = "Mappings need exact RGB colours, such as #FF0000",
        [RenderProfileProblem.DuplicateId] = "Another profile has this ID"
    };
}
