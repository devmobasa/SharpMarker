using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Runtime.Core;
using DomainTokens = global::SharpMarker.Domain;

namespace SharpMarker.Interaction.Pickers;

/// <summary>What the colour picker changes: a style property of the selection or the next drawing, or one swatch of the palette.</summary>
internal sealed record ColorEdit( Action<Rgba> Preview, Func<Outcome> Commit, Action Cancel )
{
    internal Func<PickerText, string>? Caption { get; init; }

    /// <summary>The colour is ink drawn on the board, the pen's or the text's, so the picker says when it is hard to see there.</summary>
    internal bool Ink { get; init; }

    /// <summary>
    /// The colour the picker's Default loads, for a quick-colour slot Wayscriber ships a colour for, as Wayscriber 0.9's recolour picker has;
    /// none hides the button.
    /// </summary>
    internal Rgba? Default { get; init; }

    internal static ColorEdit For( StyleEditSession edit, string property ) =>
        new( color => edit.Preview( property, new PropertyValue.Color( color ) ), edit.Commit, edit.Cancel )
        {
            Ink = property == DomainTokens.DrawingPropertyNames.Stroke
        };
}
