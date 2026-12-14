using System;
using System.Collections.Generic;
using System.Linq;
using K = IVANCALC.Eaw.Normative.At2025.H5056_1.H5056NormativeEquationKernel;
using Tank = IVANCALC.Eaw.Grasshopper.Runtime.En15316Part5StorageRuntime;

namespace IVANCALC.Eaw.Grasshopper.Runtime;

public static partial class UnifiedStorageLedgerRuntime
{
    /// <summary>Independent monthly boundary, transfer and base gains already weighted by fH.
    /// Other recoverable losses exclude this tank; outlet duties exclude its storage losses.
    /// Restricted water-heating boundary, not a complete H5050 scenario.</summary>
    public sealed record BuildingServiceMonth(int MonthIndex, double TransferTimesHeatingFractionKwh,
        double BaseGainsTimesHeatingFractionKwh, double NumericalParameter,
        double HeatingEmissionLossKwh, double HeatingDistributionLossKwh,
        double OtherRecoverableHeatingKwh, double OtherRecoverableDhwKwh,
        double UsefulDhwKwh, double DhwEmissionLossKwh, double DhwDistributionLossKwh,
        double DhwDistributionAuxiliaryKwh, double DhwExchangerAuxiliaryKwh);
    public sealed record BuildingServiceBoundary(string ZoneId,string ClimateBasis,int Year,
        string PhysicalStorageId,string Evidence,IReadOnlyList<BuildingServiceMonth> Months);
    public sealed record CoupledMonth(int MonthIndex,double HeatingRequestedKwh,double DhwRequestedKwh,
        double RecoveryUsedKwh,double RecoveryCalculatedKwh,double HeatingDeliveredKwh,double DhwDeliveredKwh,
        double StorageLossKwh,double SolarAcceptedKwh,double NonSolarAcceptedKwh,double DeltaStoredKwh,
        double UtilizationFactor,double DemandResidualKwh)
    {
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        public double HeatingPumpRoomGainKwh {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        public double DhwPumpRoomGainKwh {get;init;}
    }
    public sealed record CoupledBalance(IReadOnlyList<CoupledMonth> Months,int Iterations,int ThermalTransactions,
        double MaximumRecoveryResidualKwh,double MaximumDemandResidualKwh,string BoundaryEvidence)
    {
        public bool NationalPostingAdmitted => false;
    }

    /// <summary>Repeat the physical calendar from the same initial state until storage recovery
    /// and outlet demand agree. Hourly demand values serve only as profile weights.
    /// Neither a generator-to-service attribution nor a carrier posting is inferred.</summary>
    public static CoupledBalance RunCoupledBuildingStorage(Plan plan,BuildingServiceBoundary boundary,
        double toleranceKwh=1e-6,int maximumIterations=40)
        => RunCoupledCore(plan,boundary,toleranceKwh,maximumIterations).Balance;

    private static (CoupledBalance Balance, Series Trajectory) RunCoupledCore(Plan plan,BuildingServiceBoundary boundary,
        double toleranceKwh,int maximumIterations, Func<int,Tank.State,Tank.Request,Tank.Request>? control=null, Func<Series,int,(double Heating,double Dhw)>? pumpRoomGain=null)
    {
        ArgumentNullException.ThrowIfNull(plan);ArgumentNullException.ThrowIfNull(boundary);
        Check(double.IsFinite(toleranceKwh)&&toleranceKwh>0&&toleranceKwh<=1e-4&&maximumIterations is >=1 and <=100,
            "REF7U-TOLERANCE","bounded numerical convergence controls required");
        Check(boundary.ZoneId==plan.ZoneId&&boundary.ClimateBasis==plan.ClimateBasis&&boundary.Year==plan.Year&&
            boundary.PhysicalStorageId==plan.Storage.PhysicalStorageId&&!string.IsNullOrWhiteSpace(boundary.Evidence)&&boundary.Months is {Count:12},
            "REF7U-BOUNDARY","building and storage ownership/calendar must match");
        var bm=boundary.Months.ToArray();
        for(int i=0;i<12;i++){
            var b=bm[i];
            Check(b is not null&&b.MonthIndex==i&&b.NumericalParameter>0&&double.IsFinite(b.NumericalParameter)&&
                new[]{b.TransferTimesHeatingFractionKwh,b.BaseGainsTimesHeatingFractionKwh,b.HeatingEmissionLossKwh,b.HeatingDistributionLossKwh,
                b.OtherRecoverableHeatingKwh,b.OtherRecoverableDhwKwh,b.UsefulDhwKwh,b.DhwEmissionLossKwh,b.DhwDistributionLossKwh,
                b.DhwDistributionAuxiliaryKwh,b.DhwExchangerAuxiliaryKwh}.All(x=>double.IsFinite(x)&&x>=0),"REF7U-INPUT","invalid monthly boundary");
        }
        Check(plan.Hours is not null&&plan.Hours.Count==(DateTime.IsLeapYear(plan.Year)?8784:8760),"REF7U-CALENDAR","complete year required");
        var template=plan.Hours!.ToArray();var months=new int[template.Length];
        var wh=new double[12];var ww=new double[12];var start=new DateTime(plan.Year,1,1);
        for(int h=0;h<template.Length;h++){
            var input=template[h];var m=months[h]=start.AddHours(h).Month-1;
            Check(input is not null&&input.CarrierReceipts is {Count:0}&&input.StorageRequest is not null&&input.StorageRequest.Demands is {Count:2}&&
                input.StorageRequest.Demands.Select(x=>x.Service).Distinct().Count()==2&&
                input.StorageRequest.Demands.All(x=>Enum.IsDefined(x.Service)&&double.IsFinite(x.RequiredKwh)&&x.RequiredKwh>=0),
                "REF7U-PROFILE","two explicit service profiles and no provisional carrier entries required");
            wh[m]+=input!.StorageRequest!.Demands.Single(x=>x.Service==Tank.ServiceType.Heating).RequiredKwh;
            ww[m]+=input.StorageRequest!.Demands.Single(x=>x.Service==Tank.ServiceType.Dhw).RequiredKwh;
        }
        var recovery=new double[12];var pumpH=new double[12];var pumpW=new double[12];var hNeed=new double[12];var wNeed=new double[12];var eta=new double[12];
        void Duties(int i,double r,double ph,double pw,out double h,out double w,out double utilization){
            var b=bm[i];
            var gain=K.Eq19HeatingGainLossRatio(b.TransferTimesHeatingFractionKwh,b.BaseGainsTimesHeatingFractionKwh,
                K.Eq20RecoverableHeatingLosses(b.OtherRecoverableHeatingKwh,0,r)+ph,b.OtherRecoverableDhwKwh+pw,0,0);
            utilization=double.IsPositiveInfinity(gain)?0:K.Eq17To18UtilizationFactor(gain,b.NumericalParameter);
            h=K.Eq74RequiredHeatingEnergy(b.TransferTimesHeatingFractionKwh,b.HeatingEmissionLossKwh,b.HeatingDistributionLossKwh,
                0,0,0,utilization,b.BaseGainsTimesHeatingFractionKwh,b.OtherRecoverableHeatingKwh+r+ph,b.OtherRecoverableDhwKwh+pw);
            w=K.Eq38RequiredDhwEnergy(b.UsefulDhwKwh,b.DhwEmissionLossKwh,b.DhwDistributionLossKwh,0,0,0,
                b.DhwDistributionAuxiliaryKwh,b.DhwExchangerAuxiliaryKwh);
        }
        for(int iteration=1;iteration<=maximumIterations;iteration++){
            for(int i=0;i<12;i++){
                Duties(i,recovery[i],pumpH[i],pumpW[i],out hNeed[i],out wNeed[i],out eta[i]);
                Check((hNeed[i]==0||wh[i]>0)&&(wNeed[i]==0||ww[i]>0),"REF7U-PROFILE","positive service duty without hourly profile");
            }
            var hours=template.Select((input,h)=>input with{StorageRequest=input.StorageRequest with{
                Demands=input.StorageRequest.Demands.Select(x=>x with{RequiredKwh=x.Service==Tank.ServiceType.Heating?
                    (wh[months[h]]==0?0:hNeed[months[h]]*(x.RequiredKwh/wh[months[h]])):
                    (ww[months[h]]==0?0:wNeed[months[h]]*(x.RequiredKwh/ww[months[h]]))}).ToArray()}}).ToArray();
            var series=RunCore(plan with{Hours=hours},null,true,control);
            var rows=new CoupledMonth[12];double rr=0,dr=0;
            for(int i=0;i<12;i++){
                var m=series.Months[i];
                var gain=pumpRoomGain?.Invoke(series,i)??(Heating:0d,Dhw:0d);
                Check(double.IsFinite(gain.Heating)&&double.IsFinite(gain.Dhw)&&gain.Heating>=0&&gain.Dhw>=0&&
                    gain.Heating+gain.Dhw<=m.GeneratorAndStoragePumpElectricityKwh+1e-8,"REF7X-ROOM-GAIN","pump room gain must be bounded by committed electrical input");
                Duties(i,m.RecoverableLossKwh,gain.Heating,gain.Dhw,out var nextH,out var nextW,out _);
                var residual=Math.Max(Math.Abs(nextH-hNeed[i]),Math.Abs(nextW-wNeed[i]));
                rr=Math.Max(rr,Math.Max(Math.Abs(m.RecoverableLossKwh-recovery[i]),Math.Max(Math.Abs(gain.Heating-pumpH[i]),Math.Abs(gain.Dhw-pumpW[i]))));dr=Math.Max(dr,residual);
                rows[i]=new(i,hNeed[i],wNeed[i],recovery[i],m.RecoverableLossKwh,m.HeatingDeliveredKwh,m.DhwDeliveredKwh,
                    m.StorageLossKwh,m.SolarAcceptedKwh,m.OtherAcceptedKwh+m.BackupAcceptedKwh,m.EndStoredKwh-m.StartStoredKwh,eta[i],residual){HeatingPumpRoomGainKwh=gain.Heating,DhwPumpRoomGainKwh=gain.Dhw};
            }
            if(rr<=toleranceKwh&&dr<=toleranceKwh){
                Check(series.Months.Select((m,i)=>m.UnmetHeatingKwh<=toleranceKwh&&m.UnmetDhwKwh<=toleranceKwh&&
                    Math.Abs(m.HeatingDeliveredKwh-hNeed[i])<=toleranceKwh&&Math.Abs(m.DhwDeliveredKwh-wNeed[i])<=toleranceKwh).All(x=>x),
                    "REF7U-UNMET","converged recovery does not prove complete service delivery");
                return (new(Array.AsReadOnly(rows),iteration,iteration*template.Length,rr,dr,boundary.Evidence),series);
            }
            for(int i=0;i<12;i++){recovery[i]=series.Months[i].RecoverableLossKwh;pumpH[i]=rows[i].HeatingPumpRoomGainKwh;pumpW[i]=rows[i].DhwPumpRoomGainKwh;}
        }
        throw new InvalidOperationException("EN15316-5-6C7-REF7U-NONCONVERGENCE: coupled thermal balance did not converge; no settlement produced");
    }
}
