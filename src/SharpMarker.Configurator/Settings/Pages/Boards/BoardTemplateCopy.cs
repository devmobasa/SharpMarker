using System.Collections.Immutable;
using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;
using SharpMarker.Domain;

namespace SharpMarker.Configurator;

/// <summary>Copies a board template under an id and a name that no other template has.</summary>
internal static class BoardTemplateCopy
{
    internal static BoardTemplateConfig Of( BoardTemplateConfig source, ImmutableArray<BoardTemplateConfig> templates, BoardsEditorText text )
    {
        var number = 1;
        var id = CopyId( source.Id, number );
        while ( templates.Any( template => template.Id == id ) || BoardsConfig.Shipped.Any( board => board.Id == id ) )
        {
            id = CopyId( source.Id, ++number );
        }

        var nameNumber = 1;
        var name = CopyName( source.Name, nameNumber, text );
        while ( templates.Any( template => template.Name == name ) )
        {
            name = CopyName( source.Name, ++nameNumber, text );
        }

        return source with { Id = id, Name = name };
    }

    private static string CopyName( string source, int number, BoardsEditorText text )
    {
        var suffix = text.CopyName( "", number );
        var stem = DocumentNames
            .Prefix( source, BoardTemplateConfig.MaximumNameCharacters - suffix.Length )
            .TrimEnd( );

        return text.CopyName( stem, number );
    }

    private static string CopyId( string source, int number )
    {
        var suffix = BoardsNames.CopySuffix;
        if ( number > 1 )
        {
            suffix += "-" + number.ToString( CultureInfo.InvariantCulture );
        }

        var stem = source[..Math.Min( source.Length, BoardTemplateConfig.IdLength - suffix.Length )].TrimEnd( '-' );

        return stem + suffix;
    }
}
