using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;

namespace SharpMarker.Interaction.Menus;

/// <summary>One thruster: the middle of its nozzle's mouth, the length of its flame and how brightly its exhaust lights the smoke.</summary>
public readonly record struct ThrusterJet( Point2 Mouth, float Flame, float Glow, float Scale = 1 );

/// <summary>A soft puff of exhaust smoke.</summary>
public readonly record struct SmokePuff( Point2 Center, float Radius, float Alpha );

/// <summary>Two legs under the panel, by where each one meets it, and how far they have opened from 0 to 1.</summary>
public readonly record struct LandingLegs( Point2 Left, Point2 Right, float Open );

/// <summary>The palette's thrusters and the smoke they leave, painted under the panel while it lands. Equal frames compare equal.</summary>
public sealed record ThrustersVisual( ImmutableArray<ThrusterJet> Jets, ImmutableArray<SmokePuff> Puffs )
{
    public LandingLegs? Legs { get; init; }

    public bool Equals( ThrustersVisual? other ) =>
        other is not null && Jets.SequenceEqual( other.Jets ) && Puffs.SequenceEqual( other.Puffs ) && Legs == other.Legs;

    public override int GetHashCode( ) => HashCode.Combine( Jets.Length, Puffs.Length );
}

/// <summary>
/// The command palette's landing. It opens above its place and sinks into it, slowing, on four thrusters: two on each side, near the
/// top and bottom corners. Their flames go out as it touches down, and the smoke they left clears. Rocket adds a big engine under the panel,
/// with the thrusters cut to steering jets, and Big rockets makes the four large; both unfold legs for touchdown and blast exhaust along the
/// bottom edge. Every frame is a function of the time since the palette opened alone, so the same moment always looks the same.
/// </summary>
internal static class PaletteLanding
{
    private const float DesiredPanelTopFraction = 0.2f;

    internal static float PanelTop( Rect2 free, float height, float outputHeight )
    {
        var bottomLimit = free.Bottom - height;
        var topLimit = MathF.Min( bottomLimit, free.Top + TopClearancePixels );

        return Math.Clamp( outputHeight * DesiredPanelTopFraction, topLimit, bottomLimit );
    }

    /// <summary>How long the panel takes to sink into its place.</summary>
    internal const double DescentMs = 460;

    /// <summary>The thrusters burn at full thrust until the panel is nearly down.</summary>
    private const double FullThrustMs = DescentMs - 60;

    /// <summary>How long the flames then take to go out.</summary>
    private const double CutoffMs = 160;

    private const double PuffEveryMs = 12;

    private const double PuffLifeMs = 520;

    /// <summary>Four puffs, one from each nozzle, for every emission still in the air.</summary>
    private const int MostPuffs = 4 * (( int ) (PuffLifeMs / PuffEveryMs) + 1);

    /// <summary>The last puff leaves as the flames go out; the landing ends when it has cleared.</summary>
    internal const double TotalMs = FullThrustMs + CutoffMs + PuffLifeMs;

    /// <summary>The main engine, by how much larger than a thruster it is, and how long its flame and the steering jets' are.</summary>
    private const float MainScale = 3;

    private const float MainFlame = 150;

    private const float SteeringScale = 0.8f;

    private const float SteeringFlame = 9;

    private const float SideFlame = 24;

    /// <summary>Side rockets made big, in place of a main engine.</summary>
    private const float BigScale = 1.8f;

    private const float BigFlame = 58;

    /// <summary>Big engines' exhaust is thicker than a thruster's, by this much.</summary>
    private const float BigPuffScale = 1.3f;

    private const int BlastPuffs = 28;

    private const double BlastLifeMs = 430;

    /// <summary>How far past the panel's corners the blast runs along its bottom edge.</summary>
    private const float BlastReach = 96;

    /// <summary>The legs open this long before touchdown, stay out and fold away this long after it.</summary>
    private const double LegsOpenMs = 150;

    private const double LegsStayMs = 280;

    private const double LegsFoldMs = 170;

    /// <summary>How far in from the panel's corners the legs stand, and how far the panel settles onto them.</summary>
    private const float LegInset = 36;

    private const float Settle = 2;

    private const double SettleMs = 170;

    /// <summary>How far above its place the panel opens.</summary>
    internal const float Drop = 56;

    /// <summary>
    /// How far the thrusters, flames and smoke can reach beyond the panel's sides and below it. A puff falls up to 180 px from 14 px
    /// below the panel, drifts up to 63 px sideways from 8 px outside it, and grows to a radius of 42 px.
    /// </summary>
    private const float ReachSide = 116;

    private const float ReachBelow = 240;

    /// <summary>
    /// How far a rocket landing reaches: the blast runs 96 px past the corners with a radius of up to 60 px, and the main engine's light falls 291 px
    /// from a mouth 24 px below the panel.
    /// </summary>
    private const float RocketReachSide = 170;

    private const float RocketReachBelow = 330;

    /// <summary>
    /// The top nozzles, 24 px tall with their mouths <see cref="TopMouth"/> below the panel's top, stand this far above it, so the
    /// panel opens this much lower than its room above allows.
    /// </summary>
    internal const float TopClearancePixels = 8;

    /// <summary>The same for big rockets, whose top nozzles stand this much taller.</summary>
    private const float BigRocketsClearancePixels = 28;

    /// <summary>Each nozzle sits just outside a side of the panel, with its mouth this far down from the top or below the bottom.</summary>
    private const float Outside = 8;

    private const float TopMouth = 16;

    private const float BottomMouth = 8;

    /// <summary>Whether the landing still shows <paramref name="elapsed"/> ms after the palette opened, smoke included.</summary>
    internal static bool Animating( double elapsed ) => elapsed is >= 0 and < TotalMs;

    /// <summary>
    /// How far above its place the panel is drawn: all of <see cref="Drop"/> at first, slowing to nothing as it lands. With less
    /// <paramref name="room"/> above its place, it opens lower, so that neither it nor its nozzles leave the free area.
    /// </summary>
    internal static float Lift( double elapsed, float room, PaletteLandingStyle style = PaletteLandingStyle.Classic )
    {
        var remaining = 1 - Math.Clamp( elapsed / DescentMs, 0, 1 );
        var drop = Math.Clamp( room - TopClearance( style ), 0, Drop );
        var settled = style == PaletteLandingStyle.Classic ? 0 : SettleDepth( elapsed );

        return ( float ) (drop * remaining * remaining * remaining) - settled;
    }

    private static float TopClearance( PaletteLandingStyle style ) => style == PaletteLandingStyle.BigRockets ? BigRocketsClearancePixels : TopClearancePixels;

    /// <summary>How far past its place the panel is pressed as the legs take its weight.</summary>
    private static float SettleDepth( double elapsed )
    {
        var since = elapsed - DescentMs;

        return since is <= 0 or >= SettleMs ? 0 : Settle * MathF.Sin( ( float ) (since / SettleMs * Math.PI) );
    }

    /// <summary>Full thrust until the panel is nearly down, then out over <see cref="CutoffMs"/>.</summary>
    internal static float Thrust( double elapsed )
    {
        if ( elapsed <= FullThrustMs )
        {
            return 1;
        }

        var left = 1 - Math.Clamp( (elapsed - FullThrustMs) / CutoffMs, 0, 1 );

        return ( float ) (left * left);
    }

    /// <summary>Everything the landing paints for a panel whose place is <paramref name="panel"/>, whatever its lift, on the output.</summary>
    internal static Rect2 Bounds( Rect2 panel, Size2 output, PaletteLandingStyle style = PaletteLandingStyle.Classic )
    {
        var side = style == PaletteLandingStyle.Classic ? ReachSide : RocketReachSide;
        var below = style == PaletteLandingStyle.Classic ? ReachBelow : RocketReachBelow;
        var left = MathF.Max( 0, panel.Left - side );
        var top = MathF.Max( 0, panel.Top - Drop - TopClearance( style ) - 4 );

        return new( left, top, MathF.Max( left, MathF.Min( output.Width, panel.Right + side ) ),
            MathF.Max( top, MathF.Min( output.Height, panel.Bottom + below ) ) );
    }

    internal static ThrustersVisual Visual( Rect2 panel, float room, double elapsed, PaletteLandingStyle style = PaletteLandingStyle.Classic )
    {
        var lift = Lift( elapsed, room, style );
        var thrust = Thrust( elapsed );
        var jets = ImmutableArray.CreateBuilder<ThrusterJet>( 5 );
        for ( var jet = 0; jet < 4; jet++ )
        {
            jets.Add( Side( Mouth( panel, jet, lift ), thrust * Flicker( elapsed, jet ), thrust, style ) );
        }

        if ( style == PaletteLandingStyle.Rocket )
        {
            jets.Add( new( MainMouth( panel, lift ), thrust * MainFlame * Flicker( elapsed, 4 ), thrust, MainScale ) );
        }

        var puffs = ImmutableArray.CreateBuilder<SmokePuff>( MostPuffs );
        var first = ( int ) Math.Max( 0, Math.Ceiling( (elapsed - PuffLifeMs) / PuffEveryMs ) );
        for ( var index = first; index * PuffEveryMs <= elapsed; index++ )
        {
            AddPuffs( puffs, panel, room, index, elapsed, style );
        }

        if ( style == PaletteLandingStyle.Classic )
        {
            return new( jets.ToImmutable( ), puffs.DrainToImmutable( ) );
        }

        AddBlast( puffs, panel, elapsed - DescentMs );

        return new( jets.ToImmutable( ), puffs.DrainToImmutable( ) ) { Legs = Legs( panel, lift, elapsed ) };
    }

    /// <summary>Each flame flickers at its own pace.</summary>
    private static float Flicker( double elapsed, int jet ) => 0.85f + 0.15f * MathF.Sin( ( float ) (elapsed * 0.11 + jet * 1.9) );

    /// <summary>A thruster on the panel's side: a full one, a big one, or a small steering jet beside a main engine.</summary>
    private static ThrusterJet Side( Point2 mouth, float thrust, float glow, PaletteLandingStyle style ) => style switch
    {
        PaletteLandingStyle.Rocket => new( mouth, thrust * SteeringFlame, glow * SteeringScale, SteeringScale ),
        PaletteLandingStyle.BigRockets => new( mouth, thrust * BigFlame, glow, BigScale ),
        _ => new( mouth, thrust * SideFlame, glow )
    };

    private static Point2 MainMouth( Rect2 panel, float lift ) => new( panel.Center.X, panel.Bottom + BottomMouth * MainScale - lift );

    /// <summary>One emission's puffs, from each nozzle that makes smoke. The last leaves as the flames go out.</summary>
    private static void AddPuffs( ImmutableArray<SmokePuff>.Builder puffs, Rect2 panel, float room, int index, double elapsed, PaletteLandingStyle style )
    {
        var emitted = index * PuffEveryMs;
        var strength = Thrust( emitted );
        if ( strength < 0.05f )
        {
            return;
        }

        var liftThen = Lift( emitted, room, style );
        var age = ( float ) ((elapsed - emitted) / PuffLifeMs);
        if ( style == PaletteLandingStyle.Rocket )
        {
            puffs.Add( Puff( MainMouth( panel, liftThen ), 4, index, age, strength, BigPuffScale ) );

            return;
        }

        var scale = style == PaletteLandingStyle.BigRockets ? BigPuffScale : 1;
        for ( var jet = 0; jet < 4; jet++ )
        {
            puffs.Add( Puff( Mouth( panel, jet, liftThen ), jet, index, age, strength, scale ) );
        }
    }

    /// <summary>At touchdown the exhaust has nowhere to go but out, so it runs both ways along the panel's bottom edge, thinning as it slows.</summary>
    private static void AddBlast( ImmutableArray<SmokePuff>.Builder puffs, Rect2 panel, double since )
    {
        if ( since is < 0 or >= BlastLifeMs )
        {
            return;
        }

        var age = ( float ) (since / BlastLifeMs);
        var slowing = 1 - age;
        for ( var index = 0; index < BlastPuffs; index++ )
        {
            var side = index % 2 == 0 ? -1 : 1;
            var speed = 0.5f + 0.5f * Noise( 9, index, 0 );
            var reach = (panel.Width / 2 + BlastReach) * speed * (1 - slowing * slowing);
            var radius = (14 + 36 * MathF.Pow( age, 0.6f )) * (0.8f + 0.4f * Noise( 9, index, 1 ));
            var alpha = 0.55f * MathF.Pow( slowing, 1.1f ) * MathF.Min( 1, age * 14 );
            var y = panel.Bottom + 6 + 8 * Noise( 9, index, 2 ) + age * 10;
            puffs.Add( new( new( panel.Center.X + side * reach, y ), radius, alpha ) );
        }
    }

    private static LandingLegs Legs( Rect2 panel, float lift, double elapsed )
    {
        var opening = Math.Clamp( (elapsed - (DescentMs - LegsOpenMs)) / LegsOpenMs, 0, 1 );
        var folding = Math.Clamp( (elapsed - (DescentMs + LegsStayMs)) / LegsFoldMs, 0, 1 );
        var open = ( float ) Math.Min( opening, 1 - folding );
        var y = panel.Bottom - lift;

        return new( new( panel.Left + LegInset, y ), new( panel.Right - LegInset, y ), open * open * (3 - 2 * open) );
    }

    /// <summary>Jets 0 and 1 are near the top on the left and right; 2 and 3 near the bottom.</summary>
    private static Point2 Mouth( Rect2 panel, int jet, float lift )
    {
        var x = jet % 2 == 0 ? panel.Left - Outside : panel.Right + Outside;
        var y = jet < 2 ? panel.Top + TopMouth : panel.Bottom + BottomMouth;

        return new( x, y - lift );
    }

    /// <summary>
    /// A puff leaves the nozzle fast and slows as it falls, inside a cone that widens downwards; it grows and thins out as it goes.
    /// Each one wanders its own way, from a hash of its jet and number, so the smoke looks loose but repeats exactly.
    /// </summary>
    private static SmokePuff Puff( Point2 mouth, int jet, int index, float age, float strength, float scale = 1 )
    {
        var speed = 0.8f + 0.4f * Noise( jet, index, 0 );
        var drift = 2 * Noise( jet, index, 1 ) - 1;
        var size = (0.8f + 0.4f * Noise( jet, index, 2 )) * scale;
        var slowing = 1 - age;
        var fall = 150 * speed * (1 - slowing * slowing);
        var spread = 0.35f * drift * fall;
        var radius = (5 + 30 * MathF.Pow( age, 0.6f )) * size;
        var alpha = strength * 0.24f * MathF.Pow( slowing, 1.3f ) * MathF.Min( 1, age * 8 );

        return new( new( mouth.X + spread, mouth.Y + 6 + fall ), radius, alpha );
    }

    private static float Noise( int jet, int index, int channel )
    {
        var hash = unchecked(( uint ) (jet * 73_856_093) ^ ( uint ) (index * 19_349_663) ^ ( uint ) (channel * 83_492_791));
        hash ^= hash >> 15;
        hash = unchecked(hash * 0x2C1B_3C6Du);
        hash ^= hash >> 12;
        hash = unchecked(hash * 0x297A_2D39u);
        hash ^= hash >> 15;

        return (hash & 0xFFFF) / 65535f;
    }
}
