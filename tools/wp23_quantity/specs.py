"""WP-23 R1: human-reviewed physical meaning, NOT guessed from C# member name.
Units in the older WP22 snapshot are as declared in the source. The SI canonical
unit is recorded separately. A row means the source field exists, NOT that its
full physical producer/consumer semantics have been proven at runtime.
"""

# dimension, SI canonical unit, source-engineering-unit offset/scale handled separately
UNITS={
 'W/(m K)':('thermal_conductivity','W/(m K)'),
 'kg/m³':('density','kg/m³'),
 'J/(kg K)':('specific_heat','J/(kg K)'),
 'm':('length','m'), 'm²':('area','m²'), 'm³':('volume','m³'),
 'm² K/W':('thermal_resistance_areal','m² K/W'),
 'W/(m² K)':('thermal_transmittance_or_film','W/(m² K)'),
 'J/(m² K)':('heat_capacity_areal','J/(m² K)'),
 'J/K':('heat_capacity_total','J/K'),
 'W/K':('thermal_conductance','W/K'),
 'W/m²':('irradiance','W/m²'),
 '°C':('absolute_temperature','K'), 'K':('absolute_temperature','K'),
 'W':('power','W'), 'kW':('power','W'),
 'kWh':('energy','J'), 'J':('energy','J'),
 'kPa':('pressure','Pa'), 'Pa':('pressure','Pa'),
 'm³/h':('volume_flow','m³/s'), 'kg/h':('mass_flow','kg/s'),
 'kg':('mass','kg'), 'kg/kg':('humidity_ratio','kg/kg'),
 'ppm':('concentration_fraction','mol/mol'),
 'lx':('illuminance','lx'),
 'fraction':('dimensionless_fraction','1'), '1':('dimensionless_fraction','1'),
 'persons':('count','1'), 'h':('duration','s'), 's':('duration','s'),
 'ID':('identifier','identifier'), 'month_index':('calendar_index','calendar_index'),
}
CONVERSIONS={
 'kWh':{'to_si_scale':3600000,'to_si_offset':0,'warning':'kWh is integrated energy, never W without a verified time interval'},
 'kW':{'to_si_scale':1000,'to_si_offset':0},
 '°C':{'to_si_scale':1,'to_si_offset':273.15,'warning':'Apply offset for absolute temperatures; temperature differences use K'},
 'kPa':{'to_si_scale':1000,'to_si_offset':0},
 'm³/h':{'to_si_scale':1/3600,'to_si_offset':0},
 'kg/h':{'to_si_scale':1/3600,'to_si_offset':0},
 'ppm':{'to_si_scale':1e-6,'to_si_offset':0,'warning':'Source value is CO2 ppm; molecular/mass basis requires explicit provenance'},
 'h':{'to_si_scale':3600,'to_si_offset':0},
}
NODE_DOMAIN={'mat':'Envelope','lay':'Envelope','con':'Envelope','res':'Envelope','fw':'Envelope','face':'Envelope','pair':'Envelope','wall':'Envelope',
 'clim':'Climate','solar':'Solar','shade':'Solar','tau':'Solar','solgain':'Solar','win':'Envelope','zone':'Thermal','matrix':'Thermal','air':'Thermal','mrt':'Thermal','walls':'Thermal','load':'Thermal',
 'available':'Hydronic','hydro':'Hydronic','pump':'Hydronic','emit':'Hydronic','gen':'Generation','genstep':'Generation','gencommit':'Ledger','pumpcommit':'Ledger',
 'occ':'Occupancy','people':'Occupancy','vapor':'Occupancy','humanheat':'Occupancy','humidity':'Ventilation','co2':'Ventilation','ahu':'Ventilation','stagej':'Ventilation',
 'flow':'Ventilation','ventheat':'Ventilation','fanenergy':'Ledger','daylight':'Lighting','lightctl':'Lighting','lightheat':'Lighting','lightelectric':'Ledger','lighting':'Lighting',
 'accepted':'Ledger','month':'Ledger','h5056':'Normative','h5059':'Normative','h5050':'Normative','export':'Results'}
SCOPE={
 'static':'frozen_static','static default or authored':'frozen_static',
 'hour_input':'hour_input','hour_preparation':'hour_preparation',
 'hour_iteration':'hour_trial','same_hour':'hour_trial',
 'accepted_hour':'hour_accepted','month':'physical_month','year':'physical_year',
 'physical_month':'physical_month','physical_year':'physical_year'}
OWNER={
 'mat':'MaterialProperties','lay':'ConstructionAuthoring','con':'ConstructionAuthoring','res':'ConstructionProperties',
 'fw':'Iso52016WallDiscretization','face':'SurfaceBoundaryMaterialization','pair':'InterzonePairMapper','wall':'Iso52016UnifiedMultizoneMatrix',
 'clim':'WeatherBoundary','solar':'ISO52010SolarBoundary','shade':'SolarProtectionController','tau':'SolarProtectionController',
 'solgain':'Iso52016SolarBoundary','win':'WindowContract','zone':'BuildingGeometry','matrix':'Iso52016UnifiedMultizoneMatrix',
 'air':'Iso52016UnifiedMultizoneMatrix','mrt':'Iso52016UnifiedMultizoneMatrix','walls':'Iso52016UnifiedMultizoneMatrix',
 'load':'Iso52016UnifiedMultizoneMatrix','available':'HydronicHourSource','hydro':'HydraulicSolver','pump':'FrozenPlantConfiguration',
 'emit':'EN15316AnnexC4Emitter','gen':'FrozenPlantConfiguration','genstep':'HourlyGenerationDispatcher',
 'gencommit':'AcceptedGeneratorReceipt','pumpcommit':'AcceptedPumpReceipt',
 'occ':'FrozenUsageProfile','people':'EawIso7730HumanSourceModel','vapor':'HumanHumidityCoupling','humanheat':'HumanHeatCoupling',
 'humidity':'En16798J2HumidityState','co2':'En16798J2Co2State','ahu':'FrozenAhuGraph','stagej':'En16798J2HourOperator',
 'flow':'AhuAirNetwork','ventheat':'VentilationBoundary','fanenergy':'AcceptedAhuFanReceipt',
 'daylight':'DeskIlluminanceModel','lightctl':'EawLuxClosedLoopLightingController','lightheat':'LightingController','lightelectric':'AcceptedLampReceipt',
 'lighting':'FrozenLightingConfiguration','accepted':'AcceptedHourEnergyLedger','month':'PhysicalMonthlyProjector',
 'h5056':'NationalAssessmentOnly','h5059':'NationalAssessmentOnly','h5050':'NationalAssessmentOnly','export':'ResultExporter'}
NORM={
 'Envelope':'ISO 6946; ISO 52016-1 where layered discretization is used',
 'Climate':'EPW/ISO 52010-1 climate boundary',
 'Solar':'ISO 52010-1 / ISO 52016-1 solar boundary',
 'Thermal':'ISO 52016-1',
 'Hydronic':'EN 15316-2 / EN 15316-3; Annex C.4 where used',
 'Generation':'EN 15316-4',
 'Occupancy':'ISO 7730 / EN 16798-1',
 'Ventilation':'EN 16798-5-1 / EN 16798-7',
 'Lighting':'EN 15193-1',
 'Ledger':'Source-exact accepted hourly energy; Austrian month is a projection',
 'Normative':'ÖNORM H 505x; regulatory estimate may use a different calculation basis',
 'Results':'Physical + regulatory result provenance separately'}

# More source-confirmed fields, exact method/member occurrences and declared units.  
# (id, R1 physical node, C# token, original unit, R1 lifecycle scope, source basename, note)
EXTRA=[
 ('MAT-LAMBDA-DESIGN','mat','DesignThermalConductivityWattsPerMetreKelvin','W/(m K)','static','EpbConstructionContracts.cs','Design λ is alternative to declared design R; do not demand both'),
 ('MAT-R-DESIGN','mat','DesignThermalResistanceSquareMetreKelvinPerWatt','m² K/W','static','EpbConstructionContracts.cs','Layer R alternative to layer λ'),
 ('CON-CAPACITY-AREAL','res','TotalArealHeatCapacityJoulesPerSquareMetreKelvin','J/(m² K)','static','ConstructionAuthoringProperties.cs','Not automatically the same as ISO nodal mass'),
 ('CON-CAPACITY-TOTAL','res','HeatCapacityJoulesPerKelvin','J/K','static','ResolvedEpbModel.cs','Area-integrated capacity, distinct from areal capacity'),
 ('CON-CAPACITY-STATIC','res','StaticArealHeatCapacityJoulesPerSquareMetreKelvin','J/(m² K)','static','ResolvedEpbModel.cs','Check static fallback versus FVM node model'),
 ('CLIMATE-DNI','clim','DirectNormalIrradianceWm2','W/m²','hour_input','Iso52016HourlyMaterializer.cs','EPW source DNI; do not conflate with incident facade irradiance'),
 ('CLIMATE-DHI','clim','DiffuseHorizontalIrradianceWm2','W/m²','hour_input','Iso52016HourlyMaterializer.cs','EPW horizontal diffuse'),
 ('CLIMATE-GHI','clim','GlobalHorizontalIrradianceWm2','W/m²','hour_input','Iso52016HourlyMaterializer.cs','EPW horizontal global'),
 ('CLIMATE-DT','clim','DurationSeconds','s','hour_input','Iso52016UnifiedMultizoneMatrix.cs','Integration from power W to energy J requires duration'),
 ('CLIMATE-MONTH','clim','MonthIndexOneBased','month_index','hour_input','PhysicalDeviceEnergyMonthlyProjector.cs','Physical month index; warm-up hours explicitly excluded'),
 ('HYD-PUMP-WATER','pumpcommit','PumpHeatToWaterKwh','kWh','accepted_hour','FixedSpeedSingleBranchHydronicHourSource.cs','Pump heat to fluid is transfer, not a new energy carrier'),
 ('HYD-AVAILABLE-W','available','AvailableWatts','W','hour_iteration','FixedSpeedSingleBranchHydronicHourSource.cs','Available watts in same-hour candidate, never kWh'),
 ('GEN-SERVICE-KWH','genstep','DeliveredHeatKilowattHours','kWh','hour_iteration','FixedSpeedSingleBranchHydronicHourSource.cs','Conversion to thermal power requires step duration'),
 ('LIGHT-RATED-W','lighting','EffectiveRatedInputWatts','W','hour_input','EawIso52016GlobalNativeControls.cs','Original native control rating, check against authored frozen lamp ID'),
 ('LIGHT-HEAT-W','lightheat','HeatWatts','W','hour_iteration','EawIso52016GlobalNativeControls.cs','Heat gain to ISO matrix, not additional purchased energy'),
 ('LIGHT-LUX-ARTIFICIAL','lightctl','ArtificialLux','lx','hour_iteration','EawIso52016GlobalNativeControls.cs','Artificial lighting at desk in active controller'),
 ('LIGHT-FRACTION','lightctl','ElectricPowerFraction','fraction','hour_iteration','EawIso52016GlobalNativeControls.cs','Controller electric power fraction'),
 ('LIGHT-ACCEPTED-CONTROLLER','lightelectric','AcceptedLightingByHour','ID','accepted_hour','EawIso52016GlobalNativeControls.cs','Source receipt roster; ID is not a quantity of electricity'),
 ('VENT-ZONE-CO2-END','co2','EndCo2Ppm','ppm','accepted_hour','En16798Part51ClosedLoop.cs','Output dictionary of accepted zone CO2'),
 ('VENT-SUPPLY-C','stagej','SupplyC','°C','hour_preparation','En16798Part51ClosedLoop.cs','Supply temperature from AHU hourly state'),
 ('VENT-SUPPLY-X','stagej','SupplyX','kg/kg','hour_preparation','En16798Part51ClosedLoop.cs','Supply humidity ratio'),
 ('VENT-SUPPLY-CO2','stagej','SupplyCo2Ppm','ppm','hour_preparation','En16798Part51ClosedLoop.cs','Supply CO2 source status'),
 ('VENT-FAN-BY-ID','fanenergy','FanElectricityByDeviceKwh','kWh','accepted_hour','En16798Part51ClosedLoop.cs','Physical accepted AHU fan receipt by device; no double posting'),
 ('VENT-AUX-ENERGY','fanenergy','AuxiliaryElectricKwh','kWh','accepted_hour','En16798Part51ClosedLoop.cs','Auxiliary fan/control electricity distinct from fan'),
 ('VENT-COIL-HEAT','ventheat','HeatingUsefulKwh','kWh','accepted_hour','En16798Part51ClosedLoop.cs','AHU useful coil demand, not carrier purchase'),
 ('VENT-COIL-COOL','ventheat','CoolingUsefulKwh','kWh','accepted_hour','En16798Part51ClosedLoop.cs','Includes latent thermal removal; not electric carrier'),
 ('VENT-RECOVERY-SENSIBLE','ventheat','RecoveredSensibleKwh','kWh','accepted_hour','En16798Part51ClosedLoop.cs','Recovered heat is transfer, not independent end energy'),
 ('VENT-COIL-CONDENSATE','ventheat','CoolingCondensateKg','kg','accepted_hour','En16798Part51ClosedLoop.cs','Mass, not an energy item'),
 ('VENT-HUMIDIFIER-WATER','ventheat','HumidifierWaterKg','kg','accepted_hour','En16798Part51ClosedLoop.cs','Water mass, not electricity'),
 ('VENT-VAPOR-STORAGE','humidity','ZoneVaporStorageChangeKg','kg','accepted_hour','En16798Part51ClosedLoop.cs','Mass-balance state change per zone'),
 ('VENT-AMBIENT-P','clim','AmbientPressurePa','Pa','hour_input','En16798Part51ClosedLoop.cs','Source atmospheric pressure'),
 ('VENT-OUTSIDE-X','clim','OutdoorAmbientX','kg/kg','hour_input','En16798Part51ClosedLoop.cs','Outside humidity ratio'),
 ('HUMAN-PERSONS','people','Persons','persons','hour_input','EawIso52016HumanJ2CoupledSource.cs','Actual occupancy count'),
 ('HUMAN-WATER-VAPOR','vapor','WaterVaporKgH','kg/h','hour_iteration','EawIso52016HumanJ2CoupledSource.cs','Human source of zone vapor'),
 ('HUMAN-CONV-HEAT','humanheat','ConvectiveGainW','W','hour_iteration','EawIso52016HumanJ2CoupledSource.cs','Convective heat to ISO matrix'),
 ('MONTH-DEVICE-ID','month','DeviceId','ID','physical_month','PhysicalDeviceEnergyMonthlyProjector.cs','Identity is unique across services'),
 ('MONTH-DEVICE-ANNUAL','month','AnnualKwh','kWh','physical_year','PhysicalDeviceEnergyMonthlyProjector.cs','Annual sum of accepted source months'),
 ('MONTH-SOURCE-HASH','month','PhysicalReceiptSha256','ID','physical_month','PhysicalDeviceEnergyMonthlyProjector.cs','Audit provenance hash not numerical energy'),
]

# Deliberately reviewed semantic risks, not claims of defects.  
RISKS=[
 ('R1-001','HIGH','Envelope','STATIC_CAPACITY_VS_FVM','Total/StaticArealHeatCapacity vs nodal C','Check that zone construction uses unique material layer state; do not identify U-value or heuristic capacity with FVM node capacity'),
 ('R1-002','HIGH','Envelope','FILM_COEFFICIENT_TIMING','hci/hri registered as frozen/static default','If nonlinear film models are used, update in hour iteration; current source requires regime-specific proof'),
 ('R1-003','HIGH','Thermal','INTERZONE_PAIR_SIGN','PairId maps a unique common physical wall','Confirm the side A/B layer sequence and opposite heat-flux sign under swapped temperatures'),
 ('R1-004','CRITICAL','Generation','SHARED_AHU_PLANT_OWNERSHIP','AHU useful coil and zone hydronic generator requests','Not yet qualified as a single globally dispatched generator/energy owner'),
 ('R1-005','HIGH','Ventilation','FAN_DEVICE_ID','FanElectricityByDeviceKwh vs physical month optional fans','Verify all fans have frozen canonical IDs, no duplicate H5057 posting'),
 ('R1-006','HIGH','Lighting','LAMP_DEVICE_ID','AcceptedLightingByHour vs one-lamp identified physical months','Lighting without independently frozen identity cannot enter full AC'),
 ('R1-007','HIGH','Solar','EPW_VS_FACADE_IRRADIANCE','GHI, DHI, DNI vs facade incident W/m²','The transposition conversion must preserve physical semantics and validation, including winter low sun'),
 ('R1-008','CRITICAL','Ledger','POWER_VS_ENERGY','Hydronic AvailableWatts vs DeliveredHeatKilowattHours','Require explicit Δt for power-energy conversion and avoid counting useful heat as carrier fuel'),
 ('R1-009','HIGH','Ventilation','CO2_DELAY','Previous accepted state drives J2 control','Do not include lagged CO2 link in same-hour SCC'),
 ('R1-010','HIGH','Normative','REGULATORY_VS_PHYSICAL','H5059 FastTrack vs physically simulated lighting','Regulatory estimates must not overwrite or falsely equal accepted hourly energy'),
 ('R1-011','CRITICAL','Ledger','CROSS_SERVICE_ENERGY_OWNERSHIP','Generator, fan, pump and lamp devices','One canonical device ID and energy owner; no hidden duplicate H5050 posting'),
 ('R1-012','MEDIUM','API','HISTORIC_SYMBOL_MIGRATION','Stage/Phase/WP public types and GH persistence','Rename only after R0 GH/API lock, adapters, native .gh qualification')]
