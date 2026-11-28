using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class FontInteractionMatrixTests
{
    public enum Route
    {
        Picker, Set, Next, Previous, Repeat, Preset, NextPreset, RestorePreset, SelectionPreset,
        NextKey, PreviousKey, RepeatKey, PresetKey, Configuration, PropertyFamily, SameFamilyPreset
    }

    private static readonly Guid PresetId = Guid.Parse( "f14a7218-94fe-47c2-b370-30a229928a31" );

    private sealed record ActiveCase(
        Action<Scenario> Begin,
        bool Refuse = false,
        bool Text = false,
        bool OwnsKeys = false,
        string? Surface = null,
        bool Captured = false,
        string RestoredPresetFamily = "Serif",
        Func<Scenario, StyleEditSession>? Edit = null );

    private static readonly IReadOnlyDictionary<string, ActiveCase> Interactions = Cases( );

    public static IEnumerable<object[]> Matrix( ) => Interactions.Keys.SelectMany( state => Enum
        .GetValues<Route>( )
        .Select( route => new object[] { state, route } ) );

    [Theory]
    [MemberData( nameof( Matrix ) )]
    public void EveryFontRouteRespectsTheCurrentInteraction( string state, Route route )
    {
        var active = Interactions[state];
        StyleEditSession? previewEdit = null;
        var s = Prepare( state, route, previewed: edit => previewEdit = edit );
        if ( active.Surface is { } surface )
        {
            Assert.Contains( surface, s.Surfaces );
        }

        if ( active.Captured )
        {
            Assert.NotNull( s.App.Router.Captured );
        }

        var session = s.Session;
        var preview = s.App.State.HasPreview;
        var previewTools = s.App.State.PreviewTools;
        var capture = s.App.Router.Captured;
        var selection = s.App.State.Selection;
        var surfaces = s.App.State.Surfaces.Items.ToArray( );
        var draft = s.App.Widgets.TypedShape;
        var text = s.App.Router.TextInput;
        var fonts = Families( s );
        var composition = s
            .App.Build( )
            .Any( node => node.Payload is TextSelectionVisual { Underline: true } );

        var refused = active.Refuse || active.Text && route is Route.Repeat or Route.Preset or Route.NextPreset or Route.RestorePreset;
        var keyOwned = IsKey( route ) &&
                       (active.OwnsKeys ||
                        active.Text && route != Route.PreviousKey ||
                        state == "help" && route is Route.NextKey or Route.RepeatKey or Route.PresetKey);

        Invoke( s, route );

        if ( route is Route.SelectionPreset or Route.PropertyFamily or Route.SameFamilyPreset )
        {
            Assert.Equal( fonts, Families( s ) );

            return;
        }

        if ( route == Route.Configuration )
        {
            Assert.Equal( "Monospace", s.Session.Tools.Text.Family );
            Assert.Equal( session.Document, s.Session.Document );
            Assert.Equal( (draft as TextShape)?.Text, (s.App.Widgets.TypedShape as TextShape)?.Text );
            Assert.Equal( (draft as TextShape)?.TextStyle.Family, (s.App.Widgets.TypedShape as TextShape)?.TextStyle.Family );
            Assert.False( previewEdit?.IsActive ?? false );
            ReleaseButtons( s );
            if ( s.App.Widgets.TypedShape is not null )
            {
                s
                    .Send( new TextPreedit( 0, "", 0, 0 ) )
                    .Key( TestKeys.Enter );
            }

            Assert.Equal( "Monospace", s.Session.Tools.Text.Family );

            return;
        }

        if ( keyOwned )
        {
            Assert.Same( session, s.Session );
            Assert.Equal( fonts, Families( s ) );
            Assert.Equal( (draft as TextShape)?.TextStyle.Family, (s.App.Widgets.TypedShape as TextShape)?.TextStyle.Family );

            return;
        }

        if ( refused )
        {
            Assert.Same( session, s.Session );
            Assert.Equal( preview, s.App.State.HasPreview );
            Assert.Same( previewTools, s.App.State.PreviewTools );
            Assert.Equal( capture, s.App.Router.Captured );
            Assert.Equal( selection, s.App.State.Selection );
            Assert.Equal( surfaces, s.App.State.Surfaces.Items );
            Assert.Equal( draft, s.App.Widgets.TypedShape );
            Assert.Equal( text, s.App.Router.TextInput );
            Assert.True( previewEdit?.IsActive ?? true );
            Assert.Equal( composition, s
                .App.Build( )
                .Any( node => node.Payload is TextSelectionVisual { Underline: true } ) );

            return;
        }

        Assert.Equal( selection, s.App.State.Selection );
        AssertApplied( s, route, active, session, (draft, composition) );
    }

    [Theory]
    [InlineData( CommandNames.CycleFontFamily, TestKeys.ShiftT, false )]
    [InlineData( CommandNames.CycleFontFamily, TestKeys.ShiftT, true )]
    [InlineData( CommandNames.CycleFontFamilyPrevious, TestKeys.CtrlAltJ, false )]
    [InlineData( CommandNames.CycleFontFamilyPrevious, TestKeys.CtrlAltJ, true )]
    public void BendCyclingKeepsCaptureUntilTheUserCancelsOrReleases( string command, string key, bool release )
    {
        var s = Prepare( "bend", Route.Set );
        var before = s.Scene;
        var history = s.UndoCount;
        var capture = s.App.Router.Captured;
        s.Key( key );
        Assert.Equal( RefusalReason.Busy, s.App.Availability( command )
            .Reason );

        Assert.Equal( "Finish the pointer interaction first", s.App.State.Notices.Text );
        Assert.Equal( capture, s.App.Router.Captured );
        Assert.Equal( before, s.Scene );
        Assert.Equal( history, s.UndoCount );
        if ( release )
        {
            s.Release( );
            Assert.NotEqual( before, s.Scene );
            Assert.Equal( history + 1, s.UndoCount );
            s.Command( CommandNames.Undo );
        }
        else
        {
            s
                .Key( TestKeys.Escape )
                .Release( );
        }

        Assert.Equal( before, s.Scene );
        Assert.Equal( history, s.UndoCount );
        Assert.Equal( "Serif", s.Session.Tools.Text.Family );
    }

    private static bool IsKey( Route route ) => route is Route.NextKey or Route.PreviousKey or Route.RepeatKey or Route.PresetKey;

    private static string[] Families( Scenario s ) =>
    [
        s.Session.Tools.Text.Family,
        .. s
            .Scene.Shapes.OfType<TextShape>( )
            .Select( shape => shape.TextStyle.Family )
    ];

    private static void Invoke( Scenario s, Route route )
    {
        switch ( route )
        {
            case Route.Picker:
                if ( !s.Surfaces.Contains( "fonts" ) )
                {
                    s.Command( CommandNames.OpenFontPicker );
                }

                if ( s.Surfaces.Contains( "fonts" ) )
                {
                    s
                        .Key( TestKeys.CtrlU )
                        .Text( "Monospace" )
                        .Key( TestKeys.Enter );
                }

                break;
            case Route.Set:
                s.Command( CommandNames.SetFontFamily, "Monospace" );

                break;
            case Route.Next:
                s.Command( CommandNames.CycleFontFamily );

                break;
            case Route.Previous:
                s.Command( CommandNames.CycleFontFamilyPrevious );

                break;
            case Route.Repeat:
                s.Command( CommandNames.RepeatLastObjectAction );

                break;
            case Route.Preset:
            case Route.RestorePreset:
                s.Command( CommandNames.ChooseStylePreset, PresetId );

                break;
            case Route.NextPreset:
                s.Command( CommandNames.ChooseStylePreset );

                break;
            case Route.SelectionPreset:
                s.Command( CommandNames.ApplyStylePreset, Preset( s ) );

                break;
            case Route.NextKey:
                s.Key( TestKeys.ShiftT, text: "T" );

                break;
            case Route.PreviousKey:
                s.Key( TestKeys.CtrlAltJ );

                break;
            case Route.RepeatKey:
                s.Key( TestKeys.CtrlR );

                break;
            case Route.PresetKey:
                s.Key( TestKeys.CtrlAltY );

                break;
            case Route.Configuration:
                s.App.ApplyConfiguration( s.App.State.Config with { Drawing = s.App.State.Config.Drawing with { FontFamily = "Monospace" } } );

                break;
            case Route.PropertyFamily:
                var edit = s.App.BeginStyleEdit( );
                Assert.False( edit?.Preview( "fontFamily", new PropertyValue.Text( "Monospace" ) ) ?? false );
                edit?.Commit( );

                break;
            case Route.SameFamilyPreset:
                var same = Preset( s ) with { Text = s.Session.Tools.Text };
                s.App.ConfigureStyles( [same], s.App.State.StyleLibrary.Palettes );
                s.Command( CommandNames.ChooseStylePreset, PresetId );

                break;
        }
    }

    private static void AssertApplied( Scenario s, Route route, ActiveCase active, Session before, (Shape? Shape, bool Composition) editor )
    {
        if ( route is Route.Repeat or Route.RepeatKey )
        {
            var targets = before
                .Document.Active.Shapes.OfType<TextShape>( )
                .Where( shape => s.App.State.Selection.Contains( shape.Id ) )
                .ToArray( );

            if ( targets.Length == 0 )
            {
                Assert.Same( before, s.Session );

                return;
            }

            Assert.All( s
                .Scene.Shapes.OfType<TextShape>( )
                .Where( shape => s.App.State.Selection.Contains( shape.Id ) ), shape => Assert.Equal( "Serif", shape.TextStyle.Family ) );

            AssertSelectionHistory( s, before, "Serif" );
        }
        else
        {
            var current = (editor.Shape as TextShape)?.TextStyle.Family ??
                          before
                              .Document.Active.Shapes.OfType<TextShape>( )
                              .FirstOrDefault( shape => s.App.State.Selection.Contains( shape.Id ) )
                              ?.TextStyle.Family ??
                          before.Tools.Text.Family;

            var expected = route switch
            {
                Route.Next or Route.NextKey => current == "Serif" ? "Sans" : "Monospace",
                Route.Previous or Route.PreviousKey => current == "Sans" ? "Serif" : "Monospace",
                Route.RestorePreset => active.RestoredPresetFamily,
                _ => "Monospace"
            };

            Assert.Equal( expected, s.Session.Tools.Text.Family );
            if ( active.Text )
            {
                var typed = Assert.IsType<TextShape>( s.App.Widgets.TypedShape );
                Assert.Equal( expected, typed.TextStyle.Family );
                Assert.Equal( (( TextShape ) editor.Shape!).Text, typed.Text );
                Assert.Equal( before.Document, s.Session.Document );
                Assert.Equal( editor.Composition, s
                    .App.Build( )
                    .Any( node => node.Payload is TextSelectionVisual { Underline: true } ) );

                s
                    .Send( new TextPreedit( 0, "", 0, 0 ) )
                    .Key( TestKeys.Enter );

                Assert.Equal( expected, Assert.IsType<TextShape>( s.Scene.Shapes[^1] )
                    .TextStyle.Family );

                Assert.Equal( before.Histories[before.Document.Active.Id].Undo.Length + 1, s.UndoCount );
            }
            else if ( route is Route.Preset or Route.NextPreset or Route.RestorePreset or Route.PresetKey )
            {
                Assert.Same( before.Document, s.Session.Document );
            }
            else
            {
                AssertSelectionHistory( s, before, expected );
            }
        }
    }

    private static void AssertSelectionHistory( Scenario s, Session before, string family )
    {
        var targets = before
            .Document.Active.Shapes.OfType<TextShape>( )
            .Where( shape => s.App.State.Selection.Contains( shape.Id ) )
            .ToArray( );

        var changed = targets.Any( shape => !string.Equals( family, shape.TextStyle.Family, StringComparison.OrdinalIgnoreCase ) );
        Assert.All( s
            .Scene.Shapes.OfType<TextShape>( )
            .Where( shape => s.App.State.Selection.Contains( shape.Id ) ), shape => Assert.Equal( family, shape.TextStyle.Family ) );

        Assert.Equal( before.Histories[before.Document.Active.Id].Undo.Length + (changed ? 1 : 0), s.UndoCount );
        if ( !changed )
        {
            return;
        }

        var after = s.Scene;
        var defaults = s.Session.Tools.Text.Family;
        s.Command( CommandNames.Undo );
        Assert.Equal( before.Document.Active, s.Scene );
        Assert.Equal( defaults, s.Session.Tools.Text.Family );
        s.Command( CommandNames.Redo );
        Assert.Equal( after, s.Scene );
        Assert.Equal( defaults, s.Session.Tools.Text.Family );
    }

    private static ToolPreset Preset( Scenario s ) => new( PresetId, "Matrix font", Tool.Text,
        s.Session.Tools.StyleFor( Tool.Text ) with { Stroke = new( 20, 80, 200 ) }, s.Session.Tools.Text with { Family = "Monospace" } );
}
