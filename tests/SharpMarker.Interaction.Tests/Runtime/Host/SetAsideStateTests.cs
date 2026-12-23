using System.Reflection;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// A screen question and the tour's practice board each set the user's drawing aside for a while. The table names every piece of changeable
/// state and says what it is once they end, and each row that holds editing state is run through both. A new property of
/// <see cref="AppState"/> with a setter fails here until the table names it. State that only a method changes, such as
/// <see cref="AppState.RecordingStage"/>, and state kept outside <see cref="AppState"/> is not found that way: add its row by hand.
/// The recent pages have tests of their own in <see cref="PaletteRecentsTests"/>.
/// </summary>
public sealed partial class SetAsideStateTests
{
    private static readonly Size2 Screen = new( 1000, 700 );

    private static readonly AssetId Desktop = new( new string( 'd', 64 ) );

    public enum SetAsideBy
    {
        Question, PracticeBoard
    }

    private enum Answer
    {
        /// <summary>The value from before.</summary>
        GivenBack,

        /// <summary>The value that was set meanwhile.</summary>
        Stays,

        /// <summary>The value the overlay starts with.</summary>
        Reset,

        /// <summary>No editing state; the row says why.</summary>
        NotEditing
    }

    private enum Place
    {
        /// <summary>A property of <see cref="AppState"/> with a setter, which reflection finds.</summary>
        Setter,

        /// <summary>A property of <see cref="AppState"/> without a setter, whose value a method changes.</summary>
        Method,

        /// <summary>State kept outside <see cref="AppState"/>.</summary>
        Elsewhere
    }

    public static TheoryData<string, SetAsideBy, bool> Cases
    {
        get
        {
            var cases = new TheoryData<string, SetAsideBy, bool>( );
            foreach ( var row in Table.Where( static row => row.IsEditing ) )
            {
                AddCases( cases, row, SetAsideBy.Question );
                AddCases( cases, row, SetAsideBy.PracticeBoard );
            }

            return cases;
        }
    }

    private static void AddCases( TheoryData<string, SetAsideBy, bool> cases, Row row, SetAsideBy by )
    {
        foreach ( var secondValueFirst in ( bool[] ) [false, true] )
        {
            if ( row.CanRun( by, secondValueFirst ) )
            {
                cases.Add( row.Name, by, secondValueFirst );
            }
        }
    }

    [Fact]
    public void TheTableNamesEveryPropertyOfTheStateWithASetter( )
    {
        var settable = typeof( AppState )
            .GetProperties( BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic )
            .Where( static property => property.SetMethod is not null )
            .Select( static property => property.Name )
            .ToHashSet( StringComparer.Ordinal );

        var named = Table
            .Where( static row => row.Place == Place.Setter )
            .Select( static row => row.Name )
            .ToHashSet( StringComparer.Ordinal );

        var missing = Without( settable, named );
        var extra = Without( named, settable );

        Assert.True( missing.Length == 0, $"The table in SetAsideStateTests does not name these properties of AppState that have a setter - {missing}. " +
            "Decide what each is after a screen question and after the tour's practice board, and add a row that says so." );

        Assert.True( extra.Length == 0, $"The table in SetAsideStateTests names these, which are no properties of AppState with a setter - {extra}. " +
            "Remove each row, or change its place to where the state is kept now." );
    }

    [Fact]
    public void EveryRowHasANameOfItsOwnAndTheReasonsItNeeds( )
    {
        var names = Table
            .Select( static row => row.Name )
            .ToArray( );

        var unexplained = Table
            .Where( static row => row.NeedsReason && string.IsNullOrWhiteSpace( row.Reason ) )
            .Select( static row => row.Name );

        Assert.Equal( names.Distinct( StringComparer.Ordinal ), names );
        Assert.Empty( unexplained );
    }

    private static string Without( IEnumerable<string> names, HashSet<string> others )
    {
        var rest = names
            .Where( name => !others.Contains( name ) )
            .Order( StringComparer.Ordinal );

        return string.Join( ", ", rest );
    }

    /// <summary>
    /// Each row runs in both orders of its two values. One of them may be the starting value, and only the two orders together tell a value
    /// that stays or comes back from one that is reset.
    /// </summary>
    [Theory]
    [MemberData( nameof( Cases ) )]
    public void EachValueIsWhatTheTableSaysAfterwards( string name, SetAsideBy by, bool secondValueFirst )
    {
        var row = Table.Single( row => row.Name == name );
        var (setBefore, setMeanwhile) = secondValueFirst ? (row.Second, row.First) : (row.First, row.Second);
        var s = Start( );
        var start = row.Read( s );

        setBefore( s );
        var before = row.Read( s );
        var end = SetAside( s, by );

        setMeanwhile( s );
        var meanwhile = row.Read( s );
        end( );

        Assert.NotEqual( before, meanwhile );
        Assert.Equal( Expected( row.AnswerFor( by ), start, before, meanwhile ), row.Read( s ) );
    }

    private static object? Expected( Answer answer, object? start, object? before, object? meanwhile ) => answer switch
    {
        Answer.GivenBack => before,
        Answer.Stays => meanwhile,
        Answer.Reset => start,
        _ => throw new ArgumentOutOfRangeException( nameof( answer ), answer, null )
    };

    private static Scenario Start( )
    {
        var s = Scenario.Start( size: Screen );
        s.App.DirectCapture = true;
        s.App.PassthroughSupported = true;

        return s;
    }

    /// <summary>Sets the drawing aside and returns what gives it back.</summary>
    private static Action SetAside( Scenario s, SetAsideBy by ) => by == SetAsideBy.Question ? OpenQuestion( s ) : OpenPracticeBoard( s );

    private static Action OpenQuestion( Scenario s )
    {
        var question = Assert.IsType<ScreenQuestion>( s.App.BeginScreenQuestion( "Which button?", QuestionTarget.Screen, ExternalCommandOrigin.Cli ) );
        CompleteCapture( s, question.Opening );

        return ( ) =>
        {
            Assert.Null( question.Result );
            s.App.EndScreenQuestion( question );
            Assert.False( QuestionIsOpen( s ) );
        };
    }

    private static Action OpenPracticeBoard( Scenario s )
    {
        s.App.ConfigureOnboarding( new( ) );
        Assert.NotNull( s.App.DrawingBeforeTour );

        return ( ) =>
        {
            // A chrome mode that was entered meanwhile has ended the practice board already.
            if ( s.App.DrawingBeforeTour is not null )
            {
                s.Key( TestKeys.ShiftEscape );
            }

            Assert.Null( s.App.DrawingBeforeTour );
        };
    }

    /// <summary>
    /// Runs a command that an open question refuses, and checks that it does. The value is then set directly, so what a row says about the
    /// question shows only whether closing it writes the value: <see cref="Answer.Stays"/> means that it does not, and not that a user can
    /// change the value while the question is open.
    /// </summary>
    private static void Choose( Scenario s, string command, Action direct, object? value = null )
    {
        var outcome = s.App.Execute( command, value );
        if ( QuestionIsOpen( s ) )
        {
            Assert.NotNull( outcome.Refusal );
            direct( );

            return;
        }

        Assert.Null( outcome.Refusal );
        CompleteCapture( s, outcome );
    }

    private static bool QuestionIsOpen( Scenario s ) => Runtime( s ).Publisher.Question is not null;

    /// <summary>Runs a command that turns something on or off, unless it already is as wanted.</summary>
    private static void Switch( Scenario s, string command, bool on, bool wanted, Action direct )
    {
        if ( on != wanted )
        {
            Choose( s, command, direct );
        }
    }

    private static void CompleteCapture( Scenario s, Outcome outcome )
    {
        foreach ( var capture in outcome.Effects.OfType<CaptureBackground>( ) )
        {
            s.Complete( capture, new FrozenCaptured( s.Scene.Id, new( Desktop, true ), new byte[] { 1 } ) );
        }
    }

    /// <summary>The runtime behind the controller, for the state that the controller does not show.</summary>
    private static InteractionRuntime Runtime( Scenario s )
    {
        var field = typeof( InteractionController ).GetField( "_runtime", BindingFlags.Instance | BindingFlags.NonPublic );

        return ( InteractionRuntime ) field!.GetValue( s.App )!;
    }

    /// <param name="Read">The value as it is now, in a form that compares by content.</param>
    /// <param name="First">Sets one value.</param>
    /// <param name="Second">Sets another value.</param>
    private sealed record Row(
        string Name, Answer Question, Answer Practice, Func<Scenario, object?> Read, Action<Scenario> First, Action<Scenario> Second, string Reason = "" )
    {
        internal Place Place { get; init; } = Place.Setter;

        /// <summary>The second value ends the practice board, so the board cannot open while it is set.</summary>
        internal bool EndsPractice { get; init; }

        /// <summary>Nothing can set the second value while a question is open.</summary>
        internal bool OnlyBeforeQuestion { get; init; }

        internal bool IsEditing => Question != Answer.NotEditing;

        internal bool NeedsReason => !IsEditing || Question != Practice;

        internal bool CanRun( SetAsideBy by, bool secondValueFirst ) =>
            by == SetAsideBy.Question ? secondValueFirst || !OnlyBeforeQuestion : !secondValueFirst || !EndsPractice;

        internal Answer AnswerFor( SetAsideBy by ) => by == SetAsideBy.Question ? Question : Practice;

        internal static Row NotEditing( string name, string reason, Place place = Place.Setter ) =>
            new( name, Answer.NotEditing, Answer.NotEditing, static _ => null, static _ => { }, static _ => { }, reason ) { Place = place };
    }
}
