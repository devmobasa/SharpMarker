namespace SharpMarker.Configurator.Tests;

public sealed class TouchSettingsTextTests
{
    [Fact]
    public void EveryTouchKeyKeepsItsEnglishAndChineseText( )
    {
        var english = new EnglishTouchSettingsText( );
        var chinese = new SimplifiedChineseTouchSettingsText( );
        var actual = string.Join( '\n', Enum.GetValues<TouchSettingsText.Key>( ).Select( key =>
            $"{key} | {english.Entries[key]} | {chinese.Entries[key]}" ) );
        const string expected = """
                                Title | Touch | 触摸
                                Description | Touchscreen gestures, pinch to zoom and finger drawing. | 触摸屏手势、双指捏合缩放和手指绘图。
                                Gestures | Two-finger gestures | 双指手势
                                GesturesDescription | Pinch to zoom and drag two fingers to move the view. On a whiteboard or blackboard, a two-finger drag moves the board. | 双指捏合以缩放，双指拖动以移动视图。在白板或黑板上，双指拖动会移动画板。
                                Experimental | Experimental. Try it on your touchscreen before you rely on it. | 实验性功能。请先在触摸屏上试用，再依赖此功能。
                                Undo | Two-finger tap undoes | 双指轻点撤销
                                UndoDescription | A quick tap with two fingers runs Undo. | 用两根手指快速轻点可执行撤销。
                                Redo | Three-finger tap redoes | 三指轻点重做
                                RedoDescription | A quick tap with three fingers runs Redo. Some desktops use three-finger touches for their own gestures; this tap then does nothing. | 用三根手指快速轻点可执行重做。某些桌面会将三指触摸用于自身的手势，此时轻点不会执行任何操作。
                                FingerDrawing | Finger drawing | 手指绘图
                                FingerDrawingDescription | With native tablet input on, a finger that lands while a pen is near, or within a second after, does nothing. A pen tip always takes over from a finger. Without native tablet input the pen cannot be detected, so this works like Always. | 启用原生数位板输入时，若触控笔在附近，或离开后不到 1 秒，落下的手指不会执行任何操作。笔尖始终会接管手指的操作。未启用原生数位板输入时，无法检测触控笔，因此此选项与“始终”相同。
                                NextOpen | Takes effect the next time the overlay opens. | 下次打开叠层时生效。
                                Always | Always | 始终
                                UnlessPenNearby | Unless a pen is nearby | 除非触控笔在附近
                                Never | Never: fingers only move the view | 从不：手指仅移动视图
                                TouchpadPinch | Touchpad pinch zooms | 触控板捏合缩放
                                TouchpadPinchDescription | Pinch with two or more fingers on a touchpad to zoom around the pointer. Independent of Two-finger gestures. | 在触控板上用两根或更多手指捏合，可围绕指针缩放。此选项独立于“双指手势”。
                                """;

        Assert.Equal( expected, actual );
        Assert.Equal( ["always", "unlessPenNearby", "never"], EnumChoices.SerializedTokens( typeof( SharpMarker.Config.FingerDrawing ) ) );
    }

    [Fact]
    public void MissingTouchTextThrowsInsteadOfFallingBack( ) => Assert.Throws<KeyNotFoundException>( ( ) => new IncompleteTouchText( ) );

    private sealed class IncompleteTouchText( ) : TouchSettingsText( new Dictionary<Key, string>( ) );
}
