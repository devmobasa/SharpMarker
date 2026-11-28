using System.Collections.Immutable;
using System.Text.Json.Nodes;

namespace SharpMarker.Config;

public static partial class WayscriberSettings
{
    private static bool IsCompoundKey( string key ) => key is "session.autosave_enabled" or "session.autosave_interval_ms" or
        "arrow.style" or "arrow.head_at_end" or "ui.toolbar.top_minimized" or "ui.toolbar.top_display_mode" or
        "ui.toolbar.show_step_section" or "history.custom_section_enabled";

    private static AppConfig ApplyCompounds( (string Key, JsonNode? Value)[] fields, AppConfig current, ImmutableArray<ImportEntry>.Builder entries )
    {
        var valid = new Dictionary<string, JsonNode?>( StringComparer.Ordinal );
        foreach ( var (key, value) in fields.Where( field => IsCompoundKey( field.Key ) ) )
        {
            var target = Target( key )!;
            // Validate each authored member separately, then resolve each destination once from the complete valid source table.
            var disposition = Apply( current, key, target, value ) is null ? ImportDisposition.Invalid : ImportDisposition.Mapped;
            entries.Add( new( key, target, disposition ) );
            if ( disposition == ImportDisposition.Mapped )
            {
                valid.Add( key, value );
            }
        }

        current = ApplyAutosave( valid, current );
        current = ApplyArrow( valid, current );
        current = ApplyToolbar( valid, current );

        return current;
    }

    private static AppConfig ApplyAutosave( Dictionary<string, JsonNode?> source, AppConfig current )
    {
        var enabled = source.GetValueOrDefault( "session.autosave_enabled" )?.GetValue<bool>( );
        var seconds = current.Session.AutosaveSeconds;
        if ( source.TryGetValue( "session.autosave_interval_ms", out var interval ) )
        {
            seconds = ConvertValue( "session.autosave_interval_ms", interval )!.GetValue<int>( );
        }

        if ( enabled == false )
        {
            seconds = 0;
        }
        else if ( enabled == true && seconds == 0 )
        {
            seconds = SessionLimits.DefaultAutosaveSeconds;
        }

        return current with { Session = current.Session with { AutosaveSeconds = seconds } };
    }

    private static AppConfig ApplyArrow( Dictionary<string, JsonNode?> source, AppConfig current )
    {
        var heads = current.Drawing.ArrowHeads;
        if ( source.TryGetValue( "arrow.head_at_end", out var end ) )
        {
            heads = end!.GetValue<bool>( ) ? DefaultArrowHeads.End : DefaultArrowHeads.Start;
        }

        var style = current.Drawing.ArrowStyle;
        if ( source.TryGetValue( "arrow.style", out var value ) )
        {
            var token = value!.GetValue<string>( );
            style = Enum.Parse<DefaultArrowStyle>( ConvertToken( "arrow.style", token ), ignoreCase: true );
            if ( token == "double" )
            {
                heads = DefaultArrowHeads.Both;
            }
        }

        return current with { Drawing = current.Drawing with { ArrowStyle = style, ArrowHeads = heads } };
    }

    private static AppConfig ApplyToolbar( Dictionary<string, JsonNode?> source, AppConfig current )
    {
        var display = current.Toolbar.Display;
        if ( source.TryGetValue( "ui.toolbar.top_display_mode", out var mode ) )
        {
            display = Enum.Parse<ToolbarDisplay>( ConvertToken( "ui.toolbar.top_display_mode", mode!.GetValue<string>( ) ), ignoreCase: true );
        }
        else if ( source.TryGetValue( "ui.toolbar.top_minimized", out var minimized ) )
        {
            display = minimized!.GetValue<bool>( ) ? ToolbarDisplay.Micro : ToolbarDisplay.Full;
        }

        var step = current.Toolbar.StepSection;
        if ( source.ContainsKey( "ui.toolbar.show_step_section" ) || source.ContainsKey( "history.custom_section_enabled" ) )
        {
            var visible = source.GetValueOrDefault( "ui.toolbar.show_step_section" )?.GetValue<bool>( ) ?? true;
            var enabled = source.GetValueOrDefault( "history.custom_section_enabled" )?.GetValue<bool>( ) ?? true;
            step = visible && enabled;
        }

        return current with { Toolbar = current.Toolbar with { Display = display, StepSection = step } };
    }
}
