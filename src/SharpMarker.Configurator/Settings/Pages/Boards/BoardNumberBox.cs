using System.Globalization;
using Avalonia.Controls;

namespace SharpMarker.Configurator;

/// <summary>The number box of a board setting that is a whole number: its range, its step, its unit, and what an edit runs.</summary>
internal static class BoardNumberBox
{
    internal static NumericUpDown Create( int value, (int Smallest, int Largest, int Step) range, string? unit, CultureInfo culture, Action<int> edited )
    {
        var number = new NumericUpDown
        {
            NumberFormat = culture.NumberFormat,
            Minimum = range.Smallest,
            Maximum = range.Largest,
            Increment = range.Step,
            FormatString = "0",
            ParsingNumberStyle = NumberStyles.Integer,
            Value = value,
            Width = SettingsTheme.ControlWidth,
            InnerRightContent = unit is null ? null : BasicFields.UnitLabel( unit )
        };

        number.PropertyChanged += ( _, args ) =>
        {
            if ( args.Property == NumericUpDown.ValueProperty && number.Value is { } entered )
            {
                edited( ( int ) entered );
            }
        };

        return number;
    }
}
