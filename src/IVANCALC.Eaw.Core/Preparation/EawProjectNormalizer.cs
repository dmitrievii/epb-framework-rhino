using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Core.Primitives;

namespace IVANCALC.Eaw.Core.Preparation;

/// <summary>
/// Canonicalizes representation without altering physical meaning: trims identifiers and labels,
/// uppercases jurisdiction codes, normalizes azimuths, copies collections and sorts them by stable ID.
/// It never rounds physical values and never removes duplicates or invalid entries.
/// </summary>
public static class EawProjectNormalizer
{
    public static EawProject Normalize(EawProject project)
    {
        ArgumentNullException.ThrowIfNull(project);

        var sourceMetadata = project.Metadata;
        var metadata = sourceMetadata is null ? null : sourceMetadata with
        {
            ProjectName = Trim(sourceMetadata.ProjectName),
            ProjectNumber = TrimNullable(sourceMetadata.ProjectNumber),
            PreparedBy = TrimNullable(sourceMetadata.PreparedBy),
            Notes = TrimNullable(sourceMetadata.Notes),
            InputDocuments = sourceMetadata.InputDocuments
                .Select(NormalizeDocument)
                .OrderBy(x => x.Id.Value, StringComparer.Ordinal)
                .ToArray(),
        };

        var sourceRegulatory = project.RegulatoryContext;
        var regulatory = sourceRegulatory is null ? null : sourceRegulatory with
        {
            CountryCode = Trim(sourceRegulatory.CountryCode).ToUpperInvariant(),
            BundeslandCode = Trim(sourceRegulatory.BundeslandCode).ToUpperInvariant(),
            NormativeProfileId = new NormativeProfileId(Trim(sourceRegulatory.NormativeProfileId.Value)),
            NormPackageEdition = Trim(sourceRegulatory.NormPackageEdition),
        };

        var sourceLocation = project.Location;
        var location = sourceLocation is null ? null : sourceLocation with
        {
            Municipality = Trim(sourceLocation.Municipality),
            PostalCode = TrimNullable(sourceLocation.PostalCode),
        };

        var sourceBuilding = project.Building;
        var building = sourceBuilding is null ? null : sourceBuilding with
        {
            Name = Trim(sourceBuilding.Name),
            Provenance = NormalizeProvenance(sourceBuilding.Provenance),
        };

        var zones = project.UseZones
            .Select(x => x with
            {
                Id = new ZoneId(Trim(x.Id.Value)),
                Name = Trim(x.Name),
                UsageProfileId = new UsageProfileId(Trim(x.UsageProfileId.Value)),
                Provenance = NormalizeProvenance(x.Provenance),
            })
            .OrderBy(x => x.Id.Value, StringComparer.Ordinal)
            .ToArray();

        var opaque = project.OpaqueElements
            .Select(x => x with
            {
                Id = new ElementId(Trim(x.Id.Value)),
                ZoneId = new ZoneId(Trim(x.ZoneId.Value)),
                Name = Trim(x.Name),
                AzimuthDegrees = NormalizeAzimuthIfFinite(x.AzimuthDegrees),
                Provenance = NormalizeProvenance(x.Provenance),
            })
            .OrderBy(x => x.Id.Value, StringComparer.Ordinal)
            .ToArray();

        var transparent = project.TransparentElements
            .Select(x => x with
            {
                Id = new ElementId(Trim(x.Id.Value)),
                ZoneId = new ZoneId(Trim(x.ZoneId.Value)),
                Name = Trim(x.Name),
                AzimuthDegrees = NormalizeAzimuthIfFinite(x.AzimuthDegrees),
                Shading = x.Shading is null ? null! : x.Shading with
                {
                    LowTotalSolarEnergyTransmittanceJustification = TrimNullable(x.Shading.LowTotalSolarEnergyTransmittanceJustification),
                },
                Provenance = NormalizeProvenance(x.Provenance),
            })
            .OrderBy(x => x.Id.Value, StringComparer.Ordinal)
            .ToArray();

        var linear = project.LinearThermalBridges
            .Select(x => x with
            {
                Id = new ElementId(Trim(x.Id.Value)),
                ZoneId = new ZoneId(Trim(x.ZoneId.Value)),
                Name = Trim(x.Name),
                Provenance = NormalizeProvenance(x.Provenance),
            })
            .OrderBy(x => x.Id.Value, StringComparer.Ordinal)
            .ToArray();

        var point = project.PointThermalBridges
            .Select(x => x with
            {
                Id = new ElementId(Trim(x.Id.Value)),
                ZoneId = new ZoneId(Trim(x.ZoneId.Value)),
                Name = Trim(x.Name),
                Provenance = NormalizeProvenance(x.Provenance),
            })
            .OrderBy(x => x.Id.Value, StringComparer.Ordinal)
            .ToArray();

        var air = project.AirTightnessDefinitions
            .Select(x => x with
            {
                Id = new AirTightnessId(Trim(x.Id.Value)),
                ZoneIds = (x.ZoneIds ?? Array.Empty<ZoneId>()).Select(z => new ZoneId(Trim(z.Value))).OrderBy(z => z.Value, StringComparer.Ordinal).ToArray(),
                Provenance = NormalizeProvenance(x.Provenance),
            })
            .OrderBy(x => x.Id.Value, StringComparer.Ordinal)
            .ToArray();

        var ventilation = project.VentilationDefinitions
            .Select(x => x with
            {
                Id = new VentilationId(Trim(x.Id.Value)),
                ZoneIds = (x.ZoneIds ?? Array.Empty<ZoneId>()).Select(z => new ZoneId(Trim(z.Value))).OrderBy(z => z.Value, StringComparer.Ordinal).ToArray(),
                Provenance = NormalizeProvenance(x.Provenance),
            })
            .OrderBy(x => x.Id.Value, StringComparer.Ordinal)
            .ToArray();

        var sourceTransfers = project.ExternalBalanceTransfers?.ZoneTransfers ?? Array.Empty<ZoneExternalBalanceTransfer>();
        var transfers = new ExternalBalanceTransfers(sourceTransfers
            .Select(x => x with
            {
                ZoneId = new ZoneId(Trim(x.ZoneId.Value)),
                SourceId = Trim(x.SourceId),
            })
            .OrderBy(x => x.ZoneId.Value, StringComparer.Ordinal)
            .ToArray());

        return project with
        {
            ProjectId = new ProjectId(Trim(project.ProjectId.Value)),
            Metadata = metadata!,
            RegulatoryContext = regulatory!,
            Location = location!,
            Building = building!,
            UseZones = zones,
            OpaqueElements = opaque,
            TransparentElements = transparent,
            LinearThermalBridges = linear,
            PointThermalBridges = point,
            AirTightnessDefinitions = air,
            VentilationDefinitions = ventilation,
            ExternalBalanceTransfers = transfers,
        };
    }

    private static InputDocumentReference NormalizeDocument(InputDocumentReference document) => document with
    {
        Id = new DocumentReferenceId(Trim(document.Id.Value)),
        Title = Trim(document.Title),
        Revision = TrimNullable(document.Revision),
        LocationOrUri = TrimNullable(document.LocationOrUri),
        Sha256 = TrimNullable(document.Sha256)?.ToLowerInvariant(),
    };

    private static ValueProvenance? NormalizeProvenance(ValueProvenance? provenance) => provenance is null ? null : provenance with
    {
        SourceId = Trim(provenance.SourceId),
        DocumentReferenceId = provenance.DocumentReferenceId is { } id ? new DocumentReferenceId(Trim(id.Value)) : null,
        ProductIdentifier = TrimNullable(provenance.ProductIdentifier),
        TestStandard = TrimNullable(provenance.TestStandard),
        TestCondition = TrimNullable(provenance.TestCondition),
        Note = TrimNullable(provenance.Note),
    };

    private static double NormalizeAzimuthIfFinite(double value) =>
        double.IsFinite(value) ? SurfaceOrientation.NormalizeAzimuth(value) : value;

    private static string Trim(string? value) => value?.Trim() ?? string.Empty;
    private static string? TrimNullable(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
