using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.Layout;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

/// <summary>
/// The font settings: a family's box, which lists the installed families once they are known, and the font cycle's list with a box that adds
/// a family. Each shows the draft's font issues through the issue view it adds.
/// </summary>
internal static class FontFields
{
    /// <param name="addIssueView">Adds a view of the draft's font issues, which the window calls as they change.</param>
    /// <param name="fontsLoaded">Brings the status up to date once the installed families are known.</param>
    internal static FieldParts Family( FieldContext context, ConfiguratorText text, Action<Action<ImmutableArray<SettingsIssue>>> addIssueView,
        Action fontsLoaded )
    {
        var field = new FontField( text.Controls, context.Name, context.Label,
            family => context.Change( string.IsNullOrWhiteSpace( family ) ? null : JsonValue.Create( family ) ),
            text.Structure, allowDefault: context.Section == TokenNames.Overlay );
        field.Show( context.Value?.GetValue<string>( ) );
        ConnectFonts( field, fontsLoaded );
        addIssueView( issues => field.ShowIssue( IssueOf( issues, context.Section + ConfiguratorFieldNames.Separator + context.Key ) ) );

        return new FieldParts( field, field.Button,
            value => field.Show( value?.GetValue<string>( ) ), value => SettingMarker.TextCaption( value, text.Controls ) );
    }

    /// <summary>Lists the installed families in the box once they are known; until then it is plain text.</summary>
    private static void ConnectFonts( FontField field, Action fontsLoaded )
    {
        if ( SystemFontCatalog.Ready is { } ready )
        {
            field.Populate( ready );
        }
        else
        {
            _ = LoadFontsAsync( field, fontsLoaded );
        }
    }

    private static async Task LoadFontsAsync( FontField field, Action fontsLoaded )
    {
        var catalog = await SystemFontCatalog.LoadAsync( );
        field.Populate( catalog );
        fontsLoaded( );
    }

    private static SettingsError? IssueOf( ImmutableArray<SettingsIssue> issues, string key )
    {
        foreach ( var issue in issues )
        {
            if ( issue.Key == key )
            {
                return issue.Error;
            }
        }

        return null;
    }

    /// <param name="addIssueView">Adds a view of the draft's font issues, which the window calls as they change.</param>
    /// <param name="fontsLoaded">Brings the status up to date once the installed families are known.</param>
    internal static FieldParts Cycle( FieldContext context, ConfiguratorText text, Action<Action<ImmutableArray<SettingsIssue>>> addIssueView,
        Action fontsLoaded )
    {
        var adder = new FontField( text.Controls, context.Name, text.Editor.AddFontLabel( context.Label ), _ => { }, text.Structure );
        ConnectFonts( adder, fontsLoaded );
        var list = new ListEditor( text.Controls, context.Name + FieldNames.ListSuffix, text.Editor.EmptyFontCycle,
            family => family, items => context.Change( Array( items ) ) )
        { Adder = adder.Button };

        list.Show( Items( context.Value ) );
        var add = new Button { Name = context.Name + FieldNames.AddSuffix, Content = text.Editor.AddFont, Theme = CompanionTheme.Kit.SecondaryButton };
        add.Height = SettingsTheme.ControlHeight;
        add.Click += ( _, _ ) => AddFamily( list, adder );
        addIssueView( issues => list.ShowNotes( FontCycleNotes( issues, text ) ) );
        var view = new StackPanel { Spacing = CompanionTheme.Unit, Width = SettingsTheme.ControlWidth };
        view.Children.Add( list );
        view.Children.Add( AddRow( adder, add ) );

        return new FieldParts( view, adder.Button, value => list.Show( Items( value ) ), value => SettingMarker.TextCaption( value, text.Controls ) );
    }

    private static Grid AddRow( FontField adder, Button add )
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions( "*,Auto" ), ColumnSpacing = CompanionTheme.Unit };
        row.Children.Add( adder );
        Grid.SetColumn( add, 1 );
        add.VerticalAlignment = VerticalAlignment.Top;
        row.Children.Add( add );

        return row;
    }

    private static void AddFamily( ListEditor list, FontField adder )
    {
        if ( list.Add( adder.Value ) )
        {
            adder.Show( "" );
        }

        adder.Button.Focus( );
    }

    private static Dictionary<int, string> FontCycleNotes( ImmutableArray<SettingsIssue> issues, ConfiguratorText text )
    {
        var notes = new Dictionary<int, string>( );
        foreach ( var issue in issues )
        {
            const string prefix = FontCatalog.FontCycleIssuePrefix;
            var suffix = issue.Key.StartsWith( prefix, StringComparison.Ordinal ) ? issue.Key[prefix.Length..] : "";
            if ( issue.Error == SettingsError.UnknownFont && int.TryParse( suffix, NumberStyles.None, CultureInfo.InvariantCulture, out var index ) )
            {
                notes[index] = text.Controls.FontUnavailable;
            }
        }

        return notes;
    }

    private static ImmutableArray<string> Items( JsonNode? value ) => value is JsonArray array
        ? [.. array.Select( item => item!.GetValue<string>( ) )]
        : [];

    private static JsonArray Array( IEnumerable<string> items ) => new( [.. items.Select( item => ( JsonNode? ) JsonValue.Create( item ) )] );
}
