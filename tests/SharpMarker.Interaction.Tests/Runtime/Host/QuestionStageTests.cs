using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Interaction.Tests;

public sealed class QuestionStageTests
{
    [Fact]
    public void EachEventLeadsFromEachStateWhereTheTableSays( )
    {
        var region = new Rect2( 1, 2, 30, 40 );
        var answer = new QuestionResult.Cancel( );
        var selecting = new QuestionStage.Selecting( );
        var marking = new QuestionStage.Marking( null );
        var cropped = new QuestionStage.Marking( region );
        var ended = new QuestionStage.Finished( answer );

        Assert.Equal( selecting, QuestionStage.Begin( QuestionTarget.Window ) );
        Assert.Equal( marking, QuestionStage.Begin( QuestionTarget.Screen ) );
        var changes = new QuestionEvent[] { new QuestionEvent.Picked( region ), new QuestionEvent.Ended( answer ) };
        var rows = new (QuestionStage Before, QuestionStage[] After)[]
        {
            (selecting, [cropped, ended]),
            (marking, [marking, ended]),
            (ended, [ended, ended])
        };

        foreach ( var (before, expected) in rows )
        {
            for ( var index = 0; index < changes.Length; index++ )
            {
                Assert.Equal( expected[index], QuestionStage.After( before, changes[index] ) );
            }
        }
    }
}
