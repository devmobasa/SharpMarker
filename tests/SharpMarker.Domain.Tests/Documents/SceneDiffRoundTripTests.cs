using System.Collections.Immutable;
using CsCheck;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.TestSupport;

namespace SharpMarker.Domain.Tests;

public sealed class SceneDiffRoundTripTests
{
    private static readonly ShapeKindRegistry Kinds = KindCatalog.Create( );

    private static readonly Style S = new( new Rgba( 255, 0, 0 ), 2, null, 1, LineCap.Round, LineJoin.Round );

    private sealed class BaselineText : ITextLayoutEngine
    {
        public TextLayout Layout( string text, TextStyle style, float? wrapWidth, string? language = null ) =>
            new( new Size2( text.Length * style.Size / 2, style.Size ), [new TextLine( text, 0, style.Size * 0.8f, [] )] );
    }

    private static readonly ShapeContext Ctx = new( new BaselineText( ), _ => null );

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void DuplicateIdsAreRefusedWhetherRetainedOrNew( bool retained )
    {
        var original = DocumentContractTests.Box( );
        var before = Scene.Create( "one shape" ) with { Shapes = [original] };
        var repeated = retained ? original : original with { Id = ShapeId.New( ) };
        var after = before with { Shapes = [repeated, repeated] };
        var error = Assert.Throws<ArgumentException>( ( ) => SceneDiff.Between( before, after, Kinds ) );
        Assert.Equal( "after", error.ParamName );
    }

    // R7: diff property over the rich op set (groups, locks, clear, paste, callouts, background, text).
    [Fact]
    public void R7_DiffPropertyOverRichOps( )
    {
        Gen
            .Int[0, 11]
            .Array[0, 60]
            .Sample( ops =>
            {
                var (session, picture) = Session
                    .Create( )
                    .WithPicture( );

                var id = session.Document.ActiveScene;
                foreach ( var op in ops )
                {
                    var cur = session.Document.Scenes[0];
                    Scene? next = op switch
                    {
                        0 => SceneEdits.Add( cur, [DocumentContractTests.Box( )] )
                            .Value,
                        1 => SceneEdits.Remove( cur, cur
                                .Shapes.Take( 2 )
                                .Select( s => s.Id ) )
                            .Value,
                        2 => SceneEdits.Group( cur, cur
                                .Shapes.Skip( 1 )
                                .Select( s => s.Id ) )
                            .Value,
                        3 => SceneEdits.Lock( cur, cur
                                .Shapes.Take( 1 )
                                .Select( s => s.Id ) )
                            .Value,
                        4 => SceneEdits.Clear( cur )
                            .Value,
                        5 => SceneEdits.PlaceCallout( cur, default, S )
                            .Value,
                        6 => SceneEdits.Paste( cur, cur.Shapes.Take( 3 ), new( 12, 12 ), Kinds )
                            .Value,
                        7 => SceneEdits.Reorder( cur, cur
                                .Shapes.Take( 1 )
                                .Select( s => s.Id ), OrderOperation.Forward )
                            .Value,
                        8 => SceneEdits.Add( cur, [
                                new TextShape
                                {
                                    Id = ShapeId.New( ),
                                    Placement = new( default, 0.4f ),
                                    Style = S,
                                    Text = "x",
                                    TextStyle = new( "Sans", 10 )
                                }
                            ] )
                            .Value,
                        10 => SceneEdits.SetText( cur, cur
                                                           .Shapes.OfType<TextShape>( )
                                                           .FirstOrDefault( )
                                                           ?.Id ??
                                                       ShapeId.New( ), "changed", Kinds, Ctx )
                            .Value,
                        11 => cur with { Name = "Renamed " + cur.Shapes.Length },
                        _ => null
                    };

                    if ( op == 9 )
                    {
                        var bg = DocumentEdits.SetBackground( session, id, picture with { Underlay = new( ( byte ) cur.Shapes.Length, 0, 0, 0 ) }, Kinds );
                        if ( bg.Success )
                        {
                            session = bg.Value;
                        }

                        continue;
                    }

                    var d = SceneDiff.Between( cur, next!, Kinds );
                    Assert.True( SceneEquality.Equivalent( next!, d.Apply( cur, Kinds )
                        .Value, Kinds ) );

                    Assert.True( SceneEquality.Equivalent( cur, d
                        .Invert( )
                        .Apply( next!, Kinds )
                        .Value, Kinds ) );

                    Assert.True( SceneEquality.Equivalent( next!, d
                        .Invert( )
                        .Invert( )
                        .Apply( cur, Kinds )
                        .Value, Kinds ) );

                    var c = HistoryEdits.Commit( session, id, next!, "e", Kinds, op == 10 ? "typing" : null );
                    if ( c.Success )
                    {
                        session = c.Value;
                    }
                }

                Assert.Empty( DocumentValidator.Validate( session.Document, Kinds ) );
            }, iter: 400 );
    }

    [Fact]
    public void P11_DiffApplyArbitraryScenes( )
    {
        var pool = Enumerable
            .Range( 0, 8 )
            .Select( _ => ( Shape ) DocumentContractTests.Box( ) )
            .ToArray( );

        var gen = Gen.Select( Gen
            .Int[0, 255]
            .Array[8], Gen
            .Int[0, 255]
            .Array[8], Gen
            .Int[0, 3]
            .Array[8] );

        gen.Sample( t =>
        {
            var (ka, kb, mod) = t;
            var idA = Enumerable
                .Range( 0, 8 )
                .Where( i => ka[i] % 3 != 0 )
                .OrderBy( i => ka[i] )
                .ToArray( );

            var idB = Enumerable
                .Range( 0, 8 )
                .Where( i => kb[i] % 3 != 0 )
                .OrderBy( i => kb[i] )
                .ToArray( );

            var baseScene = Scene.Create( "x" );
            var a = baseScene with
            {
                Shapes = idA
                    .Select( i => pool[i] )
                    .ToImmutableArray( )
            };

            var b = baseScene with
            {
                Shapes = idB
                    .Select( i => mod[i] == 0 ? pool[i] with { Locked = true } : pool[i] )
                    .ToImmutableArray( ),
                NextCallout = 3
            };

            var d = SceneDiff.Between( a, b, Kinds );
            var applied = d.Apply( a, Kinds );
            Assert.True( applied.Success, $"apply refused {applied.Refusal}" );
            Assert.True( SceneEquality.Equivalent( b, applied.Value, Kinds ) );
            var back = d
                .Invert( )
                .Apply( b, Kinds );

            Assert.True( back.Success && SceneEquality.Equivalent( a, back.Value, Kinds ) );
        }, iter: 5000 );
    }
}
