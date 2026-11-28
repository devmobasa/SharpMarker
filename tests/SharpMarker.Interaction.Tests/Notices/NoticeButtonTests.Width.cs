using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// A toast is as wide as its message and buttons, so the message sits by the buttons it offers, up to the 480 px it always took. Its right
/// end, and so its buttons, stay where they were.
/// </summary>
public sealed partial class NoticeButtonTests
{
    private const float OutputWidth = 1280;

    /// <summary>The widest a toast stands: the right end of the status band, as before.</summary>
    private const float WidestToast = 480;

    /// <summary>The room the toast keeps on the output's right edge.</summary>
    private const float ToastMargin = 8;

    /// <summary>The padding a left-aligned label keeps clear at each end of its text.</summary>
    private const float LabelPadding = 8;

    [Fact]
    public void AShortMessageBringsTheToastInToItsButtons( )
    {
        var s = Scenario.Start( size: new( OutputWidth, 800 ) );
        s.App.OfferSettings( "The context menu is off", ConfiguratorFieldTarget.ContextMenu );

        var toast = Node( s, "result-settings" );
        var message = Node( s, "result-settings:label" );
        var button = Node( s, "result-settings:settings" );
        var text = new TestTextLayout( ).Layout( "The context menu is off", new( FontNames.Sans, 13 ), null ).Size.Width;

        Assert.True( toast.Width < WidestToast, "The toast hugs its message: " + toast.Width );
        Assert.Equal( MathF.Ceiling( text ) + 2 * LabelPadding, message.Width );
        Assert.Equal( OutputWidth - ToastMargin, toast.Right );
        Assert.True( button.Right < toast.Right && button.Left > message.Right );
    }

    [Fact]
    public void ALongMessageKeepsTheWidestToast( )
    {
        var s = Scenario.Start( size: new( OutputWidth, 800 ) );
        s.App.OfferSettings( string.Join( ' ', Enumerable.Repeat( "The context menu is off", 6 ) ), ConfiguratorFieldTarget.ContextMenu );

        var toast = Node( s, "result-settings" );

        Assert.Equal( WidestToast, toast.Width );
        Assert.Equal( OutputWidth - ToastMargin, toast.Right );
    }
}
