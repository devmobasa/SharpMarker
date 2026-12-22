using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Services.Styles;

namespace SharpMarker.Services.Tests;

public sealed partial class SettingsDocumentMachineTests
{
    /// <summary>
    /// One document over a file in a temporary directory. Its store reads and writes through file operations that fail or wait on request,
    /// and a second store writes the file as another program would. An edit or a write takes a number, so each one makes a value of its own.
    /// </summary>
    private abstract class DocumentProbe : IDisposable
    {
        private readonly ManualResetEventSlim _writing = new( );

        private readonly ManualResetEventSlim _released = new( true );

        private volatile bool _failReads;

        private volatile bool _failWrites;

        private Exception? _readFault;

        protected DirectoryInfo Root { get; } = Directory.CreateTempSubdirectory( "sm-document-machine-" );

        /// <summary>Reads fail with an I/O error while this is set, as a read the file system refuses does.</summary>
        internal bool FailReads
        {
            set => _failReads = value;
        }

        /// <summary>The next read throws <paramref name="fault"/>, which no store catches, as a fault the document does not expect would.</summary>
        internal void FaultNextRead( Exception fault ) => Volatile.Write( ref _readFault, fault );

        /// <summary>The document's writes wait from now until <see cref="ReleaseWrites"/>, then fail with an I/O error if <paramref name="fail"/>.</summary>
        internal void HoldWrites( bool fail )
        {
            _failWrites = fail;
            _released.Reset( );
        }

        /// <summary>Whether a write of the document's has started, waiting for one for up to ten seconds.</summary>
        internal bool WaitForWrite( ) => _writing.Wait( TimeSpan.FromSeconds( 10 ), TestContext.Current.CancellationToken );

        internal void ReleaseWrites( ) => _released.Set( );

        internal abstract string FilePath { get; }

        internal abstract string Broken { get; }

        internal abstract string NewerSchema { get; }

        internal abstract bool Dirty { get; }

        internal abstract bool SaveConflict { get; }

        internal abstract bool BrokenFile { get; }

        internal abstract DocumentStatus Status { get; }

        internal static DocumentProbe Create( Document document ) => document switch
        {
            Document.Configuration => new ConfigurationProbe( ),
            Document.Styles => new StylesProbe( ),
            _ => throw new ArgumentOutOfRangeException( nameof( document ) )
        };

        internal abstract Task LoadAsync( );

        internal abstract Task<bool> ReloadAsync( bool discard );

        internal abstract Task<bool> FollowAsync( bool keep );

        internal abstract Task<bool> SaveAsync( bool overwrite, bool replaceBrokenFile );

        /// <summary>Restores an edit made from what the file holds now, or, when <paramref name="stale"/>, from other content.</summary>
        internal abstract Task<bool> RestoreAsync( int value, bool stale );

        protected static SettingsVersion DraftVersion( SettingsVersion? current, bool stale )
        {
            Assert.NotNull( current );

            return stale ? current with { Fingerprint = "an earlier file:0" } : current with { Fingerprint = "another file" + Content( current ) };
        }

        /// <summary>The part of a fingerprint that names the bytes, with its separator; the file they are in may be another by now.</summary>
        private static string Content( SettingsVersion version ) => version.Fingerprint[version.Fingerprint.LastIndexOf( ':' )..];

        internal abstract void Edit( int value );

        internal abstract void WriteFromOutside( int value );

        internal void WriteText( string text ) => File.WriteAllText( FilePath, text );

        internal byte[] FileBytes( ) => File.ReadAllBytes( FilePath );

        public void Dispose( )
        {
            _released.Set( );
            Root.Delete( true );
            _writing.Dispose( );
            _released.Dispose( );
        }

        /// <summary>The file operations of the document's store.</summary>
        protected FileOperations Files( ) => FileOperations.Durable with { ReadRegular = Read, WriteNewFile = Write };

        private byte[] Read( string path, long limit )
        {
            if ( Interlocked.Exchange( ref _readFault, null ) is { } fault )
            {
                throw fault;
            }

            if ( _failReads )
            {
                throw new IOException( "The test refuses this read." );
            }

            return FileOperations.Durable.ReadRegular( path, limit );
        }

        private void Write( string path, Action<Stream> write )
        {
            _writing.Set( );
            Assert.True( _released.Wait( TimeSpan.FromSeconds( 10 ) ) );
            if ( _failWrites )
            {
                throw new IOException( "The test refuses this write." );
            }

            FileOperations.Durable.WriteNewFile( path, write );
        }
    }

    private sealed class ConfigurationProbe : DocumentProbe
    {
        private readonly AppPaths _paths;

        private readonly ConfigurationDocument _document;

        private readonly ConfigurationStore _outside;

        internal ConfigurationProbe( )
        {
            _paths = new AppPaths( Root.FullName, Root.FullName, Root.FullName, Root.FullName );
            Directory.CreateDirectory( Path.GetDirectoryName( _paths.Config )! );
            _document = new ConfigurationDocument( new ConfigurationStore( _paths, files: Files( ) ) );
            _outside = new ConfigurationStore( _paths );
        }

        internal override string FilePath => _paths.Config;

        internal override string Broken => "{ broken";

        internal override string NewerSchema => "{\"schemaVersion\":999}";

        internal override bool Dirty => _document.Dirty;

        internal override bool SaveConflict => _document.SaveConflict;

        internal override bool BrokenFile => _document.BrokenFile;

        internal override DocumentStatus Status => _document.StatusInfo;

        internal override Task LoadAsync( ) => _document.LoadAsync( );

        internal override Task<bool> ReloadAsync( bool discard ) => _document.ReloadAsync( discard );

        internal override Task<bool> FollowAsync( bool keep ) => _document.FollowAsync( keep );

        internal override Task<bool> SaveAsync( bool overwrite, bool replaceBrokenFile ) => _document.SaveAsync( overwrite, replaceBrokenFile );

        internal override Task<bool> RestoreAsync( int value, bool stale )
        {
            var loaded = _outside.Load( );

            return _document.RestoreAsync( new( Thickness( loaded.Config, value ), DraftVersion( loaded.Version, stale ) ) );
        }

        internal override void Edit( int value ) => _document.Update( config => Thickness( config, value ) );

        internal override void WriteFromOutside( int value )
        {
            var written = new ConfigurationStore( _paths ).Save( Thickness( new AppConfig( ), value ) );

            Assert.True( written.Success );
        }

        private static AppConfig Thickness( AppConfig config, int value ) => config with { Drawing = config.Drawing with { DefaultThickness = value } };
    }

    private sealed class StylesProbe : DocumentProbe
    {
        private readonly StyleLibraryDocument _document;

        private readonly StyleLibraryStore _outside;

        internal StylesProbe( )
        {
            FilePath = Path.Combine( Root.FullName, "styles.json" );
            _document = new StyleLibraryDocument( new StyleLibraryStore( FilePath, Files( ) ) );
            _outside = new StyleLibraryStore( FilePath );
        }

        internal override string FilePath { get; }

        internal override string Broken => "{ not json";

        internal override string NewerSchema => "{\"schemaVersion\":99}";

        internal override bool Dirty => _document.Dirty;

        internal override bool SaveConflict => _document.SaveConflict;

        internal override bool BrokenFile => _document.BrokenFile;

        internal override DocumentStatus Status => _document.StatusInfo;

        internal override Task LoadAsync( ) => _document.LoadAsync( );

        internal override Task<bool> ReloadAsync( bool discard ) => _document.ReloadAsync( discard );

        internal override Task<bool> FollowAsync( bool keep ) => _document.FollowAsync( keep );

        internal override Task<bool> SaveAsync( bool overwrite, bool replaceBrokenFile ) => _document.SaveAsync( overwrite, replaceBrokenFile );

        internal override Task<bool> RestoreAsync( int value, bool stale )
        {
            var loaded = _outside.Load( );

            return _document.RestoreAsync( new( WithPalette( StyleLibrary.BuiltIns, value ), DraftVersion( loaded.Version, stale ) ) );
        }

        internal override void Edit( int value ) => _document.Update( library => WithPalette( library, value ) );

        internal override void WriteFromOutside( int value )
        {
            var written = new StyleLibraryStore( FilePath ).Save( WithPalette( StyleLibrary.BuiltIns, value ) );

            Assert.True( written.Success );
        }

        private static StyleLibrary WithPalette( StyleLibrary library, int value )
        {
            var name = "Palette " + value.ToString( CultureInfo.InvariantCulture );

            return library with { Palettes = library.Palettes.Add( new ColorPalette( name, [new Rgba( 1, 2, 3 )] ) ) };
        }
    }
}
