using Avalonia.Controls;
using SharpMarker.Config;
using SharpMarker.Services.Previews;

namespace SharpMarker.Configurator;

internal sealed partial class RenderProfilesPage
{
    private sealed partial class ProfileCard
    {
        private const string ResetSuffix = "resetOverrides";

        private const string ModifiedSuffix = "_modified";

        private readonly List<(StackPanel Row, ColorField Target, TextBlock Dot)> _overrideMarkers = [];

        private bool _hasResetOverrides;

        private ColorField Swatch( string key, string label, string value, Action<string> change )
        {
            var field = new ColorField( _page._text.Controls, _prefix + key, label, false, change, compact: true );
            field.Show( value );

            return field;
        }

        private void AddOverrideMarker( StackPanel row, StackPanel pair, RenderColorMapping mapping )
        {
            if ( !_savedId.StartsWith( RenderProfileNames.Print + CopySuffix, StringComparison.Ordinal ) )
            {
                return;
            }

            var target = ( ColorField ) pair.Children[2];
            var inherited = IsInheritedPrintMapping( mapping );
            target.Opacity = inherited ? InheritedOpacity : 1;
            var dot = new TextBlock { Text = "●", Name = target.Name + ModifiedSuffix, IsVisible = !inherited };
            ToolTip.SetTip( dot, _page._text.Profiles.Modified );
            pair.Children.Add( dot );
            _overrideMarkers.Add( (row, target, dot) );

            if ( !_hasResetOverrides )
            {
                _hasResetOverrides = true;
                _editor.Children.Add( Button( _prefix + ResetSuffix, _page._text.Profiles.ResetOverrides, ResetOverrides ) );
            }
        }

        private const double InheritedOpacity = 0.55;

        private void RefreshOverrideMarkers( )
        {
            foreach ( var (row, target, dot) in _overrideMarkers )
            {
                RefreshOverrideMarker( row, target, dot );
            }
        }

        private void RefreshOverrideMarker( StackPanel row, ColorField target, TextBlock dot )
        {
            var index = _mappings.Children.IndexOf( row );
            if ( index < 0 )
            {
                return;
            }

            var inherited = IsInheritedPrintMapping( _draft.Mappings[index] );
            dot.IsVisible = !inherited;
            target.Opacity = inherited ? InheritedOpacity : 1;
        }

        private static bool IsInheritedPrintMapping( RenderColorMapping mapping )
        {
            if ( !RenderProfileNames.TryRgb( mapping.From, out _ ) )
            {
                return false;
            }

            var baseline = StylePreviewRenderer.ProfileMappings( RenderProfileNames.Print, [mapping.From] )[0].To;

            return string.Equals( mapping.To, baseline, StringComparison.OrdinalIgnoreCase );
        }

        private void ResetOverrides( )
        {
            if ( _draft.Mappings.Any( mapping => !RenderProfileNames.TryRgb( mapping.From, out _ ) ) )
            {
                return;
            }

            var mappings = StylePreviewRenderer.ProfileMappings( RenderProfileNames.Print, _draft.Mappings.Select( mapping => mapping.From ) );
            Edit( _draft with { Mappings = mappings } );
            _mappings.Children.Clear( );
            _overrideMarkers.Clear( );
            _mappingNumber = 0;
            foreach ( var mapping in mappings )
            {
                Mapping( mapping );
            }
        }
    }
}
