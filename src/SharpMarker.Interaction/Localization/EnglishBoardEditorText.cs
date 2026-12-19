namespace SharpMarker.Interaction.Localization;

public sealed partial class EnglishBoardEditorText : BoardEditorText
{
    public EnglishBoardEditorText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        RenameHint = transform( "Name the board; Enter keeps it, Escape cancels." );
        ThisSessionSBoard = transform( "This session's board" );
        Name = transform( "Name" );
        RenameTheBoard = transform( "Rename the board" );
        LiveDesktopBoardStaysClear = transform( "The live desktop's board stays clear, without paper." );
        PinnedToTheTop = transform( "Pinned to the top" );
        SaveItsPages = transform( "Save its pages" );
        Cancel = transform( "Cancel" );
        Done = transform( "Done" );
        ColourHeading = transform( "Colour" );
        ClearTheLiveDesktopShowsThrough = transform( "Clear: the live desktop shows through" );
        Custom = transform( "Custom…" );
        ChooseAnyColour = transform( "Choose any colour" );
        PaperHeading = transform( "Paper" );
        Spacing = transform( "Spacing" );
        ClearBoardHidesItsPaper = transform( "A clear board keeps its paper but does not show it." );
        PenHeading = transform( "Pen" );
        Pen = transform( "Pen" );
        KeepMine = transform( "Keep mine" );
        KeepTheColourYouHave = transform( "Keep the colour you have" );
        ThisColour = transform( "This colour" );
        GiveThePenAColourOfTheBoardS = transform( "Give the pen a colour of the board's" );
        Contrast = transform( "Contrast" );
        BlackOnALightBoardWhiteOnADark = transform( "Black on a light board, white on a dark one" );
        Colour = transform( "Colour" );
    }

    public override string ThisSessionSBoard { get; }

    public override string Name { get; }

    public override string RenameTheBoard { get; }

    public override string LiveDesktopBoardStaysClear { get; }

    public override string PinnedToTheTop { get; }

    public override string SaveItsPages { get; }

    public override string Cancel { get; }

    public override string Done { get; }

    public override string ColourHeading { get; }

    public override string ClearTheLiveDesktopShowsThrough { get; }

    public override string Custom { get; }

    public override string ChooseAnyColour { get; }

    public override string PaperHeading { get; }

    public override string Spacing { get; }

    public override string ClearBoardHidesItsPaper { get; }

    public override string PenHeading { get; }

    public override string Pen { get; }

    public override string KeepMine { get; }

    public override string KeepTheColourYouHave { get; }

    public override string ThisColour { get; }

    public override string GiveThePenAColourOfTheBoardS { get; }

    public override string Contrast { get; }

    public override string BlackOnALightBoardWhiteOnADark { get; }

    public override string Colour { get; }
}
