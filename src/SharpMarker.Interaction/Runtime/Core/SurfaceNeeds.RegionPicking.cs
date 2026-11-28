using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;

namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>The topmost listed window at a point, for picking or measuring it.</summary>
internal interface IPickerWindowAt
{
    (Rect2 Screen, Size2? LogicalSize)? WindowAt( Point2 screen );
}

internal interface IRegionPickerContext : IInteractionText, IPickerWindowAt
{
    Size2 Size { get; }

    Rect2 Coordinates( Rect2 screen );

    bool Ready { get; }

    CaptureConfig Settings { get; }

    string Legend { get; }

    string WindowsLegend { get; }

    bool Bound( KeyEvent key );

    bool IsPickerCommand( string name );

    int? WindowIndexAt( Point2 screen );

    ImmutableArray<Rect2> Windows { get; }

    Outcome Choose( Rect2 screen );

    Outcome Cancel( );

    void Left( );
}

internal interface IMeasureContext : IInteractionText, IPickerWindowAt
{
    float Zoom { get; }

    bool MeasureBound( KeyEvent key );

    Outcome EndMeasure( );

    Point2 Pointer { get; }
}

internal interface ITextScanContext : IInteractionClock
{
    bool MotionReduced { get; }
}
