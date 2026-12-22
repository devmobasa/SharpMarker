using SharpMarker.Interaction.Notices;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Every condition kind says whether it is a problem, which its card marks: something that went wrong and needs fixing, rather than
/// something found that waits for a choice.
/// </summary>
public sealed class DecisionKindTests
{
    private static readonly Dictionary<DecisionKind, bool> Problems = new( )
    {
        [DecisionKind.UnfinishedRecording] = false,
        [DecisionKind.RecoveryCopies] = false,
        [DecisionKind.DamagedCopies] = true,
        [DecisionKind.Configuration] = true,
        [DecisionKind.SettingsWrite] = true,
        [DecisionKind.SessionSave] = true,
        [DecisionKind.SessionStorage] = true,
        [DecisionKind.SessionBackup] = true,
        [DecisionKind.SessionUnopened] = true,
        [DecisionKind.MissingImages] = true,
        [DecisionKind.ShapesOverLimit] = true,
        [DecisionKind.StyleLibrary] = true,
        [DecisionKind.InterfaceFont] = true,
        [DecisionKind.RestoredDrawings] = false,
        [DecisionKind.ScreenQuestion] = false
    };

    [Fact]
    public void EachKindIsAProblemOrAFindingAsTheTableSays( )
    {
        Assert.Equal( Enum.GetValues<DecisionKind>( ).Order( ), Problems.Keys.Order( ) );

        foreach ( var (kind, problem) in Problems )
        {
            Assert.True( problem == kind.IsProblem( ), kind.ToString( ) );
        }
    }
}
