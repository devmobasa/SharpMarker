using System.Runtime.InteropServices;

namespace SharpMarker.Tooling;

public static partial class FontSubset
{
    // Handles never leave this synchronous owner. Each release uses the same system library that allocated it.
    private sealed class Handle : SafeHandle
    {
        private readonly Action<nint> _release;

        internal Handle( nint value, Action<nint> release ) : base( nint.Zero, true )
        {
            _release = release;
            SetHandle( value );
            if ( IsInvalid )
            {
                throw new InvalidDataException( "HarfBuzz could not allocate a font subset object." );
            }
        }

        public override bool IsInvalid => handle == nint.Zero;

        protected override bool ReleaseHandle( )
        {
            _release( handle );

            return true;
        }
    }

    private static partial class Native
    {
        [LibraryImport( LocalNames.HarfBuzz, EntryPoint = "hb_blob_create_from_file_or_fail", StringMarshalling = StringMarshalling.Utf8 )]
        internal static partial nint BlobFromFile( string file );

        [LibraryImport( LocalNames.HarfBuzz, EntryPoint = "hb_blob_destroy" )]
        internal static partial void DestroyBlob( nint blob );

        [LibraryImport( LocalNames.HarfBuzz, EntryPoint = "hb_blob_get_data" )]
        internal static partial nint BlobData( Handle blob, out uint length );

        [LibraryImport( LocalNames.HarfBuzz, EntryPoint = "hb_face_count" )]
        internal static partial uint FaceCount( Handle blob );

        [LibraryImport( LocalNames.HarfBuzz, EntryPoint = "hb_face_create" )]
        internal static partial nint CreateFace( Handle blob, uint index );

        [LibraryImport( LocalNames.HarfBuzz, EntryPoint = "hb_face_destroy" )]
        internal static partial void DestroyFace( nint face );

        [LibraryImport( LocalNames.HarfBuzz, EntryPoint = "hb_face_reference_blob" )]
        internal static partial nint FaceBlob( Handle face );

        [LibraryImport( LocalNames.HarfBuzz, EntryPoint = "hb_face_collect_unicodes" )]
        internal static partial void CollectUnicodes( Handle face, Handle set );

        [LibraryImport( LocalNames.HarfBuzz, EntryPoint = "hb_set_create" )]
        internal static partial nint CreateSet( );

        [LibraryImport( LocalNames.HarfBuzz, EntryPoint = "hb_set_destroy" )]
        internal static partial void DestroySet( nint set );

        [LibraryImport( LocalNames.HarfBuzz, EntryPoint = "hb_set_has" )]
        internal static partial int SetHas( Handle set, uint scalar );

        [LibraryImport( LocalNames.HarfBuzz, EntryPoint = "hb_set_add" )]
        internal static partial void SetAdd( nint set, uint scalar );

        [LibraryImport( LocalNames.Subset, EntryPoint = "hb_subset_input_create_or_fail" )]
        internal static partial nint CreateInput( );

        [LibraryImport( LocalNames.Subset, EntryPoint = "hb_subset_input_destroy" )]
        internal static partial void DestroyInput( nint input );

        [LibraryImport( LocalNames.Subset, EntryPoint = "hb_subset_input_unicode_set" )]
        internal static partial nint UnicodeSet( Handle input );

        [LibraryImport( LocalNames.Subset, EntryPoint = "hb_subset_input_set" )]
        internal static partial nint InputSet( Handle input, int setType );

        [LibraryImport( LocalNames.HarfBuzz, EntryPoint = "hb_set_add_range" )]
        internal static partial void SetAddRange( nint set, uint first, uint last );

        [LibraryImport( LocalNames.Subset, EntryPoint = "hb_subset_or_fail" )]
        internal static partial nint Subset( Handle face, Handle input );
    }
}

file static class LocalNames
{
    internal const string HarfBuzz = "libharfbuzz.so.0";

    internal const string Subset = "libharfbuzz-subset.so.0";
}
