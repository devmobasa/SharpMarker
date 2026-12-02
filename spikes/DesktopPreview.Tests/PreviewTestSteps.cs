using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview.Tests;

/// <summary>Steps several preview test classes take: showing the panel, starting text, and picking a capture region.</summary>
internal static class PreviewTestSteps
{
    /// <summary>Shows the panel and lets its first layout and frame requests run.</summary>
    internal static void ShowPanel( PreviewPanel panel )
    {
        panel.Show( );
        EditingTestHost.Pump( );
    }

    /// <summary>Starts a text box at (160, 450) holding committed text and an uncommitted composition.</summary>
    internal static void BeginText( PreviewSession session )
    {
        session.Execute( CommandNames.EnterTextMode );
        session.Handle( new PointerButton( session.Now, new( 160, 450 ), MouseButton.Left, true, Modifiers.None ) );
        session.Handle( new PointerButton( session.Now, new( 160, 450 ), MouseButton.Left, false, Modifiers.None ) );
        session.Handle( new TextCommit( session.Now, "typed", 0, 0 ) );
        session.Handle( new TextPreedit( session.Now, "未確定", 3, 3 ) );
    }

    /// <summary>Region captures write into the test's folder, without drawings, with or without the review card.</summary>
    internal static void ConfigureRegionCapture( PreviewSession session, ExportTestDirectory files, bool review )
    {
        session.ApplyPreferences( session.Preferences with
        {
            Authored = session.Preferences.Authored with { Capture = files.Config with { RegionReview = review, IncludeDrawings = false } }
        } );
    }

    /// <summary>Drags a region from (100, 100) to (300, 250).</summary>
    internal static void ChooseRegion( PreviewSession session )
    {
        session.Handle( new PointerButton( session.Now, new( 100, 100 ), MouseButton.Left, true, Modifiers.None ) );
        session.Handle( new PointerMoved( session.Now, new( 300, 250 ), PointerButtons.Left, Modifiers.None ) );
        session.Handle( new PointerButton( session.Now, new( 300, 250 ), MouseButton.Left, false, Modifiers.None ) );
    }
}
