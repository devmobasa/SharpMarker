using SharpMarker.Domain;
using Tmds.DBus.Protocol;

namespace SharpMarker.Services.Tray;

internal sealed class TrayMenuHandler( StatusNotifierTray tray ) : IPathMethodHandler
{
    public string Path => StatusNotifierTray.MenuPath;

    public bool HandlesChildPaths => false;

    public ValueTask HandleMethodAsync( MethodContext context )
    {
        if ( TrayProperties.Handle( context, StatusNotifierTray.MenuInterface,
                new( )
                {
                    [LocalNames.Version] = 3u,
                    [LocalNames.TextDirection] = "ltr",
                    [PropertyNames.Status] = "normal",
                    [PropertyNames.IconThemePath] = VariantValue.Array( System.Array.Empty<string>( ) )
                } ) )
        {
            return ValueTask.CompletedTask;
        }

        if ( context.Request.InterfaceAsString != StatusNotifierTray.MenuInterface )
        {
            context.ReplyUnknownMethodError( );

            return ValueTask.CompletedTask;
        }

        switch (context.Request.MemberAsString, context.Request.SignatureAsString)
        {
            case (LocalNames.GetLayout, LocalNames.Iias ):
                Layout( context );

                break;
            case (LocalNames.GetGroupProperties, LocalNames.Aias ):
                GroupProperties( context );

                break;
            case (LocalNames.GetProperty, TokenNames.Is ):
                Property( context );

                break;
            case (LocalNames.Event, LocalNames.Isvu ):
                Event( context );

                break;
            case (LocalNames.EventGroup, LocalNames.AIsvu ):
                EventGroup( context );

                break;
            case (LocalNames.AboutToShow, LocalNames.I ):
                AboutToShow( context );

                break;
            case (LocalNames.AboutToShowGroup, LocalNames.Ai ):
                AboutToShowGroup( context );

                break;
            default:
                context.ReplyUnknownMethodError( );

                break;
        }

        return ValueTask.CompletedTask;
    }

    private void Layout( MethodContext context )
    {
        var reader = context.Request.GetBodyReader( );
        var id = reader.ReadInt32( );
        var depth = reader.ReadInt32( );
        var names = reader.ReadArrayOfString( );
        var publication = tray.Publication;
        var item = publication.Snapshot.All.FirstOrDefault( item => item.Id == id );
        if ( item is null )
        {
            Missing( context );

            return;
        }

        var writer = context.CreateReplyWriter( LocalNames.UIaSvAv );
        try
        {
            writer.WriteUInt32( publication.Revision );
            WriteLayout( ref writer, item, depth, names );
            context.Reply( writer.CreateMessage( ) );
        }
        finally
        {
            writer.Dispose( );
        }
    }

    private static void WriteLayout( ref MessageWriter writer, TrayMenuItem item, int depth, string[] names )
    {
        writer.WriteStructureStart( );
        writer.WriteInt32( item.Id );
        writer.WriteDictionary( Properties( item, names ) );
        var children = writer.WriteArrayStart( DBusType.Variant );
        if ( depth != 0 && !item.Children.IsDefaultOrEmpty )
        {
            foreach ( var child in item.Children )
            {
                writer.WriteSignature( "(ia{sv}av)" );
                WriteLayout( ref writer, child, depth < 0 ? -1 : depth - 1, names );
            }
        }

        writer.WriteArrayEnd( children );
    }

    private void GroupProperties( MethodContext context )
    {
        var reader = context.Request.GetBodyReader( );
        var ids = reader.ReadArrayOfInt32( );
        var names = reader.ReadArrayOfString( );
        using var writer = context.CreateReplyWriter( LocalNames.AIaSv );
        var array = writer.WriteArrayStart( DBusType.Struct );
        foreach ( var item in tray.Snapshot.All.Where( item => ids.Length == 0 || ids.Contains( item.Id ) ) )
        {
            writer.WriteStructureStart( );
            writer.WriteInt32( item.Id );
            writer.WriteDictionary( Properties( item, names ) );
        }

        writer.WriteArrayEnd( array );
        context.Reply( writer.CreateMessage( ) );
    }

    private void Property( MethodContext context )
    {
        var reader = context.Request.GetBodyReader( );
        var id = reader.ReadInt32( );
        var name = reader.ReadString( );
        var item = tray.Snapshot.All.FirstOrDefault( item => item.Id == id );
        if ( item is null ||
             !Properties( item, [] )
                 .TryGetValue( name, out var value ) )
        {
            Missing( context );

            return;
        }

        using var writer = context.CreateReplyWriter( ProtocolNames.V );
        writer.WriteVariant( value );
        context.Reply( writer.CreateMessage( ) );
    }

    private void Event( MethodContext context )
    {
        var reader = context.Request.GetBodyReader( );
        var id = reader.ReadInt32( );
        var name = reader.ReadString( );
        reader.ReadVariantValue( );
        reader.ReadUInt32( );
        if ( name == LocalNames.Clicked )
        {
            tray.Activate( id );
        }

        TrayProperties.EmptyReply( context );
    }

    private void EventGroup( MethodContext context )
    {
        var reader = context.Request.GetBodyReader( );
        var array = reader.ReadArrayStart( DBusType.Struct );
        var missing = new List<int>( );
        while ( reader.HasNext( array ) )
        {
            reader.AlignStruct( );
            var id = reader.ReadInt32( );
            var name = reader.ReadString( );
            reader.ReadVariantValue( );
            reader.ReadUInt32( );
            if ( !tray.Snapshot.All.Any( item => item.Id == id ) )
            {
                missing.Add( id );
            }
            else if ( name == LocalNames.Clicked )
            {
                tray.Activate( id );
            }
        }

        using var writer = context.CreateReplyWriter( LocalNames.Ai );
        writer.WriteArray( missing.ToArray( ) );
        context.Reply( writer.CreateMessage( ) );
    }

    private void AboutToShow( MethodContext context )
    {
        var id = context
            .Request.GetBodyReader( )
            .ReadInt32( );

        if ( !tray.Snapshot.All.Any( item => item.Id == id ) )
        {
            Missing( context );

            return;
        }

        tray.MenuOpened( );
        using var writer = context.CreateReplyWriter( LocalNames.B );
        writer.WriteBool( false );
        context.Reply( writer.CreateMessage( ) );
    }

    private void AboutToShowGroup( MethodContext context )
    {
        var ids = context
            .Request.GetBodyReader( )
            .ReadArrayOfInt32( );

        var snapshot = tray.Snapshot;
        var missing = ids
            .Where( id => !snapshot.All.Any( item => item.Id == id ) )
            .ToArray( );
        if ( missing.Length < ids.Length )
        {
            tray.MenuOpened( );
        }

        using var writer = context.CreateReplyWriter( LocalNames.Aiai );
        writer.WriteArray( System.Array.Empty<int>( ) );
        writer.WriteArray( missing );

        context.Reply( writer.CreateMessage( ) );
    }

    private static Dictionary<string, VariantValue> Properties( TrayMenuItem item, string[] names )
    {
        var properties = new Dictionary<string, VariantValue>
        {
            [LocalNames.Label] = item.Label.Replace( "_", "__", StringComparison.Ordinal ),
            [LocalNames.Enabled] = item.Enabled,
            [LocalNames.Visible] = true
        };

        if ( item.Separator )
        {
            properties[LocalNames.Type] = "separator";
        }

        if ( !item.Children.IsDefaultOrEmpty )
        {
            properties[LocalNames.ChildrenDisplay] = "submenu";
        }

        if ( item.Checked is { } selected )
        {
            properties[LocalNames.ToggleType] = item.Radio ? "radio" : "checkmark";
            properties[LocalNames.ToggleState] = selected ? 1 : 0;
        }

        return names.Length == 0
            ? properties
            : properties
                .Where( pair => names.Contains( pair.Key, StringComparer.Ordinal ) )
                .ToDictionary( );
    }

    private static void Missing( MethodContext context ) => context.ReplyError( LocalNames.ComCanonicalDbusmenuErrorInvalidMenuItem, "Unknown menu item" );
}

file static class LocalNames
{
    internal const string AboutToShow = "AboutToShow";

    internal const string AboutToShowGroup = "AboutToShowGroup";

    internal const string Ai = "ai";

    internal const string Aiai = "aiai";

    internal const string Aias = "aias";

    internal const string AIaSv = "a(ia{sv})";

    internal const string AIsvu = "a(isvu)";

    internal const string B = "b";

    internal const string ChildrenDisplay = "children-display";

    internal const string Clicked = "clicked";

    internal const string ComCanonicalDbusmenuErrorInvalidMenuItem = "com.canonical.dbusmenu.Error.InvalidMenuItem";

    internal const string Enabled = "enabled";

    internal const string Event = "Event";

    internal const string EventGroup = "EventGroup";

    internal const string GetGroupProperties = "GetGroupProperties";

    internal const string GetLayout = "GetLayout";

    internal const string GetProperty = "GetProperty";

    internal const string I = "i";

    internal const string Iias = "iias";

    internal const string Isvu = "isvu";

    internal const string Label = "label";

    internal const string TextDirection = "TextDirection";

    internal const string ToggleState = "toggle-state";

    internal const string ToggleType = "toggle-type";

    internal const string Type = "type";

    internal const string UIaSvAv = "u(ia{sv}av)";

    internal const string Version = "Version";

    internal const string Visible = "visible";
}
