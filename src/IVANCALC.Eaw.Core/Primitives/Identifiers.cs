namespace IVANCALC.Eaw.Core.Primitives;

/// <summary>Shared contract for identifiers serialized as scalar JSON strings.</summary>
public interface IStringIdentifier
{
    string Value { get; }
}

public readonly record struct ProjectId(string Value) : IStringIdentifier { public override string ToString() => Value; }
public readonly record struct ZoneId(string Value) : IStringIdentifier { public override string ToString() => Value; }
public readonly record struct ElementId(string Value) : IStringIdentifier { public override string ToString() => Value; }
public readonly record struct AirTightnessId(string Value) : IStringIdentifier { public override string ToString() => Value; }
public readonly record struct VentilationId(string Value) : IStringIdentifier { public override string ToString() => Value; }
public readonly record struct DocumentReferenceId(string Value) : IStringIdentifier { public override string ToString() => Value; }
public readonly record struct NormativeProfileId(string Value) : IStringIdentifier { public override string ToString() => Value; }
public readonly record struct UsageProfileId(string Value) : IStringIdentifier { public override string ToString() => Value; }
public readonly record struct DatasetId(string Value) : IStringIdentifier { public override string ToString() => Value; }
public readonly record struct SchemaVersion(string Value) : IStringIdentifier { public override string ToString() => Value; }
