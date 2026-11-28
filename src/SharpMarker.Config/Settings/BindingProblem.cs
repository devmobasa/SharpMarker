namespace SharpMarker.Config;

/// <summary>The reason a binding cannot be parsed or recorded, with the input token kept verbatim.</summary>
public enum BindingProblemKind
{
    Empty,
    NoTokens,
    MultipleKeys,
    PrimaryMouse,
    UnsupportedKey,
    NoKey,
    Super,
    CannotBind,
    ShiftedSymbol
}

public sealed record BindingProblem( BindingProblemKind Kind, string Input = "" )
{
    /// <summary>Invariant English for command-line and diagnostic consumers; windows format the structured problem with selected text.</summary>
    public string FormatDiagnostic( ) => Kind switch
    {
        BindingProblemKind.Empty => "Binding is empty.",
        BindingProblemKind.NoTokens => "Binding contains no tokens.",
        BindingProblemKind.MultipleKeys => $"Multiple keys specified in binding '{Input}'.",
        BindingProblemKind.PrimaryMouse => "The left, right and middle buttons draw and click; bind a side button instead",
        BindingProblemKind.UnsupportedKey => $"Unsupported key '{Input}'.",
        BindingProblemKind.NoKey => $"No key specified in binding '{Input}'.",
        _ => throw new InvalidOperationException( "Recorder problems are formatted by the companion." )
    };
}
