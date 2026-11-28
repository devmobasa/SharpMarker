namespace SharpMarker.Configurator;

public sealed class SimplifiedChineseTouchSettingsText( ) : TouchSettingsText( Strings )
{
    private static readonly IReadOnlyDictionary<Key, string> Strings = new Dictionary<Key, string>
    {
        [Key.TouchpadPinch] = "触控板捏合缩放",
        [Key.TouchpadPinchDescription] = "在触控板上用两根或更多手指捏合，可围绕指针缩放。此选项独立于“双指手势”。",
        [Key.Title] = "触摸",
        [Key.Description] = "触摸屏手势、双指捏合缩放和手指绘图。",
        [Key.Gestures] = "双指手势",
        [Key.GesturesDescription] = "双指捏合以缩放，双指拖动以移动视图。在白板或黑板上，双指拖动会移动画板。",
        [Key.Experimental] = "实验性功能。请先在触摸屏上试用，再依赖此功能。",
        [Key.Undo] = "双指轻点撤销",
        [Key.UndoDescription] = "用两根手指快速轻点可执行撤销。",
        [Key.Redo] = "三指轻点重做",
        [Key.RedoDescription] = "用三根手指快速轻点可执行重做。某些桌面会将三指触摸用于自身的手势，此时轻点不会执行任何操作。",
        [Key.FingerDrawing] = "手指绘图",
        [Key.FingerDrawingDescription] = "启用原生数位板输入时，若触控笔在附近，或离开后不到 1 秒，落下的手指不会执行任何操作。" +
            "笔尖始终会接管手指的操作。未启用原生数位板输入时，无法检测触控笔，因此此选项与“始终”相同。",
        [Key.NextOpen] = "下次打开叠层时生效。",
        [Key.Always] = "始终",
        [Key.UnlessPenNearby] = "除非触控笔在附近",
        [Key.Never] = "从不：手指仅移动视图"
    };
}
