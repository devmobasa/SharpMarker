// Not beside its subject in Config: every case runs against the style library document too, which lives in Services, and Config's
// tests may not reference Services.
using SharpMarker.Config;
using Kind = SharpMarker.Config.DocumentStatusKind;

namespace SharpMarker.Services.Tests;

/// <summary>
/// The configuration and the style library are edited through the same document machine. This table pins what each step does from each
/// state, run against both documents: the step's result, the status, whether edits are left unsaved, the conflict flag, the broken-file
/// flag and whether the file changed. Both documents follow every cell.
/// </summary>
[Trait( "Category", "WindowsKnownFailure" )]
public sealed partial class SettingsDocumentMachineTests
{
    public enum Document
    {
        Configuration, Styles
    }

    /// <summary>Where the document starts. A valid file is on disk first; every state but Loading has loaded from the file.</summary>
    public enum State
    {
        /// <summary>Not loaded yet.</summary>
        Loading,

        /// <summary>Loaded, without edits.</summary>
        Clean,

        /// <summary>Loaded and edited.</summary>
        Edited,

        /// <summary>Edited, and a save found that another writer had replaced the file since the load.</summary>
        Conflicted,

        /// <summary>Loaded a file that is not JSON, then edited.</summary>
        Refused,

        /// <summary>Loaded a file of a newer schema, then edited.</summary>
        RefusedSchema,

        /// <summary>The load failed with an I/O error, so it took no version; the file reads again since. Then edited.</summary>
        Unread
    }

    public enum Step
    {
        Load, Update, Save, SaveOverwrite, SaveReplace, Reload, ReloadDiscard
    }

    /// <summary>What a step leaves: its result (Load and Update have none), the status and the flags; the error only of a failed save.</summary>
    public sealed record Outcome( bool? Result, Kind Status, bool Dirty = false, bool Conflict = false, bool Broken = false, bool Written = false,
        SettingsError? Error = null );

    /// <summary>The value the file holds before each case.</summary>
    private const int Seed = 8;

    /// <summary>The edit that brings a loaded document into the edited states.</summary>
    private const int StateEdit = 12;

    /// <summary>The edit the Update step makes.</summary>
    private const int StepEdit = 18;

    /// <summary>What another writer puts in the file to make the Conflicted state.</summary>
    private const int Outside = 24;

    private static readonly Dictionary<(State, Step), Outcome> Shared = new( )
    {
        // Loading: a save needs a load first; any reload loads.
        [(State.Loading, Step.Load)] = new( null, Kind.Loaded ),
        [(State.Loading, Step.Update)] = new( null, Kind.Unsaved, Dirty: true ),
        [(State.Loading, Step.Save)] = new( false, Kind.LoadRequired ),
        [(State.Loading, Step.SaveOverwrite)] = new( false, Kind.LoadRequired ),
        [(State.Loading, Step.SaveReplace)] = new( false, Kind.LoadRequired ),
        [(State.Loading, Step.Reload)] = new( true, Kind.Loaded ),
        [(State.Loading, Step.ReloadDiscard)] = new( true, Kind.Loaded ),

        // Clean: saving what the file holds leaves its text as it was.
        [(State.Clean, Step.Load)] = new( null, Kind.Loaded ),
        [(State.Clean, Step.Update)] = new( null, Kind.Unsaved, Dirty: true ),
        [(State.Clean, Step.Save)] = new( true, Kind.Saved ),
        [(State.Clean, Step.SaveOverwrite)] = new( true, Kind.Saved ),
        [(State.Clean, Step.SaveReplace)] = new( true, Kind.Saved ),
        [(State.Clean, Step.Reload)] = new( true, Kind.Loaded ),
        [(State.Clean, Step.ReloadDiscard)] = new( true, Kind.Loaded ),

        // Edited: a reload keeps the edits unless it discards them.
        [(State.Edited, Step.Load)] = new( null, Kind.ReloadBlocked, Dirty: true ),
        [(State.Edited, Step.Update)] = new( null, Kind.Unsaved, Dirty: true ),
        [(State.Edited, Step.Save)] = new( true, Kind.Saved, Written: true ),
        [(State.Edited, Step.SaveOverwrite)] = new( true, Kind.Saved, Written: true ),
        [(State.Edited, Step.SaveReplace)] = new( true, Kind.Saved, Written: true ),
        [(State.Edited, Step.Reload)] = new( false, Kind.ReloadBlocked, Dirty: true ),
        [(State.Edited, Step.ReloadDiscard)] = new( true, Kind.Loaded ),

        // Conflicted: the flag stays through edits and refused reloads; only an overwriting save or a discard clears it.
        [(State.Conflicted, Step.Load)] = new( null, Kind.ReloadBlocked, Dirty: true, Conflict: true ),
        [(State.Conflicted, Step.Update)] = new( null, Kind.Unsaved, Dirty: true, Conflict: true ),
        [(State.Conflicted, Step.Save)] = new( false, Kind.SaveFailed, Dirty: true, Conflict: true, Error: SettingsError.Conflict ),
        [(State.Conflicted, Step.SaveOverwrite)] = new( true, Kind.Saved, Written: true ),
        [(State.Conflicted, Step.SaveReplace)] = new( false, Kind.SaveFailed, Dirty: true, Conflict: true, Error: SettingsError.Conflict ),
        [(State.Conflicted, Step.Reload)] = new( false, Kind.ReloadBlocked, Dirty: true, Conflict: true ),
        [(State.Conflicted, Step.ReloadDiscard)] = new( true, Kind.Loaded ),

        // Refused: only an explicit replacement saves over a file that is not JSON, even when overwriting.
        [(State.Refused, Step.Load)] = new( null, Kind.ReloadBlocked, Dirty: true, Broken: true ),
        [(State.Refused, Step.Update)] = new( null, Kind.Unsaved, Dirty: true, Broken: true ),
        [(State.Refused, Step.Save)] = new( false, Kind.WriteBlocked, Dirty: true, Broken: true ),
        [(State.Refused, Step.SaveOverwrite)] = new( false, Kind.WriteBlocked, Dirty: true, Broken: true ),
        [(State.Refused, Step.SaveReplace)] = new( true, Kind.Saved, Written: true ),
        [(State.Refused, Step.Reload)] = new( false, Kind.ReloadBlocked, Dirty: true, Broken: true ),
        [(State.Refused, Step.ReloadDiscard)] = new( true, Kind.ReadFailed, Broken: true ),

        // RefusedSchema: nothing saves over a newer schema, and it is not offered as a broken file.
        [(State.RefusedSchema, Step.Load)] = new( null, Kind.ReloadBlocked, Dirty: true ),
        [(State.RefusedSchema, Step.Update)] = new( null, Kind.Unsaved, Dirty: true ),
        [(State.RefusedSchema, Step.Save)] = new( false, Kind.UnsupportedSchema, Dirty: true ),
        [(State.RefusedSchema, Step.SaveOverwrite)] = new( false, Kind.UnsupportedSchema, Dirty: true ),
        [(State.RefusedSchema, Step.SaveReplace)] = new( false, Kind.UnsupportedSchema, Dirty: true ),
        [(State.RefusedSchema, Step.Reload)] = new( false, Kind.ReloadBlocked, Dirty: true ),
        [(State.RefusedSchema, Step.ReloadDiscard)] = new( true, Kind.UnsupportedSchema ),

        // Unread: a file that could not be read is a broken file until a load reads it. Not even a replacement saves over it, as the
        // document never learned which version of the file it would replace.
        [(State.Unread, Step.Load)] = new( null, Kind.ReloadBlocked, Dirty: true, Broken: true ),
        [(State.Unread, Step.Update)] = new( null, Kind.Unsaved, Dirty: true, Broken: true ),
        [(State.Unread, Step.Save)] = new( false, Kind.WriteBlocked, Dirty: true, Broken: true ),
        [(State.Unread, Step.SaveOverwrite)] = new( false, Kind.WriteBlocked, Dirty: true, Broken: true ),
        [(State.Unread, Step.SaveReplace)] = new( false, Kind.SaveFailed, Dirty: true, Broken: true, Error: SettingsError.Io ),
        [(State.Unread, Step.Reload)] = new( false, Kind.ReloadBlocked, Dirty: true, Broken: true ),
        [(State.Unread, Step.ReloadDiscard)] = new( true, Kind.Loaded )
    };

    public static TheoryData<Document, State, Step> Cases
    {
        get
        {
            var cases = new TheoryData<Document, State, Step>( );
            foreach ( var document in Enum.GetValues<Document>( ) )
            {
                foreach ( var state in Enum.GetValues<State>( ) )
                {
                    foreach ( var step in Enum.GetValues<Step>( ) )
                    {
                        cases.Add( document, state, step );
                    }
                }
            }

            return cases;
        }
    }

    [Theory]
    [MemberData( nameof( Cases ) )]
    public async Task EachStepFromEachStateDoesWhatTheTableSays( Document document, State state, Step step )
    {
        using var probe = DocumentProbe.Create( document );
        await EnterAsync( probe, state );
        var before = probe.FileBytes( );

        var result = await TakeAsync( probe, step );

        Assert.Equal( Shared[(state, step)], Observe( probe, result, before ) );
    }

    /// <summary>
    /// A reload asked for while a save is being written is decided in its turn, after the save. The save leaves nothing unsaved, so the
    /// reload takes the file instead of being refused for the edits the save was writing.
    /// </summary>
    [Theory]
    [InlineData( Document.Configuration )]
    [InlineData( Document.Styles )]
    public async Task AReloadAskedForDuringASaveTakesTheFileTheSaveWrote( Document document )
    {
        using var probe = DocumentProbe.Create( document );
        await EnterAsync( probe, State.Edited );
        probe.HoldWrites( fail: false );

        var saving = probe.SaveAsync( overwrite: false, replaceBrokenFile: false );
        Assert.True( probe.WaitForWrite( ) );
        var reloading = probe.ReloadAsync( discard: false );
        probe.ReleaseWrites( );

        Assert.True( await saving );
        Assert.True( await reloading );
        Assert.Equal( Kind.Loaded, probe.Status.Kind );
        Assert.False( probe.Dirty );
    }

    /// <summary>A reload asked for while a save is being written that then fails is refused in its turn, for the edits the save kept.</summary>
    [Theory]
    [InlineData( Document.Configuration )]
    [InlineData( Document.Styles )]
    public async Task AReloadAskedForDuringASaveThatFailsIsRefusedAfterIt( Document document )
    {
        using var probe = DocumentProbe.Create( document );
        await EnterAsync( probe, State.Edited );
        probe.HoldWrites( fail: true );

        var saving = probe.SaveAsync( overwrite: false, replaceBrokenFile: false );
        Assert.True( probe.WaitForWrite( ) );
        var reloading = probe.ReloadAsync( discard: false );
        probe.ReleaseWrites( );

        Assert.False( await saving );
        Assert.False( await reloading );
        Assert.Equal( Kind.ReloadBlocked, probe.Status.Kind );
        Assert.True( probe.Dirty );
    }

    /// <summary>
    /// A step that faults fails alone: the reload asked for after it runs in its turn and takes the file. Each step once took the outcome of
    /// the one before, so one fault failed every later load, reload and save with the same exception.
    /// </summary>
    [Theory]
    [InlineData( Document.Configuration )]
    [InlineData( Document.Styles )]
    public async Task AFaultedStepDoesNotFailTheStepsAfterIt( Document document )
    {
        using var probe = DocumentProbe.Create( document );
        await EnterAsync( probe, State.Clean );
        probe.FaultNextRead( new NotSupportedException( "The test faults this read." ) );

        var faulted = probe.ReloadAsync( discard: true );
        var reloading = probe.ReloadAsync( discard: true );

        await Assert.ThrowsAsync<NotSupportedException>( ( ) => faulted );
        Assert.True( await reloading );
        Assert.Equal( Kind.Loaded, probe.Status.Kind );
    }

    private static Outcome Observe( DocumentProbe probe, bool? result, byte[] before )
    {
        var status = probe.Status;
        var written = !before
            .AsSpan( )
            .SequenceEqual( probe.FileBytes( ) );

        var error = status.Kind == Kind.SaveFailed ? status.Error : null;

        return new( result, status.Kind, probe.Dirty, probe.SaveConflict, probe.BrokenFile, written, error );
    }

    /// <summary>Brings a new document into <paramref name="state"/>, checking on the way that each load and save did what the state needs.</summary>
    private static async Task EnterAsync( DocumentProbe probe, State state )
    {
        probe.WriteFromOutside( Seed );
        if ( state == State.Refused )
        {
            probe.WriteText( probe.Broken );
        }

        if ( state == State.RefusedSchema )
        {
            probe.WriteText( probe.NewerSchema );
        }

        if ( state == State.Loading )
        {
            return;
        }

        probe.FailReads = state == State.Unread;
        await probe.LoadAsync( );
        probe.FailReads = false;
        Assert.Equal( LoadedKind( state ), probe.Status.Kind );
        if ( state == State.Clean )
        {
            return;
        }

        if ( state == State.Conflicted )
        {
            probe.WriteFromOutside( Outside );
        }

        probe.Edit( StateEdit );
        if ( state == State.Conflicted )
        {
            Assert.False( await probe.SaveAsync( overwrite: false, replaceBrokenFile: false ) );
            Assert.True( probe.SaveConflict );
        }
    }

    private static Kind LoadedKind( State state ) => state switch
    {
        State.Refused or State.Unread => Kind.ReadFailed,
        State.RefusedSchema => Kind.UnsupportedSchema,
        _ => Kind.Loaded
    };

    private static async Task<bool?> TakeAsync( DocumentProbe probe, Step step )
    {
        switch ( step )
        {
            case Step.Load:
                await probe.LoadAsync( );

                return null;
            case Step.Update:
                probe.Edit( StepEdit );

                return null;
            case Step.Save:
                return await probe.SaveAsync( overwrite: false, replaceBrokenFile: false );
            case Step.SaveOverwrite:
                return await probe.SaveAsync( overwrite: true, replaceBrokenFile: false );
            case Step.SaveReplace:
                return await probe.SaveAsync( overwrite: false, replaceBrokenFile: true );
            case Step.Reload:
                return await probe.ReloadAsync( discard: false );
            case Step.ReloadDiscard:
                return await probe.ReloadAsync( discard: true );
            default:
                throw new ArgumentOutOfRangeException( nameof( step ) );
        }
    }
}
