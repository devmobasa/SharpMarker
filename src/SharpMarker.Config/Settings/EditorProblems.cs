namespace SharpMarker.Config;

/// <summary>Why a board template cannot be used. The display owner supplies the wording.</summary>
public enum BoardTemplateProblem
{
    InvalidId, InvalidName, InvalidColor, InvalidPenColor, UnknownPaper, InvalidSpacing, PenNeedsBoardColor, InvalidDesktopBoard
}

/// <summary>Why a render profile draft cannot be written. The display owner supplies the wording.</summary>
public enum RenderProfileProblem
{
    InvalidId, InvalidMapping, DuplicateId
}
