using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;

namespace SharpMarker.Configurator;

/// <summary>
/// The Settings window's own sizes and the parts of its look that depend on Wayscriber: the control column, the sidebar, the
/// position slots and the captions Fluent's templates show in the window's language. Controls, colours and type come from the
/// companion windows' Tessera kit, which <see cref="EditorWindow"/> installs once.
/// </summary>
internal static partial class SettingsTheme
{
    internal const double SidebarWidth = 216;

    /// <summary>Every setting's control sits in a column of this width at the right of its row.</summary>
    internal const double ControlWidth = 240;

    /// <summary>Fields, choices and buttons in a row share the kit's control height.</summary>
    internal static double ControlHeight => CompanionTheme.Metrics.ControlHeight;

    /// <summary>Gives <paramref name="window"/> the scroll bar and text menu captions in its language; called again after a language change.</summary>
    internal static void ApplyText( Window window, ControlsText text )
    {
        ApplyScrollBarText( window, text );
        ApplyTextFlyoutText( window, text );
    }

    /// <summary>
    /// Replaces the styles of <paramref name="window"/> after a language change: the kit's styles for the controls Fluent draws, then the
    /// captions in the new language. Clearing alone would leave rebuilt choices and spinners without the kit's look.
    /// </summary>
    internal static void Restyle( Window window, ControlsText text )
    {
        window.Styles.Clear( );
        foreach ( var style in CompanionTheme.Kit.CreateStyles( ) )
        {
            window.Styles.Add( style );
        }

        ApplyText( window, text );
    }

    private static ContentPresenter Presenter( ContentControl control ) => new( )
    {
        Name = ProtocolNames.PARTContentPresenter,
        [!ContentPresenter.ContentProperty] = control[!ContentControl.ContentProperty],
        [!ContentPresenter.ContentTemplateProperty] = control[!ContentControl.ContentTemplateProperty],
        [!ContentPresenter.PaddingProperty] = control[!TemplatedControl.PaddingProperty],
        [!ContentPresenter.HorizontalContentAlignmentProperty] = control[!ContentControl.HorizontalContentAlignmentProperty],
        [!ContentPresenter.VerticalContentAlignmentProperty] = control[!ContentControl.VerticalContentAlignmentProperty],
        [!ContentPresenter.ForegroundProperty] = control[!TemplatedControl.ForegroundProperty]
    };

    private static Border Face( TemplatedControl control, Control child ) => new( )
    {
        Name = ProtocolNames.PARTFace,
        Child = child,
        [!Border.BackgroundProperty] = control[!TemplatedControl.BackgroundProperty],
        [!Border.CornerRadiusProperty] = control[!TemplatedControl.CornerRadiusProperty]
    };
}
