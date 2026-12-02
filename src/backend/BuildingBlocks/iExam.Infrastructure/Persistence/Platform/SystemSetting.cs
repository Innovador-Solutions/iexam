namespace iExam.Infrastructure.Persistence.Platform;

/// <summary>A Board-wide configuration value (no hard-coded policies). Typed via <see cref="ValueType"/>.</summary>
public sealed class SystemSetting
{
    public long Id { get; set; }
    public required string Category { get; set; }
    public required string Key { get; set; }
    public string? Value { get; set; }
    public SettingValueType ValueType { get; set; } = SettingValueType.String;
    public bool IsSecret { get; set; }
    public string? Description { get; set; }
    public DateTimeOffset? ModifiedAtUtc { get; set; }
    public long? ModifiedBy { get; set; }
}

/// <summary>A per-institution override of configuration (profile, notification recipients, policy toggles).</summary>
public sealed class TenantSetting
{
    public long Id { get; set; }
    public long InstitutionId { get; set; }
    public required string Category { get; set; }
    public required string Key { get; set; }
    public string? Value { get; set; }
    public SettingValueType ValueType { get; set; } = SettingValueType.String;
    public DateTimeOffset? ModifiedAtUtc { get; set; }
    public long? ModifiedBy { get; set; }
}

public enum SettingValueType
{
    String = 0,
    Integer = 1,
    Decimal = 2,
    Boolean = 3,
    Json = 4
}
