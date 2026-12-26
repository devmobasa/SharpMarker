using Wayscriber.Platform.Wayland;
using Wayscriber.Services.Capture;
using Wayscriber.Services.Updates;

namespace Wayscriber.App.Tests;

/// <summary>Test-only English views keep the frozen pre-extraction golden sources unchanged after the production accessors are removed.</summary>
internal static class EnglishGoldenAdapters
{
    extension( CaptureDeliveryResult result )
    {
        internal string Text => result.Feedback.Format( UiText.English );
    }

    extension( DesktopCaptureResult result )
    {
        internal string? Error => result.Failure?.Format( UiText.English );
    }

    extension( UpdateResult result )
    {
        internal string Message => result.Feedback.Format( UiText.English );
    }
}
