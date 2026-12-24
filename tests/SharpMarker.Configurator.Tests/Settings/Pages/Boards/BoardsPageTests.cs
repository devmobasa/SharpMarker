using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>The Boards page: the start board and the most boards, and templates edited in place, written only while they can be used.</summary>
public sealed class BoardsPageTests
{
    private static readonly BoardsConfig Boards = new( )
    {
        Start = "kanban",
        Templates =
        [
            new( )
            {
                Id = "whiteboard",
                Name = "Paper",
                Color = "#fdf6e3",
                Paper = "lines"
            },
            new( )
            {
                Id = "kanban",
                Name = "Kanban",
                Color = "#203040",
                Paper = "grid"
            }
        ]
    };

    /// <summary>
    /// The start board lists the boards by the names their templates give and finds one by its name as it is typed; choosing one, or a
    /// number for the most boards, sets the configuration.
    /// </summary>
    [AvaloniaFact]
    public async Task TheStartBoardListsTheBoardsByNameAndBothSettingsApply( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            Show( window, document );
            var start = AboutWindowTests.Find<ComboBox>( window, FieldNames.Of( ConfiguratorSections.Boards, BoardKeys.Start ) );
            Assert.Equal( ["The default mode's board", "Transparent", "Paper", "Blackboard", "Graph paper", "Blueprint", "Kanban"], start
                .Items.OfType<BoardStartChoice>( )
                .Select( choice => choice.Label ) );

            Assert.Equal( "Kanban", (( BoardStartChoice ) start.SelectedItem!).Label );

            Assert.True( start.Focus( NavigationMethod.Tab ) );
            window.KeyTextInput( "Bla" );
            AboutWindowTests.Find<NumericUpDown>( window, FieldNames.Of( ConfiguratorSections.Boards, BoardKeys.MaxCount ) )
                .Value = 30;

            Assert.Equal( ("blackboard", 30), (document.Config.Boards.Start, document.Config.Boards.MaxCount) );
            Assert.True( document.Dirty );
            await Task.CompletedTask;
        } );
    }

    /// <summary>
    /// An edit that leaves a template unusable is not written, and the card says why, as the edited field's help too; once usable, it is,
    /// and the start board follows its id.
    /// </summary>
    [AvaloniaFact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task ATemplateIsWrittenOnlyWhileItCanBeUsed( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            Show( window, document );
            BoardGalleryTestActions.Select( window, "kanban" );
            var id = AboutWindowTests.Find<TextBox>( window, BoardsNames.Template( 1, BoardsNames.Id ) );

            SettingsWindowTests.Type( id, "Kan ban" );
            Assert.Equal( "kanban", document.Config.Boards.Templates[1].Id );
            Assert.StartsWith( "An ID needs", Problem( window ) );
            Assert.Equal( Problem( window ), AutomationProperties.GetHelpText( id ) );

            SettingsWindowTests.Type( id, "whiteboard" );
            Assert.Equal( "kanban", document.Config.Boards.Templates[1].Id );
            Assert.StartsWith( "Another template has the ID whiteboard.", Problem( window ) );

            SettingsWindowTests.Type( id, "sprint" );
            Assert.Equal( ("sprint", "sprint"), (document.Config.Boards.Templates[1].Id, document.Config.Boards.Start) );
            Assert.Null( Problem( window ) );
            Assert.Null( AutomationProperties.GetHelpText( id ) );
            await Task.CompletedTask;
        } );
    }

    /// <summary>
    /// Add template adds one that can be used, its name ready to type over. Remove removes a template; the other cards keep what is typed in
    /// them, and the focus goes to the next card.
    /// </summary>
    [AvaloniaFact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task AddTemplateAddsOneAndRemoveKeepsTheOtherCardsAsTheyAre( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            Show( window, document );

            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, BoardsNames.AddTemplate ) );
            window.UpdateLayout( );

            var added = document.Config.Boards.Templates[^1];
            Assert.Equal( ("board-1", "Board 1", "#f8f9fc", "grid"), (added.Id, added.Name, added.Color, added.Paper) );
            Assert.Equal( BoardsNames.Template( 2, BoardsNames.Name ), Focused( window ) );
            Assert.Contains( "Board 1", AboutWindowTests
                .Find<ComboBox>( window, FieldNames.Of( ConfiguratorSections.Boards, BoardKeys.Start ) )
                .Items.OfType<BoardStartChoice>( )
                .Select( choice => choice.Label ) );

            BoardGalleryTestActions.Select( window, "kanban" );
            SettingsWindowTests.Type( ColorBox( window, BoardsNames.Template( 1, BoardsNames.Color ) ), "#12" );
            BoardGalleryTestActions.Invoke( window, "whiteboard", BoardsNames.Reset );
            BoardGalleryTestActions.Select( window, "kanban" );
            window.UpdateLayout( );

            Assert.Equal( ["kanban", "board-1"], document.Config.Boards.Templates.Select( template => template.Id ) );
            Assert.Equal( "#12", ColorBox( window, BoardsNames.Template( 1, BoardsNames.Color ) )
                .Text );

            Assert.StartsWith( "A colour is", Problem( window ) );
            Assert.Equal( BoardsNames.GalleryPart( "kanban", BoardsNames.Select ), Focused( window ) );

            SettingsWindowTests.Type( ColorBox( window, BoardsNames.Template( 1, BoardsNames.Color ) ), "#123456" );
            Assert.Equal( "#123456", document.Config.Boards.Templates[0].Color );
            await Task.CompletedTask;
        } );
    }

    /// <summary>A card left from before the configuration changed under it, as on a reload, edits and removes nothing.</summary>
    [AvaloniaFact]
    public async Task ACardLeftFromBeforeTheConfigurationChangedEditsNothing( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            Show( window, document );
            BoardGalleryTestActions.Select( window, "kanban" );
            var name = AboutWindowTests.Find<TextBox>( window, BoardsNames.Template( 1, BoardsNames.Name ) );
            document.Update( config => config with
            {
                Boards = new( ) { Templates = [new( ) { Id = "sprint", Name = "Sprint" }, new( ) { Id = "retro", Name = "Retro" }] }
            } );

            SettingsWindowTests.Type( name, "Renamed" );
            BoardGalleryTestActions.Delete( window, "kanban" );

            Assert.Equal( ["Sprint", "Retro"], document.Config.Boards.Templates.Select( template => template.Name ) );
            await Task.CompletedTask;
        } );
    }

    /// <summary>
    /// A board the desktop shows through, such as the live desktop, keeps the user's pen: a pen colour waits for a board colour, and the
    /// contrasting pen cannot be set without one. The problem is the help of the field edited last only.
    /// </summary>
    [AvaloniaFact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task APenColourWaitsForABoardColour( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            Show( window, document, new( ) { Templates = [new( ) { Id = "overlay", Name = "Desktop" }] } );
            BoardGalleryTestActions.Select( window, "overlay" );
            var contrast = AboutWindowTests.Find<CheckBox>( window, BoardsNames.Template( 0, BoardsNames.Contrast ) );
            var pen = AboutWindowTests.Find<ColorField>( window, BoardsNames.Template( 0, BoardsNames.PenColor ) );
            var id = AboutWindowTests.Find<TextBox>( window, BoardsNames.Template( 0, BoardsNames.Id ) );
            Assert.False( contrast.IsEnabled );

            SettingsWindowTests.Type( pen.HexBox, "#ffffff" );
            Assert.Null( Assert.Single( document.Config.Boards.Templates )
                .PenColor );

            Assert.StartsWith( "A pen colour needs a board colour", Problem( window ) );
            Assert.Equal( Problem( window ), AutomationProperties.GetHelpText( pen ) );

            SettingsWindowTests.Type( id, "desk" );
            Assert.Equal( (Problem( window ), null), (AutomationProperties.GetHelpText( id ), AutomationProperties.GetHelpText( pen )) );

            SettingsWindowTests.Type( ColorBox( window, BoardsNames.Template( 0, BoardsNames.Color ) ), "#203040" );
            var template = Assert.Single( document.Config.Boards.Templates );
            Assert.Equal( ("desk", "#203040", "#ffffff"), (template.Id, template.Color, template.PenColor) );
            Assert.Null( Problem( window ) );
            Assert.Null( AutomationProperties.GetHelpText( id ) );

            SettingsWindowTests.Type( pen.HexBox, "" );
            Assert.True( contrast.IsEnabled );
            await Task.CompletedTask;
        } );
    }

    /// <summary>The paper list finds a paper by its caption as it is typed, as it shows it.</summary>
    [AvaloniaFact]
    public async Task ThePaperIsFoundByItsCaption( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            Show( window, document );
            BoardGalleryTestActions.Select( window, "kanban" );
            Assert.True( AboutWindowTests
                .Find<ComboBox>( window, BoardsNames.Template( 1, BoardsNames.Paper ) )
                .Focus( NavigationMethod.Tab ) );

            window.KeyTextInput( "Isometric d" );

            Assert.Equal( "isometric-dots", document.Config.Boards.Templates[1].Paper );
            await Task.CompletedTask;
        } );
    }

    /// <summary>Renaming a template updates its caption in the start choices at once, keeping it selected.</summary>
    [AvaloniaFact]
    public async Task RenamingATemplateUpdatesTheStartChoicesAtOnce( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            Show( window, document );
            BoardGalleryTestActions.Select( window, "kanban" );
            var name = AboutWindowTests.Find<TextBox>( window, BoardsNames.Template( 1, BoardsNames.Name ) );
            var start = AboutWindowTests.Find<ComboBox>( window, FieldNames.Of( ConfiguratorSections.Boards, BoardKeys.Start ) );

            SettingsWindowTests.Type( name, "Sprint board" );
            SettingsWindowTests.EndFrame( );

            Assert.Contains( "Sprint board", start.Items.OfType<BoardStartChoice>( ).Select( choice => choice.Label ) );
            Assert.Equal( "Sprint board", (( BoardStartChoice ) start.SelectedItem!).Label );
            await Task.CompletedTask;
        } );
    }

    /// <summary>The numbers take whole numbers only: a fraction typed is refused on leaving the field, which shows what is saved.</summary>
    [AvaloniaFact]
    public async Task TheNumbersTakeWholeNumbersOnly( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            Show( window, document );
            BoardGalleryTestActions.Select( window, "kanban" );
            var most = AboutWindowTests.Find<NumericUpDown>( window, FieldNames.Of( ConfiguratorSections.Boards, BoardKeys.MaxCount ) );
            var spacing = AboutWindowTests.Find<NumericUpDown>( window, BoardsNames.Template( 1, BoardsNames.Spacing ) );

            Enter( window, most, "30.6" );
            Enter( window, spacing, "47.5" );

            Assert.Equal( (24, 40), (document.Config.Boards.MaxCount, document.Config.Boards.Templates[1].Spacing) );
            Assert.Equal( (24m, 40m), (most.Value, spacing.Value) );
            await Task.CompletedTask;
        } );
    }

    /// <summary>Types <paramref name="text"/> over what a number's box holds, then moves the focus away, as leaving the field does.</summary>
    private static void Enter( EditorWindow window, NumericUpDown number, string text )
    {
        var box = number
            .GetVisualDescendants( )
            .OfType<TextBox>( )
            .First( );

        Assert.True( box.Focus( ) );
        box.SelectAll( );
        window.KeyTextInput( text );
        Assert.True( AboutWindowTests
            .Find<ComboBox>( window, FieldNames.Of( ConfiguratorSections.Boards, BoardKeys.Start ) )
            .Focus( ) );

        Avalonia.Threading.Dispatcher.UIThread.RunJobs( );
    }

    /// <summary>The three switches show the configuration, write it, count as the page's changes and go back with the page's reset.</summary>
    [AvaloniaFact]
    public async Task TheBoardSwitchesApplyCountAndResetWithThePage( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            Show( window, document, new( ) );
            CheckBox Switch( string key ) => AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( ConfiguratorSections.Boards, key ) );

            Assert.Equal( [false, true, true], [Switch( BoardKeys.AutoCreate ).IsChecked, Switch( BoardKeys.PanEnabled ).IsChecked,
                Switch( BoardKeys.ShowPanBadge ).IsChecked] );

            Switch( BoardKeys.AutoCreate ).IsChecked = true;
            Switch( BoardKeys.PanEnabled ).IsChecked = false;
            Switch( BoardKeys.ShowPanBadge ).IsChecked = false;

            var boards = document.Config.Boards;
            Assert.Equal( (true, false, false), (boards.AutoCreate, boards.PanEnabled, boards.ShowPanBadge) );
            Assert.Equal( 3, SettingsDefaults.Count( new ConfigSnapshot( document.Config ), ConfiguratorSections.Boards ) );

            var reset = SettingsDefaults.Reset( document.Config, ConfiguratorSections.Boards ).Boards;
            Assert.Equal( (false, true, true), (reset.AutoCreate, reset.PanEnabled, reset.ShowPanBadge) );
            await Task.CompletedTask;
        } );
    }

    /// <summary>The wait before the board peek shows is edited in ms, counts as the page's change and goes back with the page's reset.</summary>
    [AvaloniaFact]
    public async Task ThePeekDelayAppliesCountsAndResets( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            Show( window, document, new( ) );
            var delay = AboutWindowTests.Find<NumericUpDown>( window, FieldNames.Of( ConfiguratorSections.Boards, BoardKeys.PeekDelayMs ) );
            Assert.Equal( (150m, 0m, 1000m), (delay.Value, delay.Minimum, delay.Maximum) );

            Enter( window, delay, "200" );
            Assert.Equal( 200, document.Config.Boards.PeekDelayMs );
            Assert.Equal( 1, SettingsDefaults.Count( new ConfigSnapshot( document.Config ), ConfiguratorSections.Boards ) );

            Assert.Equal( "ms", Assert.IsType<TextBlock>( delay.InnerRightContent ).Text );

            var reset = SettingsDefaults.Reset( document.Config, ConfiguratorSections.Boards ).Boards;
            Assert.Equal( 150, reset.PeekDelayMs );
            await Task.CompletedTask;
        } );
    }

    /// <summary>The peek delay's box, marker and document agree after an edit, after its own reset and after the page's reset.</summary>
    [AvaloniaFact]
    public async Task ThePeekDelayFollowsItsOwnResetAndThePagesReset( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            Show( window, document );
            var name = FieldNames.Of( ConfiguratorSections.Boards, BoardKeys.PeekDelayMs );
            var delay = AboutWindowTests.Find<NumericUpDown>( window, name );

            void AssertDelay( int expected, bool modified )
            {
                SettingsWindowTests.EndFrame( );
                Assert.Equal( (expected, ( decimal? ) expected), (document.Config.Boards.PeekDelayMs, delay.Value) );
                Assert.Equal( modified, AboutWindowTests.Find<Control>( window, FieldNames.Modified( name ) ).IsVisible );
            }

            AssertDelay( 150, modified: false );

            Enter( window, delay, "200" );
            AssertDelay( 200, modified: true );

            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, FieldNames.Reset( name ) ) );
            AssertDelay( 150, modified: false );

            Enter( window, delay, "300" );
            AssertDelay( 300, modified: true );

            var reset = EditorNames.ResetPage( ConfiguratorSections.Boards );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, reset ) );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, reset + ResetPrompt.ConfirmSuffix ) );
            AssertDelay( 150, modified: false );
            Assert.Equal( Boards.Templates.Select( template => template.Id ), document.Config.Boards.Templates.Select( template => template.Id ) );
            await Task.CompletedTask;
        } );
    }

    /// <summary>Search and the Changed view both open the peek delay with the focus in its box.</summary>
    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task ThePeekDelayOpensFromSearchAndFromTheChangedView( bool fromChanged )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            Show( window, document, new( ) { PeekDelayMs = 200 } );
            EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
            if ( fromChanged )
            {
                AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, "changed_settings" ) );
                window.UpdateLayout( );
                AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, "changed_boards_peekDelayMs" ) );
            }
            else
            {
                SettingsSearchWindowTests.Search( window, "peek delay" );
                AboutWindowTests.Click( AboutWindowTests.Find<Button>( window,
                    SearchResultsView.ResultName( SearchKind.Setting, ConfiguratorSections.Boards, BoardKeys.PeekDelayMs ) ) );
            }

            window.UpdateLayout( );

            var delay = AboutWindowTests.Find<NumericUpDown>( window, FieldNames.Of( ConfiguratorSections.Boards, BoardKeys.PeekDelayMs ) );
            Assert.True( delay.IsKeyboardFocusWithin );
            Assert.Equal( 200m, delay.Value );
            await Task.CompletedTask;
        } );
    }

    [Theory]
    [InlineData( "peek", "peekDelayMs" )]
    [InlineData( "empty slots", "autoCreate" )]
    [InlineData( "space drag", "panEnabled" )]
    [InlineData( "moved", "showPanBadge" )]
    public void SearchFindsTheBoardSettings( string query, string key )
    {
        var matches = SettingsSearch.Find( new AppConfig( ), query, text: ConfiguratorText.English ).SelectMany( group => group.Results );

        Assert.Contains( matches, item => item.Section == ConfiguratorSections.Boards && item.Key == key );
    }

    private static void Show( EditorWindow window, ConfigurationDocument document, BoardsConfig? boards = null )
    {
        document.Update( config => config with { Boards = boards ?? Boards } );
        window.Rebuild( );
        EditorTests.SelectSection( window, ConfiguratorSections.Boards );
    }

    /// <summary>The hex box of a colour field, which lives in its flyout.</summary>
    private static TextBox ColorBox( EditorWindow window, string name ) => AboutWindowTests.Find<ColorField>( window, name ).HexBox;

    /// <summary>The problem a card shows, if any; the sidebar's amber changed counts are not problems.</summary>
    private static string? Problem( EditorWindow window ) => window
        .GetVisualDescendants( )
        .OfType<TextBlock>( )
        .SingleOrDefault( IsProblem )?.Text;

    private static bool IsProblem( TextBlock text ) =>
        text is { IsEffectivelyVisible: true, Text.Length: > 0, Parent: not CountBadge } && text.Foreground == CompanionTheme.Brushes.Warning.Foreground;

    private static string? Focused( EditorWindow window ) => (window.FocusManager!.GetFocusedElement( ) as Control)?.Name;
}
