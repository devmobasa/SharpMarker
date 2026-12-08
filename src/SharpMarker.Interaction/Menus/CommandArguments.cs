using SharpMarker.Config;

namespace SharpMarker.Interaction.Menus;

public enum CommandValueKind
{
    Board, Page, Session, Preset, Colour, Choice, Number, Text, Boolean
}

/// <summary>The values a command can take from an external caller.</summary>
public static partial class CommandArguments
{
    public static CommandValueKind? Kind( string name ) => name switch
    {
        PaletteCommandNames.Board or CommandNames.SwitchBoard => CommandValueKind.Board,
        PaletteCommandNames.Page => CommandValueKind.Page,
        PaletteCommandNames.Session => CommandValueKind.Session,
        PaletteCommandNames.Preset or CommandNames.ApplyStylePreset or CommandNames.ChooseStylePreset => CommandValueKind.Preset,
        PaletteCommandNames.Colour or CommandNames.SetDrawingColor or CommandNames.SetSelectionStrokeColor or CommandNames.SetSelectionBackground =>
            CommandValueKind.Colour,
        CommandNames.SetSelectionText or CommandNames.RenameScene or CommandNames.RenameBoard => CommandValueKind.Text,
        CommandNames.SetSelectionFill or CommandNames.SetDrawingFill => CommandValueKind.Colour,
        PaletteCommandNames.UseSeveralMonitors => CommandValueKind.Boolean,
        CommandNames.SetDrawingThickness or CommandNames.SetDrawingOpacity or CommandNames.SetDrawingFontSize or
            CommandNames.SetSelectionThickness or CommandNames.SetSelectionOpacity or CommandNames.SetSelectionFontSize or
            CommandNames.SetSelectionCalloutRadius or CommandNames.SetSelectionArrowHeadLength or CommandNames.SetSelectionArrowHeadAngle =>
            CommandValueKind.Number,
        _ => PaletteCommands.StepKind( name ) is null ? null : CommandValueKind.Choice
    };

    public static bool CanCall( CommandSpecification command ) => command.Exposure != CommandVisibility.None &&
        (Kind( command.Name ) is not null || command is { Bindable: true, RequiresValue: false });

    public static bool RequiresValue( CommandSpecification command ) => command.RequiresValue ||
        Kind( command.Name ) is not null && !HasValueDefault( command.Name );

    private static bool HasValueDefault( string name ) => name is CommandNames.ApplyStylePreset or CommandNames.ChooseStylePreset or
        CommandNames.OpenInterfaceLanguage or CommandNames.RenameScene or CommandNames.RenameBoard;
}
