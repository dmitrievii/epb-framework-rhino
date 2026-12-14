from pathlib import Path
root=Path('/mnt/data/stagej_work/src/IVANCALC.Eaw.Grasshopper')
p=root/'Goo/EawContractValues.cs';s=p.read_text()
a='''    public IReadOnlyList<IVANCALC.Eaw.BuildingIntegration.En16798Part51StageHNativeAhuAuthoring.FrozenAhu>
        StageHNativeAhus {get;init;} = Array.Empty<IVANCALC.Eaw.BuildingIntegration.En16798Part51StageHNativeAhuAuthoring.FrozenAhu>();'''
b=a+'''
    /// <summary>Stage J immutable network from Zone Manager. Pressure, flow and
    /// fan energy need native execution; source-only Stage G must not compete.</summary>
    public IReadOnlyList<IVANCALC.Eaw.BuildingIntegration.En16798Part51StageJAirNetwork.FrozenNetwork>
        StageJNativeNetworks {get;init;} = Array.Empty<IVANCALC.Eaw.BuildingIntegration.En16798Part51StageJAirNetwork.FrozenNetwork>();'''
assert a in s;s=s.replace(a,b);p.write_text(s)
p=root/'Components/Systems/ZoneManagerAndAssignmentComponents.cs';s=p.read_text()
s=s.replace('''        public string? StageINativeCo2ZoneInventory {get;set;}''','''        public string? StageINativeCo2ZoneInventory {get;set;}
        public string? StageJNativeNetworkInventory {get;set;}''')
s=s.replace('''NativeCo2=state.StageINativeCo2ZoneInventory,HeatBasis''','''NativeCo2=state.StageINativeCo2ZoneInventory,NativeNetwork=state.StageJNativeNetworkInventory,HeatBasis''')
s=s.replace('''            StageINativeCo2Zones=IVANCALC.Eaw.BuildingIntegration.En16798Part51StageICo2Transport.ParseZoneManagerZones(state.StageINativeCo2ZoneInventory),''','''            StageINativeCo2Zones=IVANCALC.Eaw.BuildingIntegration.En16798Part51StageICo2Transport.ParseZoneManagerZones(state.StageINativeCo2ZoneInventory),
            StageJNativeNetworks=string.IsNullOrWhiteSpace(state.StageJNativeNetworkInventory)
                ?Array.Empty<IVANCALC.Eaw.BuildingIntegration.En16798Part51StageJAirNetwork.FrozenNetwork>()
                :new[]{IVANCALC.Eaw.BuildingIntegration.En16798Part51StageJAirNetwork.ParseZoneManager(state.StageJNativeNetworkInventory)},''')
needle='''    internal void SetStageINativeCo2ZoneInventory(string? text)'''
insert='''    internal void SetStageJNativeNetworkInventory(string? text)
    {
        var state=_systemSets.First(x=>x.IsDefault);
        if(!string.IsNullOrWhiteSpace(text))
        {
            var frozen=IVANCALC.Eaw.BuildingIntegration.En16798Part51StageJAirNetwork.ParseZoneManager(text);
            var zones=_model?.Zones.Select(z=>z.ZoneId).ToHashSet(StringComparer.Ordinal);
            if(zones is not null && frozen.Nodes.Any(n=>n.Kind==
                IVANCALC.Eaw.BuildingIntegration.En16798Part51StageJAirNetwork.NodeKind.Zone &&
                !zones.Contains(n.ZoneId!)))
                throw new InvalidOperationException("EN16798-STAGE-J HOLD: network references unknown ZoneId");
            var plants=IVANCALC.Eaw.BuildingIntegration.En16798Part51StageHNativeAhuAuthoring.ParseZoneManager(state.StageHNativeAhuInventory);
            if(plants.Count>0 && !plants.Any(x=>x.Plant.AhuId==frozen.AhuId &&
                x.Plant.ZoneIds.ToHashSet(StringComparer.Ordinal).SetEquals(frozen.Nodes.Where(n=>n.Kind==
                    IVANCALC.Eaw.BuildingIntegration.En16798Part51StageJAirNetwork.NodeKind.Zone).Select(n=>n.ZoneId!))))
                throw new InvalidOperationException("EN16798-STAGE-J HOLD: network and AHU frozen identity differ");
        }
        state.StageJNativeNetworkInventory=string.IsNullOrWhiteSpace(text)?null:text.Trim();
        RefreshSelection();
    }
'''+needle
assert needle in s;s=s.replace(needle,insert)
needle='''            return result;
        }
        if(section=="Devices & H505x")'''
insert='''            result.Add(new SystemParameterRow("StageJNativeNetworkInventory","Native AHU air network (Stage J)",
                "Frozen JSON: Outside reference, pressure graph, source-backed ducts/terminals, independent SUPPLY/EXTRACT fans; no invented CO2 state or national energy postings",
                defaultState.StageJNativeNetworkInventory??"Not declared",
                string.IsNullOrWhiteSpace(defaultState.StageJNativeNetworkInventory)?"TEMPLATE":"OVERRIDE",
                !string.IsNullOrWhiteSpace(defaultState.StageJNativeNetworkInventory)));
'''+needle
assert needle in s;s=s.replace(needle,insert,1)
s=s.replace('''if(s.StageINativeCo2ZoneInventory is not null)writer.SetString($"StageGSystemSet{i}StageICo2ZoneInventory",s.StageINativeCo2ZoneInventory);''','''if(s.StageINativeCo2ZoneInventory is not null)writer.SetString($"StageGSystemSet{i}StageICo2ZoneInventory",s.StageINativeCo2ZoneInventory);if(s.StageJNativeNetworkInventory is not null)writer.SetString($"StageGSystemSet{i}StageJNetworkInventory",s.StageJNativeNetworkInventory);''')
s=s.replace('''            StageINativeCo2ZoneInventory=reader.ItemExists($"StageGSystemSet{i}StageICo2ZoneInventory")?reader.GetString($"StageGSystemSet{i}StageICo2ZoneInventory"):null,''','''            StageINativeCo2ZoneInventory=reader.ItemExists($"StageGSystemSet{i}StageICo2ZoneInventory")?reader.GetString($"StageGSystemSet{i}StageICo2ZoneInventory"):null,
            StageJNativeNetworkInventory=reader.ItemExists($"StageGSystemSet{i}StageJNetworkInventory")?reader.GetString($"StageGSystemSet{i}StageJNetworkInventory"):null,''')
s=s.replace('''or "StageHNativeAhuInventory" or "StageINativeCo2ZoneInventory" or "Stage5EHeatBasisPolicy"''','''or "StageHNativeAhuInventory" or "StageINativeCo2ZoneInventory" or "StageJNativeNetworkInventory" or "Stage5EHeatBasisPolicy"''')
needle='''                case "StageINativeCo2ZoneInventory":ShowMenu(new[]{'''
insert='''                case "StageJNativeNetworkInventory":ShowMenu(new[]{
                    ("Clear native air-network graph",(Action)(()=>_owner.SetStageJNativeNetworkInventory(null))),
                    ("Edit native air-network JSON…",(Action)(()=>{
                        var old=_owner.SystemParameters("Ventilation","AHU Equipment & Control")
                            .First(x=>x.Key=="StageJNativeNetworkInventory").Effective;
                        var raw=Prompt("Zone Manager — Native Air Network (Stage J)",
                            "JSON graph: AhuId, EquipmentSource, Nodes, Ducts, Fans, OutsideIntakeDuctId, RecirculationDuctId, SupplyFanId, ExtractFanId, Evidence. All pressure-loss and fan-performance coefficients must have traceable sources.",
                            old=="Not declared"?"":old);
                        if(raw is not null)_owner.SetStageJNativeNetworkInventory(raw);
                    }))});return;
'''+needle
assert needle in s;s=s.replace(needle,insert)
p.write_text(s)

p=root/'Runtime/Coupling/BuildingEnergyCalculationCoordinator.cs';s=p.read_text()
needle='''            var perfStart=Stopwatch.GetTimestamp();'''
insert='''            // Stage J is currently a physical source-contract / solver preview.
            // Never silently fall back to Stage G source-hours when a native
            // pressure graph was explicitly selected: that would give two
            // competing fan energy bases and a false closed-loop Calculate.
            var jNetworks=model.Systems?.StageJNativeNetworks ??
                Array.Empty<En16798Part51StageJAirNetwork.FrozenNetwork>();
            if(jNetworks.Count>0)
            {
                var available=model.Systems?.StageHNativeAhus ??
                    Array.Empty<En16798Part51StageHNativeAhuAuthoring.FrozenAhu>();
                foreach(var j in jNetworks)
                {
                    En16798Part51StageJAirNetwork.Validate(j);
                    if(!available.Any(x=>x.Plant.AhuId==j.AhuId &&
                        x.Plant.ZoneIds.ToHashSet(StringComparer.Ordinal).SetEquals(j.Nodes.Where(n=>
                            n.Kind==En16798Part51StageJAirNetwork.NodeKind.Zone).Select(n=>n.ZoneId!))))
                        throw new InvalidOperationException("EN16798-STAGE-J HOLD: physical network is not bound to frozen Zone Manager AHU");
                }
                throw new InvalidOperationException("EN16798-STAGE-J HOLD: native fan-network graph is authored but hourly ISO52016 AHU feedback and H5057/H5050 production ownership are not yet closed; no competing Stage G energy fallback");
            }
'''+needle
assert needle in s;s=s.replace(needle,insert,1);p.write_text(s)
print('Zone Manager + native Calculate HOLD gate patches in place')
