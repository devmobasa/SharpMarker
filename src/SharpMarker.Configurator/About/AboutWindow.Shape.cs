using Avalonia;
using Avalonia.Animation;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SharpMarker.Config;
using Path = Avalonia.Controls.Shapes.Path;

namespace SharpMarker.Configurator;

public sealed partial class AboutWindow
{
    /// <summary>Rounded corners need a transparent window; where the platform has none, the card stays square and opaque.</summary>
    private void ApplyShape( )
    {
        var rounded = ActualTransparencyLevel == WindowTransparencyLevel.Transparent;
        var radius = rounded ? CompanionTheme.Metrics.WindowRadius : 0;
        _frame.CornerRadius = new CornerRadius( radius );
        Background = rounded ? Brushes.Transparent : CompanionTheme.Brushes.Page;
    }

    protected override void OnPropertyChanged( AvaloniaPropertyChangedEventArgs change )
    {
        base.OnPropertyChanged( change );
        if ( change.Property == ActualTransparencyLevelProperty )
        {
            ApplyShape( );
        }
    }
}
