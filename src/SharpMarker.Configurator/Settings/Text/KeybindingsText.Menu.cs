namespace SharpMarker.Configurator;

public abstract partial class KeybindingsText
{
    public abstract string ResetAllMenu { get; }

    public abstract string More { get; }

    public abstract string CopyConfigPath { get; }

    public abstract string CopyChangedJson { get; }

    public abstract string CopyLuaBind { get; }

    public abstract string CopyConfBind { get; }

    public abstract string BindNeedsValue { get; }

    public abstract string SuperAdded { get; }

    public abstract string ChangesFromDefaults( int count );
}
