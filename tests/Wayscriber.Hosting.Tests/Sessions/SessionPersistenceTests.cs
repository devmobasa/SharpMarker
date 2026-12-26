using Wayscriber.Config.Storage;
using Wayscriber.Domain;
using Wayscriber.Services.Persistence;
using Wayscriber.TestSupport;

namespace Wayscriber.Hosting.Tests;

public sealed partial class SessionPersistenceTests
{
    internal static readonly DateTimeOffset ClockOrigin = new( 2026, 10, 21, 0, 0, 0, TimeSpan.Zero );

    internal sealed class TestDirectory : IDisposable
    {
        private readonly string _root = System.IO.Path.Combine( NativeFiles.ResolvePath( System.IO.Path.GetTempPath( ) ), $"next-runtime-{Guid.NewGuid( )}" );

        internal TestDirectory( ) => Directory.CreateDirectory( _root );

        internal string Path => System.IO.Path.Combine( _root, "session.json" );

        /// <summary>Background saves started by a test may still be closing files; retry briefly before reporting a stuck folder.</summary>
        public void Dispose( )
        {
            for ( var attempt = 1; ; attempt++ )
            {
                try
                {
                    Directory.Delete( _root, true );

                    return;
                }
                catch ( IOException ) when ( attempt < 50 )
                {
                    Thread.Sleep( 100 );
                }
            }
        }
    }
}
