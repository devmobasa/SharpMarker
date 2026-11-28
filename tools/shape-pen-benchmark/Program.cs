using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Columns;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Running;
using SharpMarker.Domain;
using SharpMarker.Interaction.Tools.ShapeRecognition;

BenchmarkSwitcher.FromAssembly( typeof( Program ).Assembly ).Run( args,
    DefaultConfig.Instance.AddColumn( StatisticColumn.P95 ) );

[MemoryDiagnoser]
public class RecognitionBenchmarks
{
    [Params( "Ellipse", "Rectangle", "Ink", "Overshoot", "LongInk" )]
    public string Kind { get; set; } = "Ellipse";

    private Point2[] _points = [];

    private StrokeShape _ink = null!;

    private readonly RecognitionMemo _memo = new( );

    [GlobalSetup]
    public void Setup( )
    {
        _points = Enumerable.Range( 0, Kind == "LongInk" ? 20_000 : 2000 ).Select( Point ).ToArray( );
        _ink = new( ) { Id = ShapeId.New( ), Placement = default, Style = ToolSettings.Create( ).StyleFor( Tool.Pen ), Points = [.. _points] };
        _memo.Get( _points, _ink, 3 );
        var shape = ShapeRecognizer.Recognize( _points, _ink, 3 );
        if ( Kind is "Ink" or "LongInk" ? shape is not null : shape is null )
        {
            throw new InvalidOperationException( "The benchmark input does not have its intended recognition verdict." );
        }
    }

    private Point2 Point( int index )
    {
        var fraction = index / (Kind == "LongInk" ? 19_999d : 1999d);
        if ( Kind == "LongInk" )
        {
            return new( index * .2f, 200 + 20 * MathF.Sin( index * .02f ) );
        }

        if ( Kind == "Rectangle" )
        {
            var side = fraction * 4;
            return side switch
            {
                < 1 => new( ( float ) (100 + 200 * side), 100 ),
                < 2 => new( 300, ( float ) (100 + 200 * (side - 1)) ),
                < 3 => new( ( float ) (300 - 200 * (side - 2)), 300 ),
                _ => new( 100, ( float ) (300 - 200 * (side - 3)) )
            };
        }

        var angle = Math.Tau * fraction * (Kind == "Ink" ? 2 : Kind == "Overshoot" ? 1.35 : 1);
        var radius = Kind == "Ink" ? 30 + fraction * 70 : 100;
        return new( ( float ) (200 + radius * Math.Cos( angle )), ( float ) (200 + radius * Math.Sin( angle )) );
    }

    [Benchmark( Baseline = true )]
    public Shape? Recognize( ) => ShapeRecognizer.Recognize( _points, _ink, 3 );

    [Benchmark]
    public Shape? UnchangedFrame( ) => _memo.Get( _points, _ink, 3 );
}
