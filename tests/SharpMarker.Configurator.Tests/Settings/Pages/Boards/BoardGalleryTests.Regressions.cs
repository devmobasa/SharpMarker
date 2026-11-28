using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed partial class BoardGalleryTests
{
    [AvaloniaFact]
    public async Task TypingWhileDeleteIsOpenKeepsBothCharactersAndTheNameFocus( )
    {
        await PresetsTestHost.Run( async host =>
        {
            BoardGalleryTestActions.Select( host.Window, "notes" );
            BoardGalleryTestActions.Invoke( host.Window, "notes", BoardsNames.Remove );
            var name = host.Find<TextBox>( BoardsNames.Template( 1, BoardsNames.Name ) );
            PageScroll.BringIntoView( name );
            await Settle( host );
            var point = name.TranslatePoint( new Point( name.Bounds.Width / 2, name.Bounds.Height / 2 ), host.Window )!.Value;
            host.Window.MouseDown( point, MouseButton.Left );
            host.Window.MouseUp( point, MouseButton.Left );
            Assert.Same( name, Focused( host ) );
            host.Window.KeyPress( Key.End, RawInputModifiers.None, PhysicalKey.End, null );
            host.Window.KeyTextInput( "A" );
            host.Window.KeyTextInput( "B" );

            Assert.Equal( "NotesAB", host.Document.Config.Boards.Templates[1].Name );
            Assert.Same( name, Focused( host ) );
            Assert.False( host.Find<TextBlock>( BoardsNames.GalleryPart( "notes", BoardsNames.Remove ) + ConfirmAction.QuestionSuffix ).IsEffectivelyVisible );
        }, section: ConfiguratorSections.Boards, initialConfig: Seed );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task NewAndDuplicateKeepTheFocusedNameInsideTheDefaultViewport( bool duplicate )
    {
        await PresetsTestHost.Run( async host =>
        {
            ManualSpotlightClock.Attach( host.Window );
            Assert.Equal( 960, host.Window.Width );
            Assert.Equal( 872, host.Window.Height );
            if ( duplicate )
            {
                BoardGalleryTestActions.Invoke( host.Window, "notes", BoardsNames.Duplicate );
            }
            else
            {
                host.Click( BoardsNames.AddTemplate );
            }

            await Settle( host );
            var name = host.Find<TextBox>( BoardsNames.Template( 2, BoardsNames.Name ) );
            var viewport = name
                .GetVisualAncestors( )
                .OfType<ScrollContentPresenter>( )
                .First( );
            var origin = name.TranslatePoint( default, viewport )!.Value;
            Assert.Same( name, Focused( host ) );
            Assert.True( new Rect( viewport.Bounds.Size ).Contains( new Rect( origin, name.Bounds.Size ) ), $"Name {origin}, viewport {viewport.Bounds}" );
            var id = host.Document.Config.Boards.Templates[2].Id;
            Assert.True( RowSpotlight.IsShown( host.Find<Border>( BoardsNames.GalleryPart( id, BoardsNames.Card ) ) ) );
        }, section: ConfiguratorSections.Boards, initialConfig: Seed );
    }
}
