using System.Collections.Immutable;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

/// <summary>
/// What stops a save and what the settings file holds unused, listed in the save bar: one row for each problem, with a button that shows it
/// on its page. The list scrolls once it is longer than a few rows, so many problems leave the page its room.
/// </summary>
internal sealed class SaveProblemList
{
    private const double RowHeight = 4 * CompanionTheme.Unit;

    /// <summary>How many rows show before the list scrolls; the half row says that more follow.</summary>
    private const double VisibleRows = 3.5;

    private readonly Action<SaveProblem> _show;

    private readonly StackPanel _rows = new( );

    private ImmutableArray<SaveProblem> _shown = [];

    /// <param name="show">Opens the page a problem is on and brings the problem into view.</param>
    internal SaveProblemList( Action<SaveProblem> show )
    {
        _show = show;
        View = new ScrollViewer { Name = EditorNames.SaveProblems, MaxHeight = VisibleRows * RowHeight, IsVisible = false, Content = _rows };
    }

    internal ScrollViewer View { get; }

    /// <summary>Shows these problems. The rows are made again only when the problems change, so a refresh leaves the focus on a row's button.</summary>
    internal void Show( ImmutableArray<SaveProblem> problems, EditorText text )
    {
        if ( problems.SequenceEqual( _shown ) )
        {
            return;
        }

        _shown = problems;
        View.IsVisible = !problems.IsEmpty;
        _rows.Children.Clear( );
        foreach ( var problem in problems )
        {
            _rows.Children.Add( Row( problem, text ) );
        }
    }

    /// <summary>The next refresh makes the rows again, in the words and the colours it is given.</summary>
    internal void Forget( )
    {
        _shown = [];
        _rows.Children.Clear( );
        View.IsVisible = false;
    }

    private Grid Row( SaveProblem problem, EditorText text )
    {
        var label = new TextBlock
        {
            Text = problem.Text,
            FontSize = CompanionTheme.Type.Description.Size,
            Foreground = problem.StopsSave ? CompanionTheme.Brushes.Danger.Foreground : CompanionTheme.Brushes.Warning.Foreground,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center
        };

        // The button's name is the same in every row, so its help text says which problem it shows.
        var show = new Button
        {
            Name = NameParts.Numbered( EditorNames.ShowProblemPrefix, _rows.Children.Count ),
            Content = text.ShowProblem,
            Theme = CompanionTheme.Kit.GhostButton,
            Height = RowHeight
        };

        AutomationProperties.SetHelpText( show, problem.Text );
        show.Click += ( _, _ ) => _show( problem );
        Grid.SetColumn( show, 1 );

        return new Grid { ColumnDefinitions = new ColumnDefinitions( "*,Auto" ), MinHeight = RowHeight, Children = { label, show } };
    }
}
