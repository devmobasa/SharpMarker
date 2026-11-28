using System.Globalization;
using SharpMarker.Interaction.Input;

namespace SharpMarker.Interaction.Localization;

public abstract class HudText
{
    /// <param name="transform">The language's construction-time transform, applied once to each name.</param>
    /// <param name="buttons">The language's name for each <see cref="MouseButton"/>.</param>
    protected HudText( Func<string, string>? transform, IReadOnlyDictionary<MouseButton, string> buttons ) =>
        Buttons = TextTables.Translate( buttons, transform );

    public IReadOnlyDictionary<MouseButton, string> Buttons { get; }

    public abstract string Scroll( string direction );

    public abstract string Repeat( string label, int count );
}

public sealed class EnglishHudText : HudText
{
    private readonly string _scroll;

    private readonly string _repeat;

    private static readonly Dictionary<MouseButton, string> ButtonCaptions = new( )
    {
        [MouseButton.Left] = "Left click",
        [MouseButton.Right] = "Right click",
        [MouseButton.Middle] = "Middle click",
        [MouseButton.Back] = "Back button",
        [MouseButton.Forward] = "Forward button",
        [MouseButton.Extra1] = "Extra 1 button",
        [MouseButton.Extra2] = "Extra 2 button",
        [MouseButton.Extra3] = "Extra 3 button",
        [MouseButton.Extra4] = "Extra 4 button",
        [MouseButton.StylusPrimary] = "Stylus Primary button",
        [MouseButton.StylusSecondary] = "Stylus Secondary button"
    };

    public EnglishHudText( Func<string, string>? transform = null ) : base( transform, ButtonCaptions )
    {
        transform ??= static value => value;
        _scroll = transform( "Scroll {0}" );
        _repeat = transform( "{0} ×{1}" );
    }

    public override string Scroll( string direction ) => string.Format( CultureInfo.InvariantCulture, _scroll, direction );

    public override string Repeat( string label, int count ) => string.Format( CultureInfo.InvariantCulture, _repeat, label, count );
}
