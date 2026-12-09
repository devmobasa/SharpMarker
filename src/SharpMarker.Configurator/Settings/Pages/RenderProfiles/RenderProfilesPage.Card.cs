using System.Collections.Immutable;
using System.Globalization;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using SharpMarker.Config;
using SharpMarker.Services.Previews;

namespace SharpMarker.Configurator;

internal sealed partial class RenderProfilesPage
{
    private sealed partial class ProfileCard
    {
        private const string DefaultSourceRgb = "#FF0000";

        private const string DefaultTargetRgb = "#0000FF";

        private const double MappingArrowSize = 12;

        private const double MappingArrowStroke = 1.5;

        private static readonly Geometry MappingDirection = Geometry.Parse( "M 1 6 L 11 6 M 7 2 L 11 6 L 7 10" );

        private readonly RenderProfilesPage _page;

        private readonly string _prefix;

        private readonly TextBlock _problem = new( )
        {
            TextWrapping = Avalonia.Media.TextWrapping.Wrap,
            Foreground = CompanionTheme.Brushes.Warning.Foreground
        };

        private readonly StackPanel _mappings = new( );

        private RenderProfileConfig _draft;

        private string _savedId;

        private int _mappingNumber;

        private readonly int _number;

        private RenderProfileProblem? _problemKind;

        private readonly StackPanel _editor = new( );

        private readonly StylePreviewImage _preview;

        private readonly RadioButton _title;

        private readonly ColorSwatchStrip _swatches = new( );

        private readonly TextBox _name;

        private ConfirmAction? _delete;

        internal ProfileCard( RenderProfilesPage page, RenderProfileConfig profile, int number )
            : this( page, InitialDraft( profile, number ) )
        {
        }

        private static CardDraft InitialDraft( RenderProfileConfig profile, int number )
        {
            var numbers = Enumerable.Range( 0, profile.Mappings.Length ).ToImmutableArray( );

            return new( profile.Id, profile, number, profile.Mappings.Length, numbers, null );
        }

        internal ProfileCard( RenderProfilesPage page, CardDraft state )
        {
            var profile = state.Value;
            _number = state.Number;
            _mappingNumber = state.NextMappingNumber;
            _page = page;
            _draft = profile;
            _savedId = state.SavedId;
            _prefix = RenderProfileFields.Prefix + state.Number.ToString( CultureInfo.InvariantCulture ) + NameParts.Separator;
            var rows = _editor;
            _name = Text( RenderProfileFields.Name, profile.Name, value => Edit( _draft with { Name = value } ) );
            rows.Children.Add( Field( _page._text.Profiles.Name, _name ) );
            rows.Children.Add( Field( _page._text.Profiles.Id, Text( RenderProfileFields.Id, profile.Id, value => Edit( _draft with { Id = value } ) ) ) );
            rows.Children.Add( _mappings );
            foreach ( var (mapping, identity) in profile.Mappings.Zip( state.MappingNumbers ) )
            {
                Mapping( mapping, identity );
            }

            rows.Children.Add( Button( _prefix + RenderProfileFields.AddMapping, _page._text.Profiles.AddMapping, AddMapping ) );
            _problem.Name = _prefix + RenderProfileFields.Problem;
            AutomationProperties.SetLiveSetting( _problem, AutomationLiveSetting.Polite );
            rows.Children.Add( _problem );
            SettingsLayout.Separate( rows );
            var content = new StackPanel { Spacing = CompanionTheme.Unit };
            _preview = _page.Preview( profile.Id, ( ) => _savedId );
            var title = profile.Name.Length == 0 ? profile.Id : profile.Name;
            _title = _page.PickProfile( ProfilePickPrefix + _prefix, title, ( ) => _savedId );
            _swatches.Show( SwatchColours( profile.Mappings ) );
            content.Children.Add( _title );
            content.Children.Add( _preview );
            content.Children.Add( _swatches );
            var actions = new WrapPanel { ItemSpacing = CompanionTheme.Unit, LineSpacing = CompanionTheme.Unit };
            actions.Children.Add( Button( _prefix + EditSuffix, _page._text.Profiles.Edit, ( ) => SetEditing( !_editor.IsVisible ) ) );
            actions.Children.Add( Button( _prefix + DuplicateSuffix, _page._text.Profiles.Duplicate, ( ) => _page.Duplicate( _savedId ) ) );
            _delete = new ConfirmAction( _page._text.Controls, _prefix + RenderProfileFields.Remove, _page._text.Profiles.RemoveProfile,
                _page._text.Profiles.RemoveProfile, SettingsTheme.ControlHeight, Remove, destructive: true );
            _delete.Question = _page._text.Profiles.DeleteQuestion;
            actions.Children.Add( _delete.Trigger );
            content.Children.Add( actions );
            content.Children.Add( _delete.Prompt );
            content.Children.Add( rows );
            View = ProfileCardBorder( content );
            View.Name = _prefix;
            _editor.IsVisible = state.Editing;
            ShowProblem( state.Problem );
        }

        private const string EditSuffix = "edit";

        private const string DuplicateSuffix = "duplicate";

        internal void ShowActive( string active ) => _title.IsChecked = _savedId == active;

        internal void SetEditing( bool editing ) => _editor.IsVisible = editing;

        internal void FocusName( )
        {
            View.UpdateLayout( );
            PageScroll.BringIntoView( View );
            PageScroll.BringIntoView( _name );
            _name.Focus( );
            _name.SelectAll( );
        }

        internal Border View { get; }

        private static Border Field( string label, Control control ) =>
            SettingsLayout.Row( SettingsLayout.Labels( label, "" ), SettingsLayout.Labelled( control, label ) );

        private TextBox Text( string key, string value, Action<string> edit )
        {
            var text = new TextBox { Name = _prefix + key, Text = value, Width = SettingsTheme.ControlWidth };
            text.TextChanged += ( _, _ ) => edit( text.Text ?? "" );

            return text;
        }

        private void AddMapping( )
        {
            var mapping = new RenderColorMapping { From = DefaultSourceRgb, To = DefaultTargetRgb };
            Edit( _draft with { Mappings = _draft.Mappings.Add( mapping ) } );
            Mapping( mapping );
        }

        private void Mapping( RenderColorMapping mapping, int? identity = null )
        {
            var number = identity ?? _mappingNumber++;
            var index = _mappings.Children.Count;
            var rows = new StackPanel { Tag = number };
            var key = number.ToString( CultureInfo.InvariantCulture ) + NameParts.Separator;
            var pair = new StackPanel { Orientation = Orientation.Horizontal, Spacing = CompanionTheme.Unit };
            pair.Children.Add( Swatch( key + RenderProfileFields.From, _page._text.Profiles.FromRgb, mapping.From,
                value => ChangeMapping( rows, current => current with { From = value } ) ) );
            pair.Children.Add( MappingArrow( ) );
            pair.Children.Add( Swatch( key + RenderProfileFields.To, _page._text.Profiles.ToRgb, mapping.To,
                value => ChangeMapping( rows, current => current with { To = value } ) ) );
            rows.Children.Add( pair );
            AddOverrideMarker( rows, pair, mapping );

            rows.Children.Add( Button( _prefix + key + RenderProfileFields.Remove, _page._text.Profiles.RemoveMapping, ( ) =>
            {
                var place = _mappings.Children.IndexOf( rows );
                var remaining = _draft.Mappings.RemoveAt( place );
                _mappings.Children.Remove( rows );
                _overrideMarkers.RemoveAll( marker => marker.Row == rows );
                Edit( _draft with { Mappings = remaining } );
            } ) );

            _mappings.Children.Insert( index, rows );
        }

        private static Control MappingArrow( ) => new Avalonia.Controls.Shapes.Path
        {
            Data = MappingDirection,
            Width = MappingArrowSize,
            Height = MappingArrowSize,
            StrokeThickness = MappingArrowStroke,
            Stroke = CompanionTheme.Brushes.TextMuted,
            Stretch = Stretch.Uniform,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };

        private void ChangeMapping( StackPanel rows, Func<RenderColorMapping, RenderColorMapping> edit )
        {
            var index = _mappings.Children.IndexOf( rows );
            if ( index >= 0 )
            {
                Edit( _draft with { Mappings = _draft.Mappings.SetItem( index, edit( _draft.Mappings[index] ) ) } );
            }
        }

        private void Edit( RenderProfileConfig draft )
        {
            _draft = draft;
            ShowCaption( _title, draft.Name.Length == 0 ? _savedId : draft.Name );
            RefreshOverrideMarkers( );
            _delete?.Withdraw( );
            var normalized = draft.Normalize( );
            var problem = DraftProblem( normalized );
            ShowProblem( problem );
            if ( problem is not null )
            {
                return;
            }

            _page.Update( config => Replace( config, normalized ) );
            _savedId = normalized.Id;
            ShowActive( _page.ActiveProfile( ) );
            _swatches.Show( SwatchColours( normalized.Mappings ) );
            _page.ShowPreview( _preview, _savedId );
        }

        internal CardDraft CaptureDraft( ) => new( _savedId, _draft, _number, _mappingNumber,
            [.. _mappings.Children.Select( row => ( int ) row.Tag! )], _problemKind, _editor.IsVisible );

        private void ShowProblem( RenderProfileProblem? problem )
        {
            _problemKind = problem;
            _problem.Text = problem is { } kind ? _page._text.Profiles.Problems[kind] : null;
        }

        private RenderProfileProblem? DraftProblem( RenderProfileConfig normalized )
        {
            var problem = normalized.Problem( );
            if ( problem is not null )
            {
                return problem;
            }

            var duplicate = _page._document.Config.RenderProfiles.Profiles.Any( profile => profile.Id != _savedId && profile.Id == normalized.Id );

            return duplicate ? RenderProfileProblem.DuplicateId : null;
        }

        private RenderProfilesConfig Replace( RenderProfilesConfig config, RenderProfileConfig profile )
        {
            var index = Array.FindIndex( config.Profiles.ToArray( ), item => item.Id == _savedId );
            if ( index < 0 )
            {
                return config;
            }

            return config with
            {
                Profiles = config.Profiles.SetItem( index, profile ),
                Active = config.Active == _savedId ? profile.Id : config.Active,
                ExportProfile = config.ExportProfile == _savedId ? profile.Id : config.ExportProfile
            };
        }

        private void Remove( )
        {
            var before = _page._document.Config.RenderProfiles;
            var position = _page._cards.Children.IndexOf( View );
            _page.Update( config => config with
            {
                Profiles = [.. config.Profiles.Where( item => item.Id != _savedId )],
                Active = config.Active == _savedId ? RenderProfileNames.Normal : config.Active,
                ExportProfile = config.ExportProfile == _savedId ? null : config.ExportProfile
            } );

            _page._cards.Children.Remove( View );
            _page._editors.Remove( this );
            _page.OfferUndo( this, before, _page._document.Config.RenderProfiles, position );
        }
    }
}
