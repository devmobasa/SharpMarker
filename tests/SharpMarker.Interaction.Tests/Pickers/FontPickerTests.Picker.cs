using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class FontPickerTests
{
    [Fact]
    public void AGroupWithTextAndOtherObjectsChangesOnlyItsTextAndRespectsGroupLocks( )
    {
        var s = TextAndNote( )
            .Command( CommandNames.EnterRectangleMode )
            .Press( 600, 300 )
            .Move( 680, 350 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.GroupSelection );

        var rectangle = s.Scene.Shapes[^1];
        var undo = s.UndoCount;
        s.Command( CommandNames.SetFontFamily, "Serif" );
        Assert.Equal( rectangle, s.Scene.Shapes[^1] );
        Assert.All( s.Scene.Shapes.Take( 2 ), shape => Assert.Equal( "Serif", (( TextShape ) shape).TextStyle.Family ) );
        Assert.Equal( undo + 1, s.UndoCount );
        s.Command( CommandNames.LockSelection );
        var locked = s.Scene;
        s.Command( CommandNames.SetFontFamily, "Monospace" );
        Assert.Equal( locked, s.Scene );
        Assert.Contains( "locked", s.App.State.Notices.Text, StringComparison.OrdinalIgnoreCase );
    }

    [Fact]
    public void ChoosingTheSameFamilyWithoutCaseCreatesNoHistoryAndAllLockedTextStaysUntouched( )
    {
        var s = TextAndNote( );
        s.Command( CommandNames.SetSelectionRotation, 33f );
        var undo = s.UndoCount;
        s.Command( CommandNames.SetFontFamily, "sans" );
        Assert.Equal( undo, s.UndoCount );
        s.Command( CommandNames.LockSelection );
        var locked = s.Scene;
        undo = s.UndoCount;
        s.Command( CommandNames.SetFontFamily, "Serif" );
        Assert.Equal( locked, s.Scene );
        Assert.Equal( undo, s.UndoCount );
        Assert.Equal( "Serif", s.Session.Tools.Text.Family );
        Assert.Contains( "locked", s.App.State.Notices.Text, StringComparison.OrdinalIgnoreCase );
    }

    [Fact]
    public void LoadingEmptyAndUnavailableCataloguesAndMissingChoicesHaveVisibleSafeOutcomes( )
    {
        var s = Scenario.Start( );
        s
            .Command( CommandNames.CycleFontFamily )
            .Command( CommandNames.OpenFontPicker );

        Assert.Contains( "Loading installed fonts", s.DisplayText( ), StringComparison.Ordinal );
        s.App.ConfigureFonts( new( [], "Catalogue test failure" ) );
        Assert.Contains( "Catalogue test failure", s.DisplayText( ), StringComparison.Ordinal );
        s
            .Key( TestKeys.Escape )
            .Command( CommandNames.SetFontFamily, "Missing family" );

        Assert.Equal( "Sans", s.Session.Tools.Text.Family );
        Assert.Contains( "unavailable; using Sans", s.App.State.Notices.Text, StringComparison.Ordinal );
        s.Command( CommandNames.SetFontFamily, " " );
        Assert.Contains( "Choose a font", s.App.State.Notices.Text, StringComparison.Ordinal );

        var empty = Start( new AppConfig { Drawing = new( ) { FontCycle = [] } } );
        empty.Command( CommandNames.CycleFontFamily );
        Assert.Equal( "No fonts configured to cycle through", empty.App.State.Notices.Text );
        var unknown = Start( new AppConfig { Drawing = new( ) { FontCycle = ["Missing"] } } );
        unknown.Command( CommandNames.CycleFontFamily );
        Assert.Contains( "No configured cycle fonts", unknown.App.State.Notices.Text, StringComparison.Ordinal );
        var partial = Start( new AppConfig { Drawing = new( ) { FontCycle = ["Missing", "Serif"] } } );
        partial.Command( CommandNames.CycleFontFamily );
        Assert.Equal( "Serif", partial.Session.Tools.Text.Family );
        Assert.Contains( "skipped", partial.App.State.Notices.Text, StringComparison.Ordinal );
    }

    [Fact]
    public void PickerFiltersPreviewsInTheirOwnFaceAcceptsWithEnterAndKeepsRecentChoicesFirst( )
    {
        var s = Start( );
        s
            .Command( CommandNames.OpenFontPicker )
            .Text( "code face" );

        var row = Assert.Single( Rows( s ) );
        Assert.Equal( "Code Face", (( WidgetVisual ) row.Payload).FontFamily );
        s.Key( TestKeys.Enter );
        Assert.DoesNotContain( "fonts", s.Surfaces );
        Assert.Equal( "Code Face", s.Session.Tools.Text.Family );
        s.Command( CommandNames.OpenFontPicker );
        var recent = ( WidgetVisual ) Rows( s )[0].Payload;
        Assert.Equal( "Code Face", recent.FontFamily );
        Assert.Equal( "Recent", recent.Detail );
        s.Key( TestKeys.Tab );
        Assert.All( Rows( s ), node => Assert.Contains( (( WidgetVisual ) node.Payload).FontFamily, new[] { "Code Face", "Monospace" } ) );
        s.Key( TestKeys.Escape );
        Assert.Equal( "Code Face", s.Session.Tools.Text.Family );
    }

    [Fact]
    public void PickerNoMatchesWheelNavigationCancelAndLateCatalogueDoNotChangeTheDocument( )
    {
        var s = Scenario.Start( );
        s.Command( CommandNames.OpenFontPicker );
        s.App.ConfigureFonts( new( [new( "Late Face" )] ) );
        s
            .Text( "no match" )
            .Move( 400, 200 )
            .Scroll( -3 )
            .Key( TestKeys.PageDown )
            .Key( TestKeys.End )
            .Key( TestKeys.Enter );

        Assert.Contains( "fonts", s.Surfaces );
        Assert.Empty( Rows( s ) );
        s
            .Key( TestKeys.CtrlU )
            .Key( TestKeys.Home )
            .Key( TestKeys.ArrowDown )
            .Key( TestKeys.PageDown )
            .Key( TestKeys.End )
            .Key( TestKeys.PageUp )
            .Key( TestKeys.Escape );

        Assert.DoesNotContain( "fonts", s.Surfaces );
        Assert.Equal( "Sans", s.Session.Tools.Text.Family );
        Assert.Equal( 0, s.UndoCount );
    }

    [Fact]
    public void AFamilyChangeDuringTypingBelongsToTheSingleTextCommit( )
    {
        var s = Start( );
        s
            .Command( CommandNames.EnterTextMode )
            .Press( 300, 300 )
            .Release( )
            .Text( "hello" );

        s
            .Command( CommandNames.OpenFontPicker )
            .Text( "Code Face" )
            .Key( TestKeys.Enter );

        Assert.Contains( TestSurfaceNames.Text, s.Surfaces );
        Assert.Equal( "Code Face", Assert.IsType<TextShape>( s.App.Widgets.TypedShape )
            .TextStyle.Family );

        Assert.Equal( 0, s.UndoCount );
        s.Key( TestKeys.Enter );
        Assert.Equal( "Code Face", Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) )
            .TextStyle.Family );

        Assert.Equal( 1, s.UndoCount );
        s.Command( CommandNames.Undo );
        Assert.Empty( s.Scene.Shapes );
    }

    [Fact]
    public void RecentFamiliesAreBoundedAndReusingOneMovesItToTheFrontWithoutRepeatingIt( )
    {
        var s = Start( );
        var families = Enumerable
            .Range( 0, 12 )
            .Select( index => new FontFamily( "Face " + index ) )
            .ToArray( );

        s.App.ConfigureFonts( new( families ) );
        foreach ( var family in families )
        {
            s.Command( CommandNames.SetFontFamily, family.Name );
        }

        s
            .Command( CommandNames.SetFontFamily, "face 6" )
            .Command( CommandNames.OpenFontPicker );

        var recent = Rows( s )
            .Select( node => ( WidgetVisual ) node.Payload )
            .Where( row => row.Detail == "Recent" )
            .ToArray( );

        Assert.Equal( 8, recent.Length );
        Assert.Equal( "Face 6", recent[0].FontFamily );
        Assert.Equal( 8, recent
            .Select( row => row.FontFamily )
            .Distinct( )
            .Count( ) );
    }

    [Fact]
    public void PageNavigationAndWheelChooseTheFamilyTheyShowAndMismatchedPressReleaseDoesNotApply( )
    {
        var s = Start( );
        s.App.ConfigureFonts( new( Enumerable
            .Range( 0, 24 )
            .Select( index => new FontFamily( "A" + index.ToString( "D2" ) ) ) ) );

        s
            .Command( CommandNames.OpenFontPicker )
            .Key( TestKeys.Home )
            .Key( TestKeys.PageDown )
            .Key( TestKeys.Enter );

        Assert.Equal( "A09", s.Session.Tools.Text.Family );
        s.Command( CommandNames.OpenFontPicker );
        var rows = Rows( s );
        Assert.True( Assert.IsType<WidgetVisual>( rows[0].Payload ).Checked );
        s
            .Press( rows[0].Bounds.Center.X, rows[0].Bounds.Center.Y )
            .Move( rows[1].Bounds.Center.X, rows[1].Bounds.Center.Y )
            .Release( );

        Assert.Contains( "fonts", s.Surfaces );
        Assert.Equal( "A09", s.Session.Tools.Text.Family );
        s
            .Key( TestKeys.End )
            .Key( TestKeys.ArrowUp )
            .Key( TestKeys.Enter );

        Assert.Equal( "Sans", s.Session.Tools.Text.Family );
        s
            .Command( CommandNames.OpenFontPicker )
            .Key( TestKeys.Home )
            .Move( 400, 200 )
            .Scroll( -1 )
            .Key( TestKeys.Enter );

        Assert.Equal( "A01", s.Session.Tools.Text.Family );
    }

    [Fact]
    public void TextToolbarAndPropertiesOpenTheSameExclusivePickerAndPointerAppliesOneFamily( )
    {
        var s = Start( );
        s.Command( CommandNames.EnterTextMode );
        var button = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:font-family" );

        s
            .Press( button.Bounds.Center.X, button.Bounds.Center.Y )
            .Release( );

        Assert.Contains( "fonts", s.Surfaces );
        var row = Rows( s )
            .First( node => (( WidgetVisual ) node.Payload).FontFamily == "Code Face" );

        s
            .Press( row.Bounds.Center.X, row.Bounds.Center.Y )
            .Release( );

        Assert.Equal( "Code Face", s.Session.Tools.Text.Family );
        s
            .Press( 300, 300 )
            .Release( )
            .Text( "hello" )
            .Key( TestKeys.Enter )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.OpenSelectionProperties );

        var property = s
            .App.Build( )
            .Single( node => node.Key.Owner == "properties:open_font_picker" );

        s
            .Press( property.Bounds.Center.X, property.Bounds.Center.Y )
            .Release( );

        Assert.Contains( "fonts", s.Surfaces );
        Assert.DoesNotContain( TestSurfaceNames.Properties, s.Surfaces );
    }

    [Fact]
    public void NarrowTextStyleKeepsTheFamilyInMoreStylesAndThePickerFitsTheOutput( )
    {
        var s = Scenario.Start( size: new( 400, 600 ) );
        s.App.ConfigureFonts( new( [] ) );
        s.Command( CommandNames.EnterTextMode );
        var more = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:style-more" );

        s
            .Press( more.Bounds.Center.X, more.Bounds.Center.Y )
            .Release( );

        var family = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar-popup:font-family" );

        s
            .Press( family.Bounds.Center.X, family.Bounds.Center.Y )
            .Release( );

        Assert.Contains( "fonts", s.Surfaces );
        Assert.DoesNotContain( TestSurfaceNames.ToolbarPopup, s.Surfaces );
        Assert.All( s
            .App.Build( )
            .Where( node => node.Key.Owner.StartsWith( "fonts:", StringComparison.Ordinal ) ), node =>
        {
            Assert.InRange( node.Bounds.Left, 0, 400 );
            Assert.InRange( node.Bounds.Right, 0, 400 );
            Assert.InRange( node.Bounds.Top, 0, 600 );
            Assert.InRange( node.Bounds.Bottom, 0, 600 );
        } );
    }

    private static Scenario Start( AppConfig? config = null )
    {
        var s = Scenario.Start( config );
        s.App.ConfigureFonts( new( [new( "Code Face", true ), new( "Outside" )] ) );

        return s;
    }

    private static Scenario TextAndNote( )
    {
        var s = Start( );
        s
            .Command( CommandNames.EnterTextMode )
            .Press( 300, 300 )
            .Release( )
            .Text( "text" )
            .Key( TestKeys.Enter );

        s
            .Command( CommandNames.EnterStickyNoteMode )
            .Press( 500, 400 )
            .Release( )
            .Text( "note" )
            .Key( TestKeys.Enter );

        return s
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );
    }

    private static DisplayNode[] Rows( Scenario s ) => s
        .App.Build( )
        .Where( node => node.Key.Owner == "fonts:row" )
        .ToArray( );
}
