using System.Collections.Immutable;
using CsCheck;
using Wayscriber.Config;
using Wayscriber.Domain;
using Wayscriber.Domain.Kinds;
using Wayscriber.Interaction.Commands;
using Wayscriber.Interaction.Localization;
using Wayscriber.Interaction.Runtime.Core;
using Wayscriber.TestSupport;

namespace Wayscriber.Interaction.Tests;

/// <summary>
/// Differential tests comparing cached <see cref="SelectionSummaryCache"/> and <see cref="CommandAvailability"/> against an
/// uncached reference across random scenes, groups, locks and selections, plus a warm zero-allocation guard.
/// </summary>
public sealed class SelectionSummaryDifferentialTests( ITestOutputHelper output )
{
    private static readonly ShapeKindRegistry Kinds = KindCatalog.Create( );

    private static readonly CommandCatalog Catalog = new( new AppConfig( ), UiText.English.Commands, UiText.English.Drag );

    private static readonly Func<CommandDef, object?, Outcome> NotRun = static ( _, _ ) => Outcome.Ignored;

    private static readonly string[] CheckedCommands =
    [
        CommandNames.CopyShapes,
        CommandNames.CutShapes,
        CommandNames.DeleteSelected,
        CommandNames.DuplicateSelected,
        CommandNames.GroupSelection,
        CommandNames.UngroupSelection,
        CommandNames.LockSelection,
        CommandNames.UnlockSelection,
        CommandNames.EditSelectionText,
        CommandNames.AlignLeft,
        CommandNames.DistributeHorizontally,
        CommandNames.CropImage,
        CommandNames.ResetImageCrop,
        CommandNames.RetryImageObject,
        CommandNames.ApplyStylePreset,
        CommandNames.RepeatLastObjectAction
    ];

    private enum SampleKind
    {
        Rectangle, Text, Image, Stroke
    }

    private readonly record struct ShapeSpec( SampleKind Kind, bool Locked, int GroupSlot );

    private readonly record struct SelectionStep( int[] Indices, bool IncludeStale, bool DuplicateFirst, bool PresetSelected, bool RepeatAvailable );

    [Fact]
    public void CachedSelectionSummaryAndAvailabilityMatchUncachedReference( )
    {
        var shapeGen = Gen.Select( Gen.Enum<SampleKind>( ), Gen.Bool, Gen.Int[0, 4],
            ( kind, locked, group ) => new ShapeSpec( kind, locked, group ) );

        var stepGen = Gen.Select( Gen.Int[0, 11].Array[0, 8], Gen.Bool, Gen.Bool, Gen.Bool, Gen.Bool,
            ( indices, stale, duplicate, preset, repeat ) => new SelectionStep( indices, stale, duplicate, preset, repeat ) );

        Gen
            .Select( shapeGen.Array[0, 12], stepGen.Array[1, 6], ( specs, steps ) => (specs, steps) )
            .Sample( sample => VerifyRun( sample.specs, sample.steps ), iter: 120 );
    }

    [Fact]
    public void WarmAvailabilityChecksWithLargeSelectionAllocateNothing( )
    {
        var session = Session.Create( );
        var style = session.Tools.StyleFor( Tool.Rectangle );
        var shapes = Enumerable
            .Range( 0, 1_000 )
            .Select( index => ( Shape ) new RectangleShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( index * 20, 40 ), 0 ),
                Style = style,
                Size = new( 16, 16 ),
                Locked = index % 10 == 0
            } )
            .ToImmutableArray( );

        session = session with { Document = session.Document with { Scenes = [session.Document.Scenes[0] with { Shapes = shapes }] } };
        var s = Scenario.Start( new AppConfig { Boards = new( ) { AutoCreate = true } }, session: session );
        s.Command( CommandNames.EnterSelectMode ).Command( CommandNames.SelectAllObjects );

        var names = s
            .App.Commands.All.Select( command => command.Name )
            .ToArray( );

        CheckAll( s, names );
        var before = GC.GetAllocatedBytesForCurrentThread( );
        CheckAll( s, names );
        var bytes = GC.GetAllocatedBytesForCurrentThread( ) - before;

        output.WriteLine( $"{names.Length} checks with {s.App.State.Selection.Length} selected shapes: {bytes} bytes" );
        Assert.Equal( 0, bytes );
    }

    private static void CheckAll( Scenario s, string[] names )
    {
        foreach ( var name in names )
        {
            _ = s.App.Availability( name );
        }
    }

    private static void VerifyRun( ShapeSpec[] specs, SelectionStep[] steps )
    {
        var groups = Enumerable
            .Range( 0, 4 )
            .Select( _ => GroupId.New( ) )
            .ToArray( );

        var session = Session.Create( );
        var shapes = BuildShapes( specs, groups, session.Tools );
        var scene = session.Document.Active with { Shapes = shapes };
        session = session with { Document = session.Document with { Scenes = [scene] } };
        var cache = new SelectionSummaryCache( );

        foreach ( var step in steps )
        {
            var selection = BuildSelection( shapes, step );
            var actualSummary = cache.Get( scene, selection, Kinds );
            var expectedSummary = ReferenceSummary( scene, selection );
            Assert.Equal( expectedSummary, actualSummary );

            var secondSummary = cache.Get( scene, selection, Kinds );
            Assert.Same( actualSummary, secondSummary );

            var cachedContext = new CommandContext( session, selection, NotRun )
            {
                UiText = UiText.English,
                Kinds = Kinds,
                SelectionCache = cache,
                PresetSelected = step.PresetSelected,
                RepeatAvailable = step.RepeatAvailable
            };

            foreach ( var name in CheckedCommands )
            {
                var command = Catalog.Get( name );
                var actual = CommandAvailability.For( command, cachedContext );
                var expected = ReferenceAvailability( command, cachedContext );
                Assert.Equal( expected, actual );
            }
        }
    }

    private static ImmutableArray<Shape> BuildShapes( ShapeSpec[] specs, GroupId[] groups, ToolSettings tools )
    {
        var style = tools.StyleFor( Tool.Rectangle );
        var builder = ImmutableArray.CreateBuilder<Shape>( specs.Length );
        for ( var index = 0; index < specs.Length; index++ )
        {
            var spec = specs[index];
            GroupId? group = spec.GroupSlot == 0 ? null : groups[spec.GroupSlot - 1];
            Shape shape = spec.Kind switch
            {
                SampleKind.Text => new TextShape
                {
                    Id = ShapeId.New( ),
                    Placement = new( new( index * 20, 20 ), 0 ),
                    Style = style,
                    Text = "note",
                    TextStyle = tools.Text,
                    Locked = spec.Locked,
                    Group = group
                },
                SampleKind.Image => new ImageShape
                {
                    Id = ShapeId.New( ),
                    Placement = new( new( index * 20, 20 ), 0 ),
                    Style = style,
                    Asset = new( new string( 'a', 64 ) ),
                    Size = new( 32, 32 ),
                    Locked = spec.Locked,
                    Group = group
                },
                SampleKind.Stroke => new StrokeShape
                {
                    Id = ShapeId.New( ),
                    Placement = new( new( index * 20, 20 ), 0 ),
                    Style = style,
                    Points = [new( 0, 0 ), new( 12, 8 )],
                    Locked = spec.Locked,
                    Group = group
                },
                _ => new RectangleShape
                {
                    Id = ShapeId.New( ),
                    Placement = new( new( index * 20, 20 ), 0 ),
                    Style = style,
                    Size = new( 20, 20 ),
                    Locked = spec.Locked,
                    Group = group
                }
            };

            builder.Add( shape );
        }

        return builder.MoveToImmutable( );
    }

    private static ImmutableArray<ShapeId> BuildSelection( ImmutableArray<Shape> shapes, SelectionStep step )
    {
        var builder = ImmutableArray.CreateBuilder<ShapeId>( );
        foreach ( var raw in step.Indices )
        {
            if ( shapes.Length > 0 )
            {
                builder.Add( shapes[raw % shapes.Length].Id );
            }
        }

        if ( step.DuplicateFirst && builder.Count > 0 )
        {
            builder.Add( builder[0] );
        }

        if ( step.IncludeStale )
        {
            builder.Add( ShapeId.New( ) );
        }

        return builder.ToImmutable( );
    }

    private static SelectionSummary ReferenceSummary( Scene scene, ImmutableArray<ShapeId> selection )
    {
        var selected = scene
            .Shapes.Where( shape => selection.Contains( shape.Id ) )
            .ToArray( );

        if ( selected.Length == 0 )
        {
            return SelectionSummary.Empty;
        }

        bool IsEditable( Shape shape ) => !shape.Locked &&
            (shape.Group is null || !scene.Shapes.Any( member => member.Group == shape.Group && member.Locked ));

        var editable = selected.Where( IsEditable ).ToArray( );
        var singleImage = selection.Length == 1 &&
            scene.Shapes.FirstOrDefault( shape => shape.Id == selection[0] ) is { } image &&
            Kinds.For( image ).Capabilities.HasFlag( ShapeCapabilities.Image );

        return new(
            SelectedCount: selected.Length,
            EditableCount: editable.Length,
            HasAnyGroup: selected.Any( shape => shape.Group is not null ),
            HasEditableGroup: editable.Any( shape => shape.Group is not null ),
            ArrangeItemCount: SceneEdits.ArrangeItemCount( selected ),
            HasSingleText: selected.Length == 1 && Kinds.For( selected[0] ).Capabilities.HasFlag( ShapeCapabilities.Text ),
            HasUnlockedSelected: selected.Any( shape => !shape.Locked ),
            HasSingleImage: singleImage );
    }

    private static Availability ReferenceAvailability( CommandDef command, CommandContext context )
    {
        var uncached = context with { SelectionCache = null };
        var name = command.Name;
        if ( name is CommandNames.CropImage or CommandNames.ResetImageCrop or CommandNames.RetryImageObject )
        {
            var target = context.Selection.Length == 1 ? context.Scene.Shapes.FirstOrDefault( shape => shape.Id == context.Selection[0] ) : null;
            if ( target is null || !context.Kinds.For( target ).Capabilities.HasFlag( ShapeCapabilities.Image ) )
            {
                return new( RefusalReason.NoSelection, context.UiText.Refusals.SelectOneImage );
            }

            var locked = target.Locked || target.Group is { } group && context.Scene.Shapes.Any( shape => shape.Locked && shape.Group == group );
            if ( name != CommandNames.RetryImageObject && locked )
            {
                return new( RefusalReason.Locked, context.UiText.Refusals.TheImageIsLocked );
            }

            return Availability.Yes;
        }

        if ( name is CommandNames.CopyShapes or CommandNames.CutShapes )
        {
            if ( context.Selection.IsEmpty )
            {
                return new( RefusalReason.NoSelection, context.UiText.Refusals.SelectObjectsToCopy );
            }

            if ( name == CommandNames.CutShapes && !context.Scene.Shapes.Any( shape => !shape.Locked && context.Selection.Contains( shape.Id ) ) )
            {
                return new( RefusalReason.Locked, context.UiText.Refusals.TheSelectionIsLocked );
            }

            return Availability.Yes;
        }

        return CommandAvailability.For( command, uncached );
    }
}
