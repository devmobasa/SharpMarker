using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.TestSupport;

namespace SharpMarker.Rendering.Tests;

public sealed partial class BidirectionalSelectionSequenceTests
{
    private static int Direction( KeyCode key )
    {
        if ( key == KeyCode.ArrowLeft )
        {
            return -1;
        }

        return 1;
    }

    private static Modifiers SelectionModifiers( bool word )
    {
        var modifiers = Modifiers.Shift;
        if ( word )
        {
            modifiers |= Modifiers.Ctrl;
        }

        return modifiers;
    }

    private static SelectionKey[][] SelectionSequences( )
    {
        var sequences = new List<SelectionKey[]>( );
        var prefix = new List<SelectionKey>( );
        AppendSequences( sequences, prefix, MaximumSequenceLength );

        return [.. sequences];
    }

    private static void AppendSequences( List<SelectionKey[]> sequences, List<SelectionKey> prefix, int remaining )
    {
        if ( remaining == 0 )
        {
            return;
        }

        foreach ( var key in AvailableKeys )
        {
            prefix.Add( key );
            sequences.Add( [.. prefix] );
            AppendSequences( sequences, prefix, remaining - 1 );
            prefix.RemoveAt( prefix.Count - 1 );
        }
    }

    private static string Format( SelectionKey[] sequence ) => string.Join( ",", sequence );

    private static void PlaceCaret( InteractionController app, VisualStop stop, TextLine line, ref long timestamp )
    {
        timestamp += ( long ) ClickSeparationMilliseconds;
        var x = ClickPosition( line, stop );
        var point = new Point2( TextOriginX + x, TextOriginY + line.Height / 2 );
        app.Handle( new PointerButton( timestamp, point, MouseButton.Left, true, Modifiers.None ) );
        app.Handle( new PointerButton( timestamp + 1, point, MouseButton.Left, false, Modifiers.None ) );
    }

    private static float ClickPosition( TextLine line, VisualStop stop )
    {
        var caret = new CaretStop( stop.Offset, stop.X );
        if ( line.Carets.Contains( caret ) )
        {
            return stop.X;
        }

        foreach ( var span in line.Spans )
        {
            int leftOffset;
            if ( span.RightToLeft )
            {
                leftOffset = span.End;
            }
            else
            {
                leftOffset = span.Start;
            }

            if ( leftOffset == stop.Offset && MathF.Abs( span.Left - stop.X ) < TextLineGeometry.PositionTolerance )
            {
                return span.Left + (span.Right - span.Left) * ClickPositionFraction;
            }

            int rightOffset;
            if ( span.RightToLeft )
            {
                rightOffset = span.Start;
            }
            else
            {
                rightOffset = span.End;
            }

            if ( rightOffset == stop.Offset && MathF.Abs( span.Right - stop.X ) < TextLineGeometry.PositionTolerance )
            {
                return span.Right - (span.Right - span.Left) * ClickPositionFraction;
            }
        }

        return stop.X;
    }

    private static void Key( InteractionController app, KeyCode key, Modifiers modifiers ) =>
        app.Handle( new KeyEvent( 10, key, "", true, false, modifiers ) );

    private static InteractionController Editor( ITextLayoutEngine engine, string text )
    {
        var shape = new TextShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( TextOriginX, TextOriginY ), 0 ),
            Text = text,
            TextStyle = new( "Sans", FontSize ),
            Style = ToolSettings.Create( ).StyleFor( Tool.Text )
        };
        var session = Session.Create( );
        session = session with { Document = session.Document with { Scenes = [session.Document.Scenes[0] with { Shapes = [shape] }] } };
        var app = new InteractionController( new( ), new ManualTimeProvider( ), engine, new( 800, 600 ), session );
        app.Execute( CommandNames.EnterSelectMode );
        app.Execute( CommandNames.SelectAllObjects );
        app.Execute( CommandNames.EditSelectionText );

        return app;
    }

}
