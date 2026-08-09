using System.Text.Json.Serialization;

namespace EntraSample.Events.Domain.Enums;

/// <summary>
/// Domain layer: the lifecycle status of an event program. Governs which changes are permitted
/// (FR-010..FR-012): drafts may be edited and published, published programs may be edited and
/// cancelled, cancelled programs are read-only. The converter attribute fixes the wire format
/// to the contract's lowercase names (`draft`, `published`, `cancelled`) so the generated
/// OpenAPI document declares the string enum too; System.Text.Json is part of the base class
/// library, so the Domain project still references no other assembly (Constitution Article I).
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<EventProgramStatus>))]
public enum EventProgramStatus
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
