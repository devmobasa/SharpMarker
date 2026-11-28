namespace SharpMarker.Tooling;

public static partial class RegexPatterns
{
    public const string AnonymousSDKB = "^Anonymous:\\s+(\\d+) kB$";

    public const string GetLayerSurfaceWlSurfaceD = "get_layer_surface\\(.*?wl_surface[#@](\\d+)";

    public const string Value09aF40 = "^[0-9a-f]{40}$";

    public const string WlKeyboardDEnterLeaveDSWlSurfaceD = "wl_keyboard[#@]\\d+\\.(enter|leave)\\(\\d+,\\s*wl_surface[#@](\\d+)";

    public const string WlShmPoolDCreateBufferNewIdWlBufferDSDSDSD =
        "wl_shm_pool[#@]\\d+\\.create_buffer\\(new id wl_buffer[#@](\\d+),\\s*\\d+,\\s*(\\d+),\\s*(\\d+),";
}
