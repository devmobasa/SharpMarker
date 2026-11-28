using System.Runtime.CompilerServices;
using Avalonia.Controls;

namespace SharpMarker.Configurator;

/// <summary>A question a page or the save bar asks before it acts, such as "Reset 3 settings?" or "Remove profile?".</summary>
internal interface IQuestion
{
    /// <summary>Whether the question is showing.</summary>
    bool IsAsking { get; }

    /// <summary>Takes the question back; nothing happens when it is not showing.</summary>
    void Withdraw( );
}

/// <summary>
/// The questions a window shows, whichever page or the save bar asked them: Escape and leaving the page take them back. Each question says
/// it is asked, from the control it shows in, so the window keeps no list of which pages ask what.
/// </summary>
internal sealed class Questions
{
    private static readonly ConditionalWeakTable<TopLevel, Questions> Windows = [];

    private readonly List<IQuestion> _asked = [];

    /// <summary>Whether a question is showing.</summary>
    internal bool IsAsking => _asked.Any( question => question.IsAsking );

    /// <summary>The questions of <paramref name="window"/>.</summary>
    internal static Questions Of( TopLevel window ) => Windows.GetValue( window, static _ => new Questions( ) );

    /// <summary>Says that <paramref name="question"/> now shows in <paramref name="view"/>; a view outside any window has no window to tell.</summary>
    internal static void Asked( IQuestion question, Control view )
    {
        if ( TopLevel.GetTopLevel( view ) is { } window )
        {
            Of( window ).Add( question );
        }
    }

    /// <summary>Takes back every question that shows.</summary>
    internal void WithdrawAll( )
    {
        IQuestion[] asked = [.. _asked];
        _asked.Clear( );
        foreach ( var question in asked )
        {
            question.Withdraw( );
        }
    }

    /// <summary>Keeps the question, and forgets those already answered, taken back or retired with their page.</summary>
    private void Add( IQuestion question )
    {
        _asked.RemoveAll( asked => !asked.IsAsking || ReferenceEquals( asked, question ) );
        _asked.Add( question );
    }
}
