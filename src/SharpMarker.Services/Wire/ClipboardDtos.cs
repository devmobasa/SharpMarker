using System.Text.Json;

namespace SharpMarker.Services.Wire;

/// <summary>Copied objects on the clipboard: their shapes with a geometry pool, as a session stores them, and the images they show.</summary>
public sealed record ShapeClipboardDto(
    string Kind,
    int SchemaVersion,
    Guid InstanceId,
    long Generation,
    ShapeDto[] Shapes,
    Dictionary<string, JsonElement> GeometryPool,
    ClipboardAssetDto[] Assets );

public sealed record ClipboardAssetDto( string Id, string MediaType, int Width, int Height, byte[] Data );
