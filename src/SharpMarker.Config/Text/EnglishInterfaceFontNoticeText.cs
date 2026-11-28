namespace SharpMarker.Config;

public sealed class EnglishInterfaceFontNoticeText : InterfaceFontNoticeText
{
    public override string MissingFonts =>
        "Simplified Chinese (简体中文) needs a CJK font. Install: Arch: noto-fonts-cjk; " +
        "Debian/Ubuntu: fonts-noto-cjk; Fedora: google-noto-sans-cjk-fonts. Restart Wayscriber after installing fonts.";
}
