using System.Text.Json.Serialization;

namespace EntraSample.Events.Contracts;

/// <summary>
/// Contracts layer: the wire-format twin of the domain's lifecycle status. The converter
/// attribute fixes the wire format to the contract's lowercase names (`draft`, `published`,
/// `cancelled`) — the identical pattern as the domain enum, so the JSON on the wire is
/// byte-identical to Phase 1. Contracts references no other assembly (Constitution Article I
/// addendum); the Api project maps between this DTO and the domain enum.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<EventProgramStatusDto>))]
public enum EventProgramStatusDto
{
    /// <summary>Details are still being worked out. May be edited, published, or cancelled.</summary>
    [JsonStringEnumMemberName("draft")]
    Draft,

    /// <summary>Details are locked in and publicly confirmed. May be edited or cancelled.</summary>
    [JsonStringEnumMemberName("published")]
    Published,

    /// <summary>Withdrawn. Remains visible in the catalogue as a record but is read-only.</summary>
    [JsonStringEnumMemberName("cancelled")]
    Cancelled,
}
