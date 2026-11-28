using SharpMarker.Config;

namespace SharpMarker.Interaction.Canvas;

/// <summary>Compile mappings on configuration changes; looking up a frame or export view never allocates.</summary>
internal sealed class RenderProfileViews
{
    private sealed record Profile( string Name, InkColors[] Preview, InkColors[] Export );

    // String keys and prebuilt halo arrays keep compound-key hashing off the frame path.
    private readonly Dictionary<string, Profile> _profiles = new( StringComparer.Ordinal );

    internal RenderProfileViews( RenderProfilesConfig config )
    {
        var halos = Enum.GetValues<StrokeHalo>( );
        foreach ( var profile in config.Profiles )
        {
            var mapping = new RenderColorProfile( profile );
            var preview = new InkColors[halos.Length];
            var export = new InkColors[halos.Length];
            foreach ( var halo in halos )
            {
                preview[( int ) halo] = InkColors.Custom( mapping, halo, config.ApplyToCanvas, config.ApplyToUi );
                export[( int ) halo] = InkColors.Custom( mapping, halo, true, false );
            }

            var name = profile.Name.Length == 0 ? profile.Id : profile.Name;
            _profiles[profile.Id] = new( name, preview, export );
        }
    }

    internal string Label( string id ) => _profiles.TryGetValue( id, out var profile ) ? profile.Name : id;

    internal InkColors For( string id, StrokeHalo halo, bool canvas, bool export = false )
    {
        if ( _profiles.TryGetValue( id, out var profile ) )
        {
            var views = export ? profile.Export : profile.Preview;

            return views[( int ) halo];
        }

        return InkColors.For( canvas ? RenderProfileNames.BuiltIn( id ) : ColorProfile.Normal, halo );
    }
}
