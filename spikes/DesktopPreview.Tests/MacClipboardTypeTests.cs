namespace SharpMarker.DesktopPreview.Tests;

public sealed class MacClipboardTypeTests
{
    [Theory]
    [InlineData( "application/x-wayscriber-shapes", "cs.wayscriber.shapes" )]
    [InlineData( "image/png", "public.png" )]
    [InlineData( "image/jpeg", "public.jpeg" )]
    [InlineData( "image/tiff", "public.tiff" )]
    [InlineData( "text/plain", "public.utf8-plain-text" )]
    [InlineData( "text/plain;charset=utf-8", "public.utf8-plain-text" )]
    [InlineData( "public.file-url", "public.file-url" )]
    public void EngineMimeNamesBecomeNativeUniformTypeIdentifiers( string mime, string nativeType )
    {
        Assert.Equal( nativeType, MacShapeClipboard.NativeType( mime ) );
    }
}
