using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>Gallery navigation and real-painter refreshes through the Settings window, without starting an overlay.</summary>
public sealed partial class BoardGalleryTests
{
    private const double CoalescingViewportHeight = 1500;

    [AvaloniaFact]
    public async Task PointerSelectsTheThumbnailAndTypingAfterClickingTheNameEditsThatTemplate( )
    {
        await PresetsTestHost.Run( async host =>
        {
            var select = host.Find<Button>( BoardsNames.GalleryPart( "notes", BoardsNames.Select ) );
            PageScroll.BringIntoView( select );
            await Settle( host );
            var point = select.TranslatePoint( new Point( select.Bounds.Width / 2, 40 ), host.Window )!.Value;
            host.Window.MouseDown( point, MouseButton.Left );
            host.Window.MouseUp( point, MouseButton.Left );
            Assert.Same( CompanionTheme.Brushes.Accent, host.Find<Border>( BoardsNames.GalleryPart( "notes", BoardsNames.Card ) ).BorderBrush );
            var name = host.Find<TextBox>( BoardsNames.Template( 1, BoardsNames.Name ) );
            PageScroll.BringIntoView( name );
            await Settle( host );
            point = name.TranslatePoint( new Point( name.Bounds.Width / 2, name.Bounds.Height / 2 ), host.Window )!.Value;
            host.Window.MouseDown( point, MouseButton.Left );
            host.Window.MouseUp( point, MouseButton.Left );
            Assert.True( name.IsKeyboardFocusWithin );
            name.SelectAll( );
            host.Window.KeyTextInput( "Planning notes" );
            Assert.Equal( "Planning notes", host.Document.Config.Boards.Templates[1].Name );
        }, section: ConfiguratorSections.Boards, initialConfig: Seed );
    }

    [AvaloniaTheory]
    [InlineData( 1200 )]
    [InlineData( 760 )]
    public async Task EditorFieldsStayInsideThePageAtWideAndNarrowWidths( int width )
    {
        await PresetsTestHost.Run( async host =>
        {
            host.Window.Width = width;
            BoardGalleryTestActions.Select( host.Window, "notes" );
            await Settle( host );
            var editor = host.Find<Border>( BoardsNames.Editor );
            var fields = editor.GetVisualDescendants( ).OfType<Control>( ).Where( control =>
                control.Name?.StartsWith( BoardsNames.Scope( 1 ), StringComparison.Ordinal ) == true );
            foreach ( var field in fields )
            {
                var origin = field.TranslatePoint( default, host.Window )!.Value;
                Assert.InRange( origin.X, 0, host.Window.Bounds.Width );
                Assert.True( origin.X + field.Bounds.Width <= host.Window.Bounds.Width, field.Name );
            }
        }, section: ConfiguratorSections.Boards, initialConfig: Seed );
    }

    private static readonly AppConfig Seed = new( )
    {
        Boards = new( )
        {
            Start = "notes",
            Templates =
            [
                new( ) { Id = "whiteboard", Name = "Cream", Color = "#fff0d0", Paper = "lines" },
                new( ) { Id = "notes", Name = "Notes", Color = "#203040", Paper = "grid", Spacing = 24 }
            ]
        }
    };

    [AvaloniaFact]
    public async Task GalleryShowsShippedThenPersonalTemplatesAndSelectionOpensTheEditor( )
    {
        await PresetsTestHost.Run( async host =>
        {
            var gallery = host.Find<BoardGalleryGrid>( BoardsNames.Gallery );
            Assert.Equal( ["whiteboard", "blackboard", "graph-paper", "blueprint", "notes"], gallery.Children.Select( child =>
                child.GetVisualDescendants( ).OfType<TextBlock>( ).Single( text => text.FontFamily == CompanionTheme.Type.Monospace ).Text ) );

            Assert.Contains( gallery.Children[0].GetVisualDescendants( ).OfType<TextBlock>( ), text => text.Text == "Customized" );
            Assert.Contains( gallery.Children[1].GetVisualDescendants( ).OfType<TextBlock>( ), text => text.Text == "Built-in" );
            Assert.Contains( gallery.Children[^1].GetVisualDescendants( ).OfType<TextBlock>( ), text => text.Text == "Yours" );
            BoardGalleryTestActions.Select( host.Window, "notes" );
            Assert.Equal( "Notes", host.Find<TextBox>( BoardsNames.Template( 1, BoardsNames.Name ) ).Text );
            Assert.Same( CompanionTheme.Brushes.Accent, host.Find<Border>( BoardsNames.GalleryPart( "notes", BoardsNames.Card ) ).BorderBrush );
            var large = host.Find<StylePreviewImage>( BoardsNames.LargePreview );

            PageScroll.BringIntoView( large );
            await Settle( host );

            Assert.True( large.IsInViewport );
            Assert.NotNull( large.Source );
        }, section: ConfiguratorSections.Boards, initialConfig: Seed );
    }

    [AvaloniaFact]
    public async Task PaperSpacingAndColourEditsCoalesceOnlyTheirOwnThumbnailAndEditor( )
    {
        await PresetsTestHost.Run( async host =>
        {
            host.Window.Height = CoalescingViewportHeight;
            BoardGalleryTestActions.Select( host.Window, "notes" );
            await Settle( host );

            var thumb = host.Find<StylePreviewImage>( BoardsNames.GalleryPart( "notes", BoardsNames.Thumbnail ) );
            var other = host.Find<StylePreviewImage>( BoardsNames.GalleryPart( "blackboard", BoardsNames.Thumbnail ) );
            var large = host.Find<StylePreviewImage>( BoardsNames.LargePreview );
            Assert.True( thumb.IsInViewport );
            Assert.True( other.IsInViewport );
            Assert.True( large.IsInViewport );

            var counts = (thumb.RenderCount, other.RenderCount, large.RenderCount);
            var before = Bytes( thumb );
            var beforeLarge = Bytes( large );
            host.Find<ComboBox>( BoardsNames.Template( 1, BoardsNames.Paper ) ).SelectedIndex = 2;
            host.Find<NumericUpDown>( BoardsNames.Template( 1, BoardsNames.Spacing ) ).Value = 48;
            host.TypeColor( BoardsNames.Template( 1, BoardsNames.Color ), "#f0e0d0" );
            await Settle( host );

            Assert.Equal( (counts.Item1 + 1, counts.Item2, counts.Item3 + 1), (thumb.RenderCount, other.RenderCount, large.RenderCount) );
            Assert.NotEqual( before, Bytes( thumb ) );
            Assert.NotEqual( beforeLarge, Bytes( large ) );
            Assert.Equal( ("dots", 48, "#f0e0d0"), (host.Document.Config.Boards.Templates[1].Paper,
                host.Document.Config.Boards.Templates[1].Spacing, host.Document.Config.Boards.Templates[1].Color) );

            host.Find<NumericUpDown>( FieldNames.Of( ConfiguratorSections.Boards, "maxCount" ) ).Value = 30;
            await Settle( host );
            Assert.Equal( counts.Item1 + 1, thumb.RenderCount );
            Assert.Equal( counts.Item3 + 1, large.RenderCount );
        }, section: ConfiguratorSections.Boards, initialConfig: Seed );
    }

    [AvaloniaFact]
    public async Task BuiltInLookIsReadOnlyUntilCustomisedAndResetOffersUndo( )
    {
        await PresetsTestHost.Run( async host =>
        {
            BoardGalleryTestActions.Select( host.Window, "blackboard" );
            Assert.True( host.Find<TextBox>( BoardsNames.Template( -1, BoardsNames.Name ) ).IsReadOnly );
            var menu = BoardGalleryTestActions.Menu( host.Window, "blackboard" );
            Assert.DoesNotContain( menu.Items.OfType<MenuItem>( ), item => Equals( item.Header, "Delete…" ) );
            menu.Hide( );
            host.Click( BoardsNames.Customise );
            var created = host.Document.Config.Boards.Templates[^1];
            Assert.Equal( ("blackboard", "#0c0d10", "plain", true), (created.Id, created.Color, created.Paper, created.PenContrast) );
            menu = BoardGalleryTestActions.Menu( host.Window, "blackboard" );
            Assert.DoesNotContain( menu.Items.OfType<MenuItem>( ), item => Equals( item.Header, "Delete…" ) );
            Assert.Contains( menu.Items.OfType<MenuItem>( ), item => Equals( item.Header, "Reset to built-in" ) );
            menu.Hide( );
            host.Type( BoardsNames.Template( 2, BoardsNames.Name ), "Night" );
            host.Click( BoardsNames.Customise );
            Assert.DoesNotContain( host.Document.Config.Boards.Templates, template => template.Id == "blackboard" );
            Assert.True( host.Exists( BoardsNames.Removed ) );
            host.Click( BoardsNames.Undo );
            Assert.Equal( "Night", host.Document.Config.Boards.Templates[^1].Name );
            await Task.CompletedTask;
        }, section: ConfiguratorSections.Boards, initialConfig: Seed );
    }

    [AvaloniaTheory]
    [InlineData( Key.Enter, PhysicalKey.Enter )]
    [InlineData( Key.Space, PhysicalKey.Space )]
    public async Task KeyboardReachesCardsMenusAndTheEditorAndActivatesACard( Key key, PhysicalKey physical )
    {
        await PresetsTestHost.Run( async host =>
        {
            var select = host.Find<Button>( BoardsNames.GalleryPart( "notes", BoardsNames.Select ) );
            Assert.True( select.Focus( NavigationMethod.Tab ) );
            host.Window.KeyPress( key, RawInputModifiers.None, physical, null );
            host.Window.KeyRelease( key, RawInputModifiers.None, physical, null );
            Assert.Same( CompanionTheme.Brushes.Accent, host.Find<Border>( BoardsNames.GalleryPart( "notes", BoardsNames.Card ) ).BorderBrush );
            host.Window.KeyPress( Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null );
            Assert.Equal( BoardsNames.GalleryPart( "notes", BoardsNames.Menu ), Focused( host )?.Name );
            host.Window.KeyPress( Key.Tab, RawInputModifiers.Shift, PhysicalKey.Tab, null );
            Assert.Same( select, Focused( host ) );
            BoardGalleryTestActions.Invoke( host.Window, "notes", BoardsNames.Edit );
            Assert.Equal( BoardsNames.Template( 1, BoardsNames.Name ), Focused( host )?.Name );
            await Task.CompletedTask;
        }, section: ConfiguratorSections.Boards, initialConfig: Seed );
    }

    private static Control? Focused( PresetsTestHost host ) => host.Window.FocusManager!.GetFocusedElement( ) as Control;

    private static async Task Settle( PresetsTestHost host )
    {
        host.Window.UpdateLayout( );
        await AboutWindowTests.Settle( );
        host.Window.UpdateLayout( );
        await AboutWindowTests.Settle( );
    }

    private static byte[] Bytes( StylePreviewImage image )
    {
        var bitmap = Assert.IsType<Avalonia.Media.Imaging.WriteableBitmap>( image.Source );
        using var pixels = bitmap.Lock( );
        var bytes = new byte[pixels.RowBytes * pixels.Size.Height];
        System.Runtime.InteropServices.Marshal.Copy( pixels.Address, bytes, 0, bytes.Length );

        return bytes;
    }
}
