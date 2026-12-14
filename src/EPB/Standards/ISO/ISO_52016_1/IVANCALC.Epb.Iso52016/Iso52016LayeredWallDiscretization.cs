using System;
using System.Collections.Generic;
using System.Linq;

namespace IVANCALC.Epb.Iso52016;

/// <summary>Explicit, source-backed physical layers ordered from Zone A towards Zone B.</summary>
public sealed record Iso52016PhysicalWallLayer(string MaterialId, double ThicknessMetres,
    double ThermalConductivityWattsPerMetreKelvin, double DensityKilogramsPerCubicMetre,
    double SpecificHeatCapacityJoulesPerKilogramKelvin, int FiniteVolumes);

/// <summary>
/// Layer-resolving alternative discretization allowed for qualification under EN ISO 52016-1 6.5.7.1.
/// Surface nodes have zero capacity, each cell-centred volume has c_i=rho*c*dx.
/// Conductance between adjacent cells is the reciprocal of half-cell resistances in series.
/// This is not the standard five-node class I/E/IE/D reduction.
/// </summary>
public sealed record Iso52016LayeredWallDiscretization(
    IReadOnlyList<double> NodeArealCapacitiesJoulesPerSquareMetreKelvin,
    IReadOnlyList<double> InterNodeConductancesWattsPerSquareMetreKelvin,
    IReadOnlyList<Iso52016PhysicalWallLayer> LayersZoneAToZoneB)
{
    public static Iso52016LayeredWallDiscretization FromLayers(IReadOnlyList<Iso52016PhysicalWallLayer> layers)
    {
        ArgumentNullException.ThrowIfNull(layers);
        if(layers.Count==0) throw new ArgumentException("At least one physical material layer is required.",nameof(layers));
        var cells=new List<(double dx,double lambda,double cv)>();
        foreach(var layer in layers)
        {
            if(string.IsNullOrWhiteSpace(layer.MaterialId) || layer.FiniteVolumes<1 || layer.FiniteVolumes>500 ||
               !Valid(layer.ThicknessMetres)||!Valid(layer.ThermalConductivityWattsPerMetreKelvin)||
               !Valid(layer.DensityKilogramsPerCubicMetre)||!Valid(layer.SpecificHeatCapacityJoulesPerKilogramKelvin))
                throw new ArgumentException("Physical wall layer must have source identifier, positive material properties and 1..500 cells.");
            for(var i=0;i<layer.FiniteVolumes;i++)
                cells.Add((layer.ThicknessMetres/layer.FiniteVolumes,layer.ThermalConductivityWattsPerMetreKelvin,
                    layer.DensityKilogramsPerCubicMetre*layer.SpecificHeatCapacityJoulesPerKilogramKelvin));
        }
        if(cells.Count>2000)throw new NotSupportedException("Maximum 2000 wall cells for qualified dense research solver.");
        var cap=new double[cells.Count+2];
        var conductance=new double[cells.Count+1];
        for(var i=0;i<cells.Count;i++)cap[i+1]=cells[i].dx*cells[i].cv;
        conductance[0]=2*cells[0].lambda/cells[0].dx;
        conductance[^1]=2*cells[^1].lambda/cells[^1].dx;
        for(var i=0;i<cells.Count-1;i++)
            conductance[i+1]=1/(cells[i].dx/(2*cells[i].lambda)+cells[i+1].dx/(2*cells[i+1].lambda));
        return new(cap,conductance,layers.ToArray());
    }

    public double ArealHeatCapacityJoulesPerSquareMetreKelvin => NodeArealCapacitiesJoulesPerSquareMetreKelvin.Sum();
    public double ComponentResistanceSquareMetreKelvinPerWatt => InterNodeConductancesWattsPerSquareMetreKelvin.Sum(g=>1/g);

    public void Validate(double declaredCapacity, double declaredResistance)
    {
        if(NodeArealCapacitiesJoulesPerSquareMetreKelvin.Count<3 ||
           InterNodeConductancesWattsPerSquareMetreKelvin.Count!=NodeArealCapacitiesJoulesPerSquareMetreKelvin.Count-1 ||
           NodeArealCapacitiesJoulesPerSquareMetreKelvin.Any(x=>!double.IsFinite(x)||x<0) ||
           InterNodeConductancesWattsPerSquareMetreKelvin.Any(x=>!Valid(x)))
            throw new InvalidOperationException("WP05-R2-LAYERED-NODE-INVALID");
        if(Math.Abs(declaredCapacity-ArealHeatCapacityJoulesPerSquareMetreKelvin)>1e-8*Math.Max(1,declaredCapacity))
            throw new InvalidOperationException("WP05-R2-LAYERED-CAPACITY-MISMATCH: one wall mass must equal sum of physical layers.");
        if(Math.Abs(declaredResistance-ComponentResistanceSquareMetreKelvinPerWatt)>1e-8*Math.Max(1,declaredResistance))
            throw new InvalidOperationException("WP05-R2-LAYERED-RESISTANCE-MISMATCH: material resistance disagrees with physical layer stack.");
    }
    private static bool Valid(double x)=>x>0&&double.IsFinite(x);
}
