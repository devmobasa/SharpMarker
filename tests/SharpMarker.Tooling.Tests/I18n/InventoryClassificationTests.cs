using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class InventoryClassificationTests
{
    [Theory]
    [InlineData( "Panel.cs", "[JsonPropertyName(\"wire\")] class Panel { string Title => \"Help\"; }", "wire", "Help" )]
    [InlineData( "Panel.cs", "class Panel { [SettlesNothing(\"why\")] string Title() => \"Help\"; }", "why", "Help" )]
    [InlineData( "Panel.cs", "[DisplayName(\"Help\")] class Panel { void Fail() { throw new ArgumentException(\"diagnostic\"); } }",
        "diagnostic", "Help" )]
    [InlineData( "Panel.cs", "class Panel { void Show() { logger.LogWarning(\"diagnostic\"); logger.Show(\"Help\"); } }", "diagnostic", "Help" )]
    [InlineData( "Names/ProtocolNames.cs", "static class ProtocolNames { const string Id = \"wire\"; static string Title => \"Help\"; }",
        "wire", "Help" )]
    [InlineData( "Text.cs", "class EnglishPanelText : PanelText { string Title => \"Help\"; } class Panel { string Title => \"Help nearby\"; }",
        "Help", "Help nearby" )]
    [InlineData( "Text.cs", "class SimplifiedChinesePanelText : PanelText { string Title => \"帮助\"; } class Panel { string Title => \"附近的帮助\"; }",
        "帮助", "附近的帮助" )]
    [InlineData( "Text.cs", "class PanelText { public static PanelText English { get; } = new() { Title = \"Help\" }; string Other => \"Help nearby\"; }",
        "Help", "Help nearby" )]
    [InlineData( "Text.cs",
        "class PanelText { public static PanelText SimplifiedChinese { get; } = new() { Title = \"帮助\" }; string Other => \"附近的帮助\"; }",
        "帮助", "附近的帮助" )]
    [InlineData( "Text.cs", """
        class EnglishPanelText : PanelText { public EnglishPanelText() : base(Labels.Captions) {} }
        static class Labels
        {
            public static string[] Captions { get; } = ["Help"];
            public static string Other => "Help nearby";
        }
        """, "Help", "Help nearby" )]
    [InlineData( "Text.cs", """
        class SimplifiedChinesePanelText : PanelText { public SimplifiedChinesePanelText() : base(Labels.Captions) {} }
        static class Labels
        {
            public static string[] Captions { get; } = ["帮助"];
            public static string Other => "附近的帮助";
        }
        """, "帮助", "附近的帮助" )]
    [InlineData( "Panel.cs", "static class LocalNames { const string Id = \"panel:id\"; const string Title = \"Help\"; }", "panel:id", "Help" )]
    [InlineData( "Panel.cs", "class Panel { string Title(string id) => id == \"wire\" ? \"Help\" : null; }", "wire", "Help" )]
    [InlineData( "Panel.cs", "class Panel { string Title(string id) => id switch { \"wire\" => \"Help\", _ => null }; }", "wire", "Help" )]
    [InlineData( "Names/CliOptions.cs", "static class CliOptions { const string Config = \"--config\"; const string Caption = \"Help\"; }",
        "--config", "Help" )]
    [InlineData( "Names/EnvironmentNames.cs", "static class EnvironmentNames { const string Locale = \"LC_ALL\"; string Title => \"Help\"; }",
        "LC_ALL", "Help" )]
    [InlineData( "Names/CommandIds.cs", "class CommandIds { CommandId Id = new(\"wire\"); string Title => \"Help\"; }", "wire", "Help" )]
    [InlineData( "Names/CommandIds.cs", "static class CommandIds { const string Id = \"wire\"; const string Caption = \"Help\"; }", "wire", "Help" )]
    [InlineData( "Names/JsonFields.cs", "static class JsonFields { const string Id = \"wire\"; const string Caption = \"Help\"; }", "wire", "Help" )]
    [InlineData( "Panel.cs", "class Panel { object Id => new CommandId(\"wire\"); string Title => \"Help\"; }", "wire", "Help" )]
    [InlineData( "Panel.cs", "class Panel { object Layout => new ColumnDefinitions(\"*,Auto\"); string Title => \"Help\"; }", "*,Auto", "Help" )]
    [InlineData( "Panel.cs", "class Panel { object Layout => new RowDefinitions(\"*,Auto\"); string Title => \"Help\"; }", "*,Auto", "Help" )]
    [InlineData( "Panel.cs", "class Panel { object Icon => Geometry.Parse(\"M 0 0 L 1 1\"); string Title => \"Help\"; }", "M 0 0 L 1 1", "Help" )]
    [InlineData( "Panel.cs", "class Panel { IEnumerable<(IBrush Brush, string[] Keys)> FluentBrushes() { " +
        "var caption = \"Help\"; yield return (Brushes.Black, [\"TextControlForeground\"]); } }", "TextControlForeground", "Help" )]
    [InlineData( "Panel.cs", "class KeyChords { string Token(Key k) => k switch { Key.Tab => \"Tab\", _ => \"Help\" }; }", "Tab", "Help" )]
    [InlineData( "Panel.cs", "class KeyChords { void TryParseChord() { parts.Add(\"Ctrl\"); Show(\"Help\"); } }", "Ctrl", "Help" )]
    [InlineData( "Panel.cs", "class KeybindingRecorder { void PreviewText() { parts.Add(\"Super\"); Show(\"Help\"); } }", "Super", "Help" )]
    [InlineData( "Panel.cs", "class KeybindingSyntax { void BuildDisplayLabel() { parts.Add(\"Alt\"); Show(\"Help\"); } }", "Alt", "Help" )]
    [InlineData( "Panel.cs", "class MouseButtonNames { object Labels = new[] { (Back, \"Mouse Back\"), (Help, \"Help\") }; }", "Mouse Back", "Help" )]
    [InlineData( "Panel.cs", "class MouseButtonNames { string[] PrimaryNames = [\"MouseLeft\", \"Help\"]; }", "MouseLeft", "Help" )]
    [InlineData( "Panel.cs", "class ToolbarLayoutSettings { object Rows = [new(ToolbarLayoutSetting.Presets, \"presets\", \"Show presets\")]; }",
        "presets", "Show presets" )]
    [InlineData( "Panel.cs", "class Panel { void Theme() { ThemeStyles.State(\":pointerover\", Prop, Value); Show(\"Help\"); } }",
        ":pointerover", "Help" )]
    [InlineData( "Panel.cs", "class Panel { void Theme() { selector.OfType<Button>().Class(\":focus-visible\"); Show(\"Help\"); } }",
        ":focus-visible", "Help" )]
    [InlineData( "Panel.cs", "class SettingsTheme { void Theme() { State(\":pointerover\", Prop, Value); Show(\"Help\"); } }",
        ":pointerover", "Help" )]
    [InlineData( "Panel.cs", "class SettingsTheme { void Theme() { Part(\":checked\", PartName, Prop, Value); Show(\"Help\"); } }",
        ":checked", "Help" )]
    public void NonDisplayRolesLeaveNeighbouringUiTextVisible( string file, string code, string classified, string visible )
    {
        var root = Directory.CreateTempSubdirectory( );
        try
        {
            var path = Path.Combine( root.FullName, "src", "SharpMarker.Interaction", file );
            Directory.CreateDirectory( Path.GetDirectoryName( path )! );
            File.WriteAllText( path, code );
            var report = StringInventory.Scan( root.FullName );
            var diagnostic = Assert.Single( report.Entries, entry => entry.Text == classified );
            Assert.True( diagnostic.Allowed );
            Assert.NotNull( diagnostic.Classification );
            Assert.False( Assert.Single( report.Entries, entry => entry.Text == visible ).Allowed );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Theory]
    [InlineData( "Panel.cs", "static class LocalNames { const string Caption = \"Help\"; }" )]
    [InlineData( "Names/Panel.cs", "static class Panel { const string Caption = \"Help\"; }" )]
    [InlineData( "Names/ProtocolNames.cs", "static class ProtocolNames { const string Title = \"Help\"; }" )]
    [InlineData( "Names/ProtocolNames.cs", "static class ProtocolNames { const string Explanatory = \"choose a tool\"; }" )]
    [InlineData( "Panel.cs", "class EnglishPanelText { string Caption => \"Help\"; }" )]
    [InlineData( "Panel.cs", "class SimplifiedChinesePanelText { string Caption => \"帮助\"; }" )]
    [InlineData( "Panel.cs", "class Panel { public static Panel English { get; } = new() { Title = \"Help\" }; }" )]
    [InlineData( "Panel.cs", "class PanelText { public PanelText English { get; } = new() { Title = \"Help\" }; }" )]
    [InlineData( "Panel.cs", "class PanelText { public static PanelText Default { get; } = new() { Title = \"Help\" }; }" )]
    [InlineData( "Panel.cs", "class ChinesePanelText : PanelText { string Caption => \"帮助\"; }" )]
    [InlineData( "Panel.cs", """
        class EnglishPanelText : PanelText {}
        static class Labels { public static string[] Captions { get; } = ["Help"]; }
        """ )]
    [InlineData( "Panel.cs", """
        class Panel : PanelText { public Panel() : base(Labels.Captions) {} }
        static class Labels { public static string[] Captions { get; } = ["Help"]; }
        """ )]
    [InlineData( "Panel.cs", """
        namespace A
        {
            class EnglishPanelText : PanelText { public EnglishPanelText() : base(Labels.Captions) {} }
            static class Labels { public static string[] Captions { get; } = []; }
        }
        namespace B { static class Labels { public static string[] Captions { get; } = ["Help"]; } }
        """ )]
    [InlineData( "Panel.cs", "class Panel { string Caption => new InvalidOperationException(Format(\"Help\")).Message; }" )]
    [InlineData( "Names/CliOptions.cs", "static class CliOptions { const string Id = \"Help\"; }" )]
    [InlineData( "Names/EnvironmentNames.cs", "static class EnvironmentNames { const string Id = \"choose a tool\"; }" )]
    [InlineData( "Names/CommandIds.cs", "class CommandIds { CommandCaption Caption = new(\"Help\"); }" )]
    [InlineData( "Names/CommandIds.cs", "static class CommandIds { const string Id = \"choose a tool\"; }" )]
    [InlineData( "Panel.cs", "class Panel { object Id => new CommandId(Format(\"Help\")); }" )]
    [InlineData( "Panel.cs", "class Panel { object Layout => new TextBlock(\"Help\"); }" )]
    [InlineData( "Panel.cs", "class Panel { object Layout => new ColumnDefinitions(Caption(\"Help\")); }" )]
    [InlineData( "Panel.cs", "class Panel { object Icon => Geometry.Parse(Caption(\"Help\")); }" )]
    [InlineData( "Panel.cs", "class Panel { object Icon => Text.Parse(\"Help\"); }" )]
    [InlineData( "Panel.cs", "class Panel { IEnumerable<(IBrush Brush, string[] Keys)> FluentBrushes() { " +
        "yield return (Caption(\"Help\"), []); } }" )]
    [InlineData( "Panel.cs", "class Panel { IEnumerable<(string Caption, string[] Items)> FluentBrushes() { " +
        "yield return (\"\", [\"Help\"]); } }" )]
    [InlineData( "Commands/CommandSpecifications.cs", "static class CommandSpecifications { static string Label => \"Help\"; }" )]
    [InlineData( "Panel.cs", "class KeyChords { string Caption => \"Ctrl\"; }" )]
    [InlineData( "Panel.cs", "class KeybindingRecorder { void Show() { parts.Add(\"Super\"); } }" )]
    [InlineData( "Panel.cs", "class Panel { void Theme() { ThemeStyles.State(Caption(\"Help\"), Prop, Value); } }" )]
    [InlineData( "Panel.cs", "class Panel { void Show() { text.Class(\":caption\"); } }" )]
    [InlineData( "Panel.cs", "class Panel { void Show() { State(\":caption\", Prop, Value); } }" )]
    public void CaptionConstantsAndNestedDisplayCallsAreNotClassified( string file, string code )
    {
        var root = Directory.CreateTempSubdirectory( );
        try
        {
            var path = Path.Combine( root.FullName, "src", "SharpMarker.Interaction", file );
            Directory.CreateDirectory( Path.GetDirectoryName( path )! );
            File.WriteAllText( path, code );
            Assert.False( Assert.Single( StringInventory.Scan( root.FullName ).Entries ).Allowed );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Theory]
    [InlineData( """
        static partial class CommandSpecifications { static object Row() => new("Help", ["F1"]); }
        static class LocalNames { const string Caption = "Help nearby"; }
        """ )]
    [InlineData( """
        static partial class CommandSpecifications { static object Row() => new("Help", ["F1"]) { HelpBindingOverride = "Help nearby" }; }
        """ )]
    public void TheCommandTableIsCoveredButNotItsGestureTextsOrOtherClassesOfItsFiles( string code )
    {
        var root = Directory.CreateTempSubdirectory( );
        try
        {
            var directory = Directory.CreateDirectory( Path.Combine( root.FullName, "src", "SharpMarker.Config", "Commands" ) );
            File.WriteAllText( Path.Combine( directory.FullName, "CommandSpecifications.Panel.cs" ), code );

            var report = StringInventory.Scan( root.FullName );

            Assert.Equal( ["Help", "F1"], report.Entries.Where( entry => entry.Classification is not null ).Select( entry => entry.Text ) );
            Assert.False( Assert.Single( report.Entries, entry => entry.Text == "Help nearby" ).Allowed );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void CliOwnershipDoesNotExemptAnOverlayWithTheSameClassName( )
    {
        var root = Directory.CreateTempSubdirectory( );
        try
        {
            foreach ( var project in new[] { "SharpMarker.App", "SharpMarker.Interaction" } )
            {
                var directory = Directory.CreateDirectory( Path.Combine( root.FullName, "src", project, "CommandLine" ) );
                File.WriteAllText( Path.Combine( directory.FullName, "Help.cs" ), "class Help { string Title => \"Help\"; }" );
            }

            var report = StringInventory.Scan( root.FullName );
            Assert.True( Assert.Single( report.Entries, entry => entry.Surface == "App/CommandLine" ).Allowed );
            Assert.False( Assert.Single( report.Entries, entry => entry.Surface == "Interaction/CommandLine" ).Allowed );
        }
        finally
        {
            root.Delete( true );
        }
    }
}
