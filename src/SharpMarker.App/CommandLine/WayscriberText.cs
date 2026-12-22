using System.Globalization;
using SharpMarker.Config;

namespace SharpMarker.App;

internal enum WayscriberCaption
{
    Help, InvalidLanguage, Capabilities, ImportOptions, DryRunOnly, Summary, Preview, Failure,
    Mapped, Skipped, Unknown, Invalid, Existing, Details, ControlOverrides, SessionFile,
    Missing, MissingSummary, Settings, Keybindings, Sessions, ShapeCount, TranslatedColor, FileAccess, InvalidData, ShutdownUnconfirmed,
    DestinationFailed, DestinationLinked, DestinationOverlaps
}

internal abstract class WayscriberText( IReadOnlyDictionary<WayscriberCaption, string> captions )
{
    public string Caption( WayscriberCaption caption ) => captions[caption];

    public string MissingSummary( int count ) => string.Format( CultureInfo.InvariantCulture, Caption( WayscriberCaption.MissingSummary ), count );

    public string ShapeCount( int count ) => string.Format( CultureInfo.InvariantCulture, Caption( WayscriberCaption.ShapeCount ), count );

    public string TranslatedColor( string name ) => string.Format( CultureInfo.InvariantCulture, Caption( WayscriberCaption.TranslatedColor ), name );

    public string DestinationRefusal( bool isLink, string destination, string other ) => string.Format( CultureInfo.InvariantCulture,
        Caption( isLink ? WayscriberCaption.DestinationLinked : WayscriberCaption.DestinationOverlaps ), destination, other );

    internal static WayscriberText For( string? language ) => ApplicationLanguages.Shipped
        .ForLaunch( language ?? UiLanguageNames.English )
        .Resolve( UiLanguageNames.Automatic ).Text.Wayscriber;

    public string Summary( int sessions, int shapes, bool dryRun ) => string.Format( CultureInfo.InvariantCulture,
        Caption( dryRun ? WayscriberCaption.Preview : WayscriberCaption.Summary ), sessions, shapes );

    public string Disposition( ImportDisposition disposition ) => Caption( disposition switch
    {
        ImportDisposition.Mapped => WayscriberCaption.Mapped,
        ImportDisposition.Skipped => WayscriberCaption.Skipped,
        ImportDisposition.Unknown => WayscriberCaption.Unknown,
        ImportDisposition.Invalid => WayscriberCaption.Invalid,
        ImportDisposition.Existing => WayscriberCaption.Existing,
        ImportDisposition.Missing => WayscriberCaption.Missing,
        _ => throw new ArgumentOutOfRangeException( nameof( disposition ) )
    } );
}
