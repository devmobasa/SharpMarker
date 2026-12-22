namespace SharpMarker.Configurator;

public sealed partial class EnglishEditorText
{
    public override string WindowsUpdatesDescription => _changesTransform( "Choose whether Wayscriber looks for new releases by itself." );

    public override string WindowsUpdateCheckHelp =>
        _changesTransform( "Check the release feed while the ink is hidden. Nothing is downloaded. Off by default." );

    public override string WindowsUpdateNotifyHelp =>
        _changesTransform( "Show each newer release once in the controls window. The tray menu lists it either way." );
}
