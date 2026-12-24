# Windows system clipboard

## Current behavior

Windows drawing text and editable ink share a dedicated Windows clipboard STA with a message pump, one outstanding transfer,
and a two-second request budget. It publishes `CF_UNICODETEXT` and the registered editable-ink format eagerly so Windows owns the
data after copy. Windows canvas PNG export uses the existing Avalonia bitmap clipboard adapter. Paste reads the registered Windows
`PNG` format for image objects and page backgrounds. Configurator has its own path for
copying diagnostic text.
[Windows clipboard adapter](../../src/SharpMarker.App.Windows/WindowsClipboard.cs) · [Windows PNG adapter](../../src/SharpMarker.App.Windows/WindowsImageClipboard.cs)

## Implementation

1. **System text.** The native adapter bounds UTF-16 clipboard reads to 64 KiB before decoding. Empty and busy clipboard results leave
   the active editor selection intact. Late reads are discarded and queued writes check cancellation immediately before publication.
   If a write has entered native publication when the caller times out, it reports an uncertain result and is never retried automatically.
   [Windows clipboard ownership and rendering](https://learn.microsoft.com/en-us/windows/win32/dataxchg/clipboard-operations#delayed-rendering)
2. **Editable ink.** The pinned Avalonia Win32 transfer allocates a managed buffer for the entire native item before returning it to the
   caller. The Windows adapter uses a registered `application/x-wayscriber-shapes` clipboard format with a little-endian payload length
   and the existing versioned shape payload. It checks the native size and payload length before copying, keeps the shared 32 MiB
   payload cap, and leaves shape and image validation to the shared codec off the drawing thread.
   [Avalonia Win32 clipboard conversion](https://raw.githubusercontent.com/AvaloniaUI/Avalonia/5d9e6d1b0e87337f74f233bead580db186412357/src/Windows/Avalonia.Win32/OleDataObjectHelper.cs) ·
   [Shape codec](../../src/SharpMarker.Services/Clipboard/ShapeClipboardCodec.cs) ·
   [Windows clipboard formats](https://learn.microsoft.com/en-us/windows/win32/dataxchg/using-the-clipboard)
3. **Image and file interoperability.** Paste prefers editable ink and falls back to the registered Windows PNG format. The reader
   bounds the native block and removes allocation padding before the shared PNG importer validates the image. Verify bitmap-only formats
   and local file links separately. Keep copied file links and graphics separate from editable shape
   payloads. For background operations that copy only if the clipboard is unchanged, evaluate the Windows clipboard sequence number
   and keep the check and publication together under clipboard ownership. Leave the conditional command unavailable if the chosen
   adapter cannot close that race. [Windows clipboard sequence number](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-getclipboardsequencenumber)

## Acceptance

- Paste text both directions with a Windows text editor, including Unicode, multiline input, clipboard locks, and shutdown. Feed
  oversized text and use a test clipboard owner that delays rendering beyond the request timeout. Verify drawing stays responsive
  and the late text is ignored. Confirm PNG copy and paste still works in an image editor.
- Copy editable ink with an image between two intentionally isolated Wayscriber profiles. Verify geometry, style, and images survive.
  Feed an oversized native item and verify the transport rejects it before reading the full payload and drawing stays responsive.
  Corrupt and unknown payloads should also leave the drawing intact.
- Change the clipboard during a pending operation and confirm it preserves newer content. Test redraw and responsiveness during a large
  clipboard transfer. Keep native reads and writes short and put decoding off the UI thread.
