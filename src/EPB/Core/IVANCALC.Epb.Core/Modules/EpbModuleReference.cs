namespace IVANCALC.Epb.Core.Modules;

/// <summary>Stable reference to an EPB module or one module/sub-module cell, for example M2 or M2-5.</summary>
public readonly record struct EpbModuleReference
{
    public EpbModule Module { get; }
    public int? Submodule { get; }

    public EpbModuleReference(EpbModule module, int? submodule = null)
    {
        if (submodule is < 1 or > 14)
            throw new ArgumentOutOfRangeException(nameof(submodule), submodule, "EPB sub-module must be 1..14 when specified.");
        Module = module;
        Submodule = submodule;
    }

    public override string ToString() => Submodule.HasValue
        ? $"M{(int)Module}-{Submodule.Value}"
        : $"M{(int)Module}";
}
