using System.Text.Json;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Core.Calculation.SolarGains;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Orchestration;

internal static class Ref8f3TopologyProbe
{
    internal static void Run(string root,IEnumerable<(string id,EawProject project,ClimateBasis basis)> cases, bool serviceBoundaryAudit = false)
    {
        int checks=0;
        void Check(bool ok,string label){if(!ok)throw new InvalidOperationException("REF8F3 "+label);checks++;}
        void Near(double a,double b,string label)=>Check(Math.Abs(a-b)<1e-8,label+" "+a+" != "+b);
        foreach(var (id,project,basis) in cases)
        {
            var d=Ref8fBoilerProbe.Materialize(project.UseZones.Single().Id);
            var bgf=project.Building.ConditionedGrossFloorAreaSquareMetres;
            var bf=bgf*0.8;
            var fixedLengths=H5056PhysicalPipeLengths.MaterializeSingleUnit(d,bgf,bf);
            var hd=fixedLengths.HeatingDistributionAuthoring!;
            var dd=fixedLengths.DhwTopology!;
            var dr=dd.LossInput;
            Near(hd.DistributionLengthMetres!.Value,7.5+.048*bf,"Table26 distribution");
            Near(hd.RiserLengthMetres!.Value,.1*bf,"Table26 riser");
            Near(hd.BranchLengthMetres!.Value,.7*bf,"Table26 branch");
            Near(dr.DistributionLengthMetres!.Value,7+.013*bf,"Table7 distribution");
            Near(dr.RiserLengthMetres!.Value,.05*bf,"Table7 riser");
            Near(dr.BranchLengthMetres!.Value,.2*bf,"Table7 branch");
            var hz=hd with {DistributionLengthMetres=0,RiserLengthMetres=0};
            var dz=dd with {LossInput=dr with {DistributionAndRiserApplicable=false,DistributionLengthMetres=0,RiserLengthMetres=0}};
            var dzExplicit=dd with {LossInput=dr with {DistributionLengthMetres=0,RiserLengthMetres=0}};
            var request=new EawCalculationRequest(project,basis,Array.Empty<OpaqueSolarGainInput>(),EawPreBalanceTransfers.FromCurrentProjectContracts(project,null,null),Array.Empty<EawLightingSystemDefinition>(),new[]{d},EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
            var results=new Dictionary<string,H5056ZoneHeatingDhwSystemResult>();
            foreach(var (label,def) in new[]{("TableDefaults",d),("ExplicitTableLengths",fixedLengths),("NoHeatingMains",fixedLengths with {HeatingDistributionAuthoring=hz}),
                ("NoDhwMains",fixedLengths with {DhwTopology=dz}),("NoBothMains",fixedLengths with {HeatingDistributionAuthoring=hz,DhwTopology=dz}),
                ("ZeroBothExplicit",fixedLengths with {HeatingDistributionAuthoring=hz,DhwTopology=dzExplicit})})
            {
                var run=new At2025EawCalculationOrchestrator().Calculate(request with {HeatingDhwDefinitions=new[]{def}});
                Check(run.Request.ActualReferenceMethod is null && run.Request.ReferenceComparisonMethod is null,"ordinary request");
                if(run.Exception is not null)throw new InvalidOperationException(label,run.Exception);
                var zone=run.H5056HeatingDhw!.Zones.Single(); var pre=run.H5056HeatingDhw.PreBalance.Zones.Single();
                Near(pre.ReferenceFloorAreaSquareMetres,bf,"actual BF");
                Check(!zone.CompleteHeatingEnergyDemandCalculated,"no promotion of source-open Eq114");
                var tw=zone.DhwLosses!; var h=zone.HeatingDistribution!;
                results.Add(label,zone);
                Console.WriteLine("REF8F3_RESULT,"+JsonSerializer.Serialize(new {id,label,basis=basis.ToString(),bgf,bf,definition=def,
                    pre=pre.RecoverableDhwLossesKilowattHours.ToArray(),heb=zone.HeatingEnergyDemandKilowattHours.ToArray(),hwb=zone.UsefulSpaceHeatingDemandKilowattHours.ToArray(),dhw=zone.UsefulDhwHeatDemandKilowattHours.ToArray(),
                    heatingDistribution=zone.Ledger.HeatingDistributionLosses.ToArray(),dhwDistribution=zone.Ledger.DhwDistributionLosses.ToArray(),
                    dhwRecovery=zone.RecoverableDhwLossesKilowattHours.ToArray(),pipeDhw=tw.PipeLedger,pipeHeating=h.Months,branch=tw.BranchTemperatureChangeLosses.ToArray(),
                    dhwEmission=tw.EmissionLosses.ToArray(),dhwStorage=tw.ConditionedStorageLosses.ToArray(),dhwConditioned=tw.ConditionedDistributionLosses.ToArray(),dhwUnconditioned=tw.UnconditionedDistributionLosses.ToArray(),
                    gen=zone.HeatingGeneration!.Months,balance=zone.FinalBalance!.ServiceBalanceMonths,
                    gasH=zone.Ledger.GenerationFinalEnergyGaseousHeating.ToArray(),gasW=zone.Ledger.GenerationFinalEnergyGaseousDhw.ToArray(),auxH=zone.Ledger.AuxiliaryEnergyHeating.ToArray(),auxW=zone.Ledger.AuxiliaryEnergyDhw.ToArray(),
                    sourceComplete=zone.CompleteHeatingEnergyDemandCalculated, nationalAccepted=run.H5050FinalEnergy?.H5050_2NumericallyAccepted}));
                Ref8f12VendorTraceProbe.Emit(id,label,bgf,zone);
                if(serviceBoundaryAudit) Ref8f4ServiceBoundaryProbe.Record(id,label,run,zone,Check);
                for(int m=0;m<12;m++)
                {
                    var ledger=tw.PipeLedger![m];var hm=h.Months[m];var ha=hm.PipeAudit!;
                    Near(ledger.ConditionedKWh,tw.ConditionedDistributionLosses[m],"DHW conditioned ownership");
                    Near(ledger.UnconditionedKWh,tw.UnconditionedDistributionLosses[m],"DHW unconditioned ownership");
                    Near(ledger.ConditionedKWh+ledger.UnconditionedKWh+tw.BranchTemperatureChangeLosses[m],tw.DistributionLosses[m],"Eq29");
                    Near(tw.EmissionLosses[m]+ledger.ConditionedKWh+tw.BranchTemperatureChangeLosses[m]+tw.ConditionedStorageLosses[m],tw.RecoverableLosses[m],"Eq21");
                    Near(pre.RecoverableDhwLossesKilowattHours[m],tw.RecoverableLosses[m],"pre/full recovery");
                    Near((ha.ConditionedPipePowerWatts+ha.UnconditionedPipePowerWatts)*ha.DailyOperatingHours*hm.HeatingDays/1000,hm.TotalDistributionLossKilowattHours,"Eq66");
                    Near(zone.Ledger.GenerationFinalEnergyGaseousHeating[m]+zone.Ledger.GenerationFinalEnergyGaseousDhw[m]+zone.Ledger.AuxiliaryEnergyHeating[m]+zone.Ledger.AuxiliaryEnergyDhw[m],zone.HeatingEnergyDemandKilowattHours[m],"gas+aux HEB");
                }
            }
            foreach(var pair in new[]{("TableDefaults","ExplicitTableLengths"),("NoBothMains","ZeroBothExplicit")})
            for(int m=0;m<12;m++)
            {
                var a=results[pair.Item1];var b=results[pair.Item2];
                Near(a.HeatingEnergyDemandKilowattHours[m],b.HeatingEnergyDemandKilowattHours[m],"equivalent physical representation HEB");
                Near(a.Ledger.HeatingDistributionLosses[m],b.Ledger.HeatingDistributionLosses[m],"equivalent physical representation heating pipe");
                Near(a.Ledger.DhwDistributionLosses[m],b.Ledger.DhwDistributionLosses[m],"equivalent physical representation DHW pipe");
            }
            Check(results["NoDhwMains"].DhwLosses!.DistributionLengthPerSystemMetres==0,"DHW absence executed");
            Check(results["NoHeatingMains"].HeatingDistribution!.Months.All(m=>m.PipeAudit!.UnconditionedConductanceWattsPerKelvin==0),"heating absence executed");
            foreach(var invalid in new[]{dr with {DistributionAndRiserApplicable=false,DistributionLengthMetres=1},dr with {CirculationRiserLengthMetres=1},dr with {BranchLengthMetres=-1},dr with {RiserLengthMetres=double.NaN}})
            {
                bool rejected=false;try {H5056PhysicalPipeLengths.ResolveDhw(invalid,bf);}catch(ArgumentException){rejected=true;}catch(InvalidOperationException){rejected=true;}
                Check(rejected,"contradictory or invalid length rejected");
            }
        }
        Console.WriteLine($"REF8F3 topology checks {checks}/{checks}");
    }
}
