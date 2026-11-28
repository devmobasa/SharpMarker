namespace SharpMarker.Configurator.Tests;

/// <summary>Where each event leads the save bar's lifecycle from each of its states; nothing else changes it.</summary>
public sealed class SaveSessionTransitionTests
{
    private const string Focus = "drawing_fontSize";

    private static readonly SaveRequest Plain = new( );

    private static readonly SaveRequest AndClose = new( Close: true );

    private static readonly SaveRequest Next = new( SaveScope.Styles, Overwrite: true );

    [Fact]
    public void EachEventLeadsFromEachStateWhereTheTableSays( )
    {
        SaveSession editing = new SaveSession.Editing( );
        SaveSession asking = new SaveSession.AskingToClose( );
        SaveSession saving = Saving( Plain, asked: false, closeAfter: false );
        SaveSession savingAsked = Saving( Plain, asked: true, closeAfter: false );
        SaveSession savingToClose = Saving( AndClose, asked: false, closeAfter: false );
        SaveSession closeAsked = Saving( Plain, asked: true, closeAfter: true );
        SaveSession reading = new SaveSession.Reading( FromClosePrompt: false );
        SaveSession readingAsked = new SaveSession.Reading( FromClosePrompt: true );
        SaveSession closing = new SaveSession.Closing( );
        SaveSessionEvent[] events =
        [
            new SaveSessionEvent.SaveStarted( Next, null ),
            new SaveSessionEvent.SaveFinished( Complete: true, Dirty: false ),
            new SaveSessionEvent.SaveFinished( Complete: false, Dirty: true ),
            new SaveSessionEvent.SaveFinished( Complete: false, Dirty: false ),
            new SaveSessionEvent.ReadStarted( ),
            new SaveSessionEvent.ReadFinished( ),
            new SaveSessionEvent.CloseAsked( Dirty: true ),
            new SaveSessionEvent.CloseAsked( Dirty: false ),
            new SaveSessionEvent.KeepEditing( ),
            new SaveSessionEvent.CloseWithoutSaving( ),
            new SaveSessionEvent.NothingUnsaved( )
        ];

        // Each row lists the state each event above leads to, in the same order: a save or a read starts only while editing or asking, a
        // close asked for while saving waits for the save and closes once it completes, a read ends where it started, and closing without
        // saving waits for a save or a read that runs.
        (SaveSession From, SaveSession[] To)[] table =
        [
            (editing, [Started( asked: false ), editing, editing, editing, reading, editing, asking, editing, editing, closing, editing]),
            (asking, [Started( asked: true ), asking, asking, asking, readingAsked, asking, asking, asking, editing, closing, editing]),
            (saving, [saving, editing, editing, editing, saving, saving, closeAsked, Saving( Plain, asked: false, closeAfter: true ), saving, saving,
                saving]),
            (savingAsked, [savingAsked, editing, asking, editing, savingAsked, savingAsked, closeAsked, closeAsked, saving, savingAsked,
                savingAsked]),
            (savingToClose, [savingToClose, closing, editing, editing, savingToClose, savingToClose, Saving( AndClose, asked: true, closeAfter: true ),
                Saving( AndClose, asked: false, closeAfter: true ), savingToClose, savingToClose, savingToClose]),
            (closeAsked, [closeAsked, closing, asking, editing, closeAsked, closeAsked, closeAsked, closeAsked, saving, closeAsked, closeAsked]),
            (reading, [reading, reading, reading, reading, reading, editing, readingAsked, reading, reading, reading, reading]),
            (readingAsked, [readingAsked, readingAsked, readingAsked, readingAsked, readingAsked, asking, readingAsked, readingAsked, reading,
                readingAsked, readingAsked]),
            (closing, [closing, closing, closing, closing, closing, closing, closing, closing, closing, closing, closing])
        ];

        foreach ( var (from, expected) in table )
        {
            Assert.Equal( events.Length, expected.Length );
            for ( var index = 0; index < events.Length; index++ )
            {
                var after = from.After( events[index] );
                Assert.True( Equals( expected[index], after ), $"{from} after {events[index]}: expected {expected[index]}, got {after}" );
            }
        }

        // While a save is written only its finish leaves Saving, so a finish always finds the save it ends.
        var savingStates = table
            .Select( row => row.From )
            .OfType<SaveSession.Saving>( );

        var others = events.Where( change => change is not SaveSessionEvent.SaveFinished );
        Assert.All( savingStates, from => Assert.All( others, change => Assert.IsType<SaveSession.Saving>( from.After( change ) ) ) );
    }

    private static SaveSession Started( bool asked ) => new SaveSession.Saving( Next, null, asked, CloseAfter: false );

    private static SaveSession Saving( SaveRequest request, bool asked, bool closeAfter ) => new SaveSession.Saving( request, Focus, asked, closeAfter );
}
