using Avalonia;
using Avalonia.Styling;

namespace Tessera;

/// <summary>The pseudo-classes Tessera's themes react to.</summary>
public static class States
{
    public const string PointerOver = ":pointerover";

    public const string Pressed = ":pressed";

    public const string Checked = ":checked";

    public const string Selected = ":selected";

    public const string Disabled = ":disabled";

    public const string Focus = ":focus";

    public const string FocusVisible = ":focus-visible";

    public const string Error = ":error";
}

/// <summary>The names of the template parts Tessera's control templates register, for styles and tests that look for them.</summary>
public static class PartNames
{
    public const string ContentPresenter = "PART_ContentPresenter";

    public const string Face = "PART_Face";

    public const string Guide = "PART_Guide";

    public const string Icon = "PART_Icon";

    public const string Chevron = "PART_Chevron";

    public const string FocusRing = "PART_FocusRing";

    public const string Indicator = "PART_Indicator";

    public const string Knob = "PART_Knob";

    public const string Track = "PART_Track";
}

/// <summary>Small builders for the nested styles a <see cref="ControlTheme"/> holds.</summary>
public static class ThemeStyles
{
    /// <summary>Sets <paramref name="property"/> while the control has <paramref name="pseudoClass"/>. Later styles win over earlier ones.</summary>
    public static Style State( string pseudoClass, AvaloniaProperty property, object? value )
    {
        var style = new Style( selector => selector
            .Nesting( )
            .Class( pseudoClass ) );

        style.Setters.Add( new Setter( property, value ) );

        return style;
    }

    /// <summary>Sets <paramref name="property"/> while the control has both pseudo-classes, such as checked and under the pointer.</summary>
    public static Style States( string first, string second, AvaloniaProperty property, object? value )
    {
        var style = new Style( selector => selector
            .Nesting( )
            .Class( first )
            .Class( second ) );

        style.Setters.Add( new Setter( property, value ) );

        return style;
    }

    /// <summary>
    /// Sets a template part's property while the control has <paramref name="pseudoClass"/>, or in every state when it is null.
    /// Template parts leave such properties unset, since a local value there would outrank every style.
    /// </summary>
    public static Style Part( string? pseudoClass, string part, AvaloniaProperty property, object? value )
    {
        var style = new Style( selector => Owner( selector, pseudoClass )
            .Template( )
            .Name( part ) );

        style.Setters.Add( new Setter( property, value ) );

        return style;
    }

    private static Selector Owner( Selector? selector, string? pseudoClass )
    {
        var nesting = selector.Nesting( );
        if ( pseudoClass is null )
        {
            return nesting;
        }

        return nesting.Class( pseudoClass );
    }
}
