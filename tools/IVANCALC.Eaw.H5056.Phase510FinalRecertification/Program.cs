using IVANCALC.Eaw.Core.Calculation.InternalGains;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.InternalGains;
using IVANCALC.Eaw.Core.Calculation.Demand;
using IVANCALC.Eaw.Core.Calculation.TotalGains;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.Demand;
using IVANCALC.Eaw.Normative.At2025.B8110_6_1.TotalGains;
using IVANCALC.Eaw.Normative.At2025.H5058_1;
using IVANCALC.Eaw.Normative.At2025.H5057_1;
using IVANCALC.Eaw.Core.Primitives;
using IVANCALC.Eaw.Normative.At2025.UsageProfiles;
using IVANCALC.Eaw.Core.Calculation;
using System.Text.Json;
using System.Security.Cryptography;
using IVANCALC.Eaw.Core.Calculation.SolarGains;
using IVANCALC.Eaw.Core.Calculation.Transmission;
using IVANCALC.Eaw.Core.Model;
using IVANCALC.Eaw.Normative.At2025.Climate;
using IVANCALC.Eaw.Normative.At2025.H5056_1;
using IVANCALC.Eaw.Normative.At2025.H5050_1;
using IVANCALC.Eaw.Orchestration;
using IVANCALC.Eaw.Serialization;

#if REF7E_GH_TEST
if(args.Contains("--ref13a-production",StringComparer.Ordinal)){Ref13aProductionProbe.Run(Path.GetFullPath(args[0]),Path.GetFullPath(args[1]));return 0;}
if(args.Contains("--ref12h14-air",StringComparer.Ordinal)){Ref12h14AirProbe.Run(Path.GetFullPath(args[0]),Path.GetFullPath(args[1]));return 0;}
if(args.Contains("--ref12h3-zone",StringComparer.Ordinal)){Ref12h3T59Probe.Run(Path.GetFullPath(args[0]),Path.GetFullPath(args[1]));return 0;}
#endif
if (args.Contains("--ref6i-contract-tests",StringComparer.Ordinal)) { Ref6iServiceOperators.RunContractTests(); return 0; }
if (args.Contains("--ref6j-contract-tests",StringComparer.Ordinal)) { Ref6jHeatingPeriodAudit.RunTests(); return 0; }
if (args.Contains("--ref6k-contract-tests",StringComparer.Ordinal)) { Ref6kPeriodPolicy.RunTests(); return 0; }
Ref6iServiceOperators.Initialize(args);
Ref6kPeriodPolicy.Validate(args);
Ref6nDhwAudit.Validate(args);
Ref6oRecoveryAudit.Validate(args);
if (Environment.GetEnvironmentVariable("REF6Q_DISTRICT_BOUNDARY") is string qDistrict &&
    (qDistrict != "both" || Environment.GetEnvironmentVariable("E5D5B12F_MODE") != "ref5s-shared" || Environment.GetEnvironmentVariable("REF5T_STAGE") != "calendar" || Environment.GetEnvironmentVariable("REF5S_FIXTURE_NAT") != "1"))
    throw new ArgumentException("REF6Q district ablation requires guarded REF5T calendar and explicit both-boundary hypothesis");
if (args.Contains("--ref6p-contract-tests",StringComparer.Ordinal)) { Ref6pAudit.RunTests(); return 0; }
if (args.Contains("--ref6o-contract-tests",StringComparer.Ordinal)) { Ref6oRecoveryAudit.RunTests(); return 0; }
if (args.Contains("--ref6n-contract-tests",StringComparer.Ordinal)) { Ref6nDhwAudit.RunTests(); return 0; }

if(Environment.GetEnvironmentVariable("REF6J_BASE_DAYS") is string ref6jMode && (ref6jMode!="1" || Environment.GetEnvironmentVariable("E5D5B10A_PERIOD")!="printed" || Environment.GetEnvironmentVariable("E5D5B3_MODE")!="b7d-cross-pre2025-full-runtime" || Environment.GetEnvironmentVariable("E5D5B8A_MODE")!="b8d" || Environment.GetEnvironmentVariable("E5D5B12D_MODE") is not null)) throw new ArgumentException("REF6J requires isolated historical printed-fraction profile");
const string Release = "WP23-R7H6-E5D4A6-H5056-intermediate-reference-adjudication";
const double AnnualDisplayTolerance = 0.00501;
var root = args.Length > 0 ? Path.GetFullPath(args[0]) : FindRoot();
var manifestPath = Path.Combine(root,"validation","H5056_2_2025","phase5_10","h5056-2-final-recertification-cases.json");
var manifest = JsonSerializer.Deserialize<CaseManifest>(File.ReadAllText(manifestPath), JsonOptions()) ?? throw new InvalidOperationException("Phase 5.10 case manifest could not be read.");
if (manifest.Count != 113 || manifest.Cases.Count != 113 || manifest.Cases.Select(x=>x.Id).Distinct(StringComparer.Ordinal).Count()!=113)
    throw new InvalidOperationException("Official H 5056-2 recertification surface must contain exactly 113 unique vectors.");

if(args.Contains("--ref8d-project-tests",StringComparer.Ordinal)) { Ref8dProjectTests(root,manifest); return 0; }
if(args.Contains("--ref8e-project-tests",StringComparer.Ordinal)) { Ref8dProjectTests(root,manifest,true); return 0; }
if(args.Contains("--ref8f-boiler-tests",StringComparer.Ordinal)) { Ref8fBoilerProbe.Run(root, manifest.Cases.Where(c=>c.Table==6 && c.ProjectFile is not null).Select(c=>(c.Id, ResolveLocation(EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root,"validation","B8110_6_2_2025","execution","projects",c.Fixture,c.ProjectFile!)))),c.SemanticCase=="REAL_SITE"?ClimateBasis.Site:ClimateBasis.Reference))); return 0; }
if(args.Contains("--ref8f3-topology-tests",StringComparer.Ordinal)) { Ref8f3TopologyProbe.Run(root, manifest.Cases.Where(c=>c.Table==6 && c.ProjectFile is not null).Select(c=>(c.Id, ResolveLocation(EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root,"validation","B8110_6_2_2025","execution","projects",c.Fixture,c.ProjectFile!)))),c.SemanticCase=="REAL_SITE"?ClimateBasis.Site:ClimateBasis.Reference))); return 0; }
if(args.Contains("--ref8f4-boundary-tests",StringComparer.Ordinal)) { Ref8f3TopologyProbe.Run(root, manifest.Cases.Where(c=>c.Table==6 && c.ProjectFile is not null).Select(c=>(c.Id, ResolveLocation(EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root,"validation","B8110_6_2_2025","execution","projects",c.Fixture,c.ProjectFile!)))),c.SemanticCase=="REAL_SITE"?ClimateBasis.Site:ClimateBasis.Reference)), true); return 0; }

if(args.Contains("--ref8f5-stored-tests",StringComparer.Ordinal)) { Ref8f5StoredBoilerProbe.Run(manifest.Cases.Where(c=>c.ProjectFile is not null && c.Table is 5 or 9 or 21 or 26 or 27 or 31 or 33 or 37 or 39 or 41).Select(c=>(c.Id, ResolveLocation(EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root,"validation","B8110_6_2_2025","execution","projects",c.Fixture,c.ProjectFile!)))),c.SemanticCase=="REAL_SITE"?ClimateBasis.Site:ClimateBasis.Reference,Enum.Parse<H5056HeatingDhwPreset>(c.Preset))),args.Contains("--require-storage-guard",StringComparer.Ordinal)); return 0; }
if(args.Contains("--ref8f10-receipt-tests",StringComparer.Ordinal)) { Ref8f10ReceiptProbe.Run(manifest.Cases.Where(c=>c.ProjectFile is not null && c.Table is 5 or 9 or 21 or 26 or 27 or 31 or 33 or 37 or 39 or 41).Select(c=>(c.Id, ResolveLocation(EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root,"validation","B8110_6_2_2025","execution","projects",c.Fixture,c.ProjectFile!)))),c.SemanticCase=="REAL_SITE"?ClimateBasis.Site:ClimateBasis.Reference,Enum.Parse<H5056HeatingDhwPreset>(c.Preset)))); return 0; }
if(args.Contains("--ref8f11-control-tests",StringComparer.Ordinal)) { Ref8f11ControlProbe.Run(manifest.Cases.Where(c=>c.ProjectFile is not null && c.Table is 26 or 31).Select(c=>(c.Id, ResolveLocation(EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root,"validation","B8110_6_2_2025","execution","projects",c.Fixture,c.ProjectFile!)))),c.SemanticCase=="REAL_SITE"?ClimateBasis.Site:ClimateBasis.Reference,Enum.Parse<H5056HeatingDhwPreset>(c.Preset)))); return 0; }
if(args.Contains("--ref8f7-balance-tests",StringComparer.Ordinal)) { Ref8f7BalanceProbe.Run(manifest.Cases.Where(c=>c.ProjectFile is not null && c.Table is 5 or 9 or 21 or 26 or 27 or 31 or 33 or 37 or 39 or 41).Select(c=>(c.Id, ResolveLocation(EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root,"validation","B8110_6_2_2025","execution","projects",c.Fixture,c.ProjectFile!)))),c.SemanticCase=="REAL_SITE"?ClimateBasis.Site:ClimateBasis.Reference,Enum.Parse<H5056HeatingDhwPreset>(c.Preset)))); return 0; }
if(args.Contains("--ref8f6-rating-tests",StringComparer.Ordinal)) { Ref8f6RatingProbe.Run(manifest.Cases.Where(c=>c.ProjectFile is not null && c.Table is 26 or 31).Select(c=>(c.Id, ResolveLocation(EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root,"validation","B8110_6_2_2025","execution","projects",c.Fixture,c.ProjectFile!)))),c.SemanticCase=="REAL_SITE"?ClimateBasis.Site:ClimateBasis.Reference,Enum.Parse<H5056HeatingDhwPreset>(c.Preset)))); return 0; }
if(args.Contains("--ref8f8-service-tests",StringComparer.Ordinal)) { Ref8f8ServiceProbe.Run(manifest.Cases.Where(c=>c.ProjectFile is not null && c.Table is 26 or 31).Select(c=>(c.Id, ResolveLocation(EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root,"validation","B8110_6_2_2025","execution","projects",c.Fixture,c.ProjectFile!)))),c.SemanticCase=="REAL_SITE"?ClimateBasis.Site:ClimateBasis.Reference,Enum.Parse<H5056HeatingDhwPreset>(c.Preset)))); return 0; }

// Preserve the exact E5D3 oracle bytes; the historical Phase0 lock file was omitted from the package.
const string OracleSha256 = "6ea485e4dede71c2837d19d5d24edbe3c5df1f4699901940a2eb2941a043ccee";
var oracleBytes = File.ReadAllBytes(Path.Combine(root,"validation","AT2025_IMMUTABLE_ORACLE","H5056_2_2025","oracle.json"));
if (!Convert.ToHexString(SHA256.HashData(oracleBytes)).Equals(OracleSha256,StringComparison.OrdinalIgnoreCase))
    throw new InvalidOperationException("H5056 monthly oracle fingerprint differs from E5D3 baseline.");
var oracle = JsonSerializer.Deserialize<MonthlyOracleCorpus>(oracleBytes, JsonOptions()) ?? throw new InvalidOperationException("Missing monthly oracle.");
var monthlyRows = oracle.ResultTables.SelectMany(t => t.Vectors.Select(v => (Key:(t.TableNumber,v.Fall,v.SemanticCase),Table:t,Vector:v))).ToDictionary(x=>x.Key);
if (monthlyRows.Count != 113 || monthlyRows.Values.Any(x=>x.Vector.MonthlyHEBKWh.Length!=12 || x.Vector.MonthlyHEBKWh.Any(v=>!double.IsFinite(v))))
    throw new InvalidOperationException("The H5056 oracle must contain exactly 113 complete monthly vectors.");
var results = new List<CaseResult>();
var cells = new List<MonthlyCell>();
var gasTrace = new List<object>();
var maxTrace = new List<object>();
var serviceTrace = new List<object>();
var b5Trace = new List<object>();
var candidateMode = Ref6iServiceOperators.Setting("E5D5B3_MODE") ?? "default";
var exactFixtureNat = Ref6iServiceOperators.Setting("E5D5B7E_EXACT_FIXTURE_NAT") == "1";
var sharedPumpScope = Ref6iServiceOperators.Setting("E5D5B7H_SHARED_PUMP") ?? "off";
if (sharedPumpScope is not ("off" or "core" or "extension") || (sharedPumpScope != "off" && (!exactFixtureNat || candidateMode is not ("b7d-cross-pre2025-full-runtime" or "b7d-cross-pre2025-runtime"))))
    throw new ArgumentException("B7H shared-pump candidate requires exact-fixture guarded validation mode and explicit core/extension scope.");
var b7iMode=Ref6iServiceOperators.Setting("E5D5B7I_MODE") ?? "off";
if (b7iMode is not ("off" or "literal" or "reference" or "real" ) || (b7iMode != "off" && (sharedPumpScope != "extension" || candidateMode != "b7d-cross-pre2025-full-runtime" || !exactFixtureNat)))
    throw new ArgumentException("B7I requires guarded full extension and exact NAT.");
var b8aMode=Ref6iServiceOperators.Setting("E5D5B8A_MODE") ?? "off";
if (b8aMode is not ("off" or "audit" or "fraction" or "full" or "b8b" or "b8c-cycling" or "b8c" or "b8c-extended" or "b8d") || (b8aMode!="off" && (b7iMode!="reference" || sharedPumpScope!="extension" || !exactFixtureNat || Ref6iServiceOperators.Setting("E5D5B5_TRACE")!="1")))
    throw new ArgumentException("B8A requires B7I guarded reference mode and trace.");
var b9GlobalMode=Ref6iServiceOperators.Setting("E5D5B9_MODE") ?? "off";
if (b9GlobalMode!="off" && (b8aMode!="b8d" || b9GlobalMode is not ("literal" or "combined" or "combined-category" or "combined-planned" or "combined-fraction" or "combined-path2" or "combined-path2-category" or "b9a-category" or "b9a-hygienic" or "b9a-real-lt" or "b9a-planned" or "b9a-inherited" or "b9a-nwg-real" or "b9a-pellet-age" or "b9a-both" or "b9a-stop-001" or "b9a-stop-01" or "b9a-stop-relative" or "b9a-stop-01-modern" or "b9a-stop-01-real" or "b9a-stop-01-ledger" or "b9a-stop-01-light" or "b9a-stop-01-nwg-analogue" or "b9a-stop-01-nwg-calendar-light" or "b9a-stop-01-nwg-height-light" or "b9a-stop-01-nwg-ref-solar" or "b9a-stop-01-nwg-analogue-light" or "b9a-stop-01-nwg-real-benchmark-light" or "b9a-stop-01-nwg-real-benchmark-calendar" or "b9a-stop-01-nwg-fixed-light-month" or "b9a-stop-01-nwg-real-gamma" or "b9a-stop-01-nwg-actual-solar-benchmark" or "b9a-stop-01-nwg-inverse-height-light" or "b9a-stop-01-nwg-actual-gains") && H5050NwgReferenceBoundaryDiagnostic.Resolve(b9GlobalMode) is null)) throw new ArgumentException("B9 requires guarded B8D baseline and named mode.");
if (exactFixtureNat && candidateMode != "b7d-cross-pre2025-full-runtime" && candidateMode != "b7d-cross-pre2025-runtime") throw new ArgumentException("B7E exact fixture NAT requires an explicitly guarded B7D diagnostic mode.");
if (candidateMode is not ("default" or "calendar" or "calendar-fw-pre2025" or "calendar-fw-both-pipes" or "calendar-fw-full-fraction" or "calendar-fw-both-pipes-full-fraction" or "b4-hp-double-dhw" or "b4-hp-double-heating" or "b4-hp-double-both" or "b4-hp-double-both-2017" or "b4-hp-double-both-2023" or "b4-hp-double-both-2025" or "b5-local-heating" or "b5-local-dhw" or "b5-local-both" or "b7d-runtime" or "b7d-pre2025-runtime" or "b7d-pre2025-full-runtime" or "b7d-cross-pre2025-full-runtime" or "b7d-cross-pre2025-runtime")) throw new ArgumentException("Invalid E5D5B3_MODE");
var b10aPeriodMode = Environment.GetEnvironmentVariable("E5D5B10A_PERIOD") ?? "inherited";
if (b10aPeriodMode is not ("inherited" or "printed") || (b10aPeriodMode == "printed" &&
    (b8aMode != "b8d" || b9GlobalMode != "b9a-stop-01-ledger" || candidateMode != "b7d-cross-pre2025-full-runtime")))
    throw new ArgumentException("B10A paired period ablation requires the historical guarded B10 selected mode.");
var legacyGasCount = args.Contains("--legacy-gas-count",StringComparer.Ordinal);
var scopedReference = args.Contains("--scoped-reference-boilers", StringComparer.Ordinal);
var referenceBoilerDiagnostic = args.Contains("--diagnostic-reference-boilers", StringComparer.Ordinal);
if (scopedReference && referenceBoilerDiagnostic) throw new ArgumentException("Choose only one reference diagnostic route.");
var realReference = manifest.Cases.Where(c=>c.SemanticCase=="REAL_REFERENCE").ToDictionary(c=>c.Table);
var nwgOnly=args.Contains("--b9c-nwg-only",StringComparer.Ordinal);
if(H5050NwgReferenceBoundaryDiagnostic.Resolve(b9GlobalMode) is not null && !nwgOnly) throw new ArgumentException("B9D diagnostic requires --b9c-nwg-only.");
if(nwgOnly && (!b9GlobalMode.StartsWith("b9a-stop-01-",StringComparison.Ordinal) || b8aMode!="b8d")) throw new ArgumentException("B9C targeted mode requires guarded B8D reference baseline.");
var b10dAnnexOnly = Environment.GetEnvironmentVariable("E5D5B10D_ANNEX") == "1";
if (b10dAnnexOnly && (nwgOnly || candidateMode != "default" || b8aMode != "off" || b9GlobalMode != "off" || legacyGasCount || scopedReference || referenceBoilerDiagnostic || b7iMode != "off" || exactFixtureNat))
    throw new ArgumentException("B10D requires the unmodified B10A default calculation and isolated Annex D fixtures.");
var b11aMode = Environment.GetEnvironmentVariable("E5D5B11A_MODE") ?? "off";
if (b11aMode is not ("off" or "baseline" or "local-dhw") || (b11aMode != "off" && (nwgOnly || b10dAnnexOnly || candidateMode != "default" || b8aMode != "off" || b9GlobalMode != "off" || legacyGasCount || scopedReference || referenceBoilerDiagnostic || b7iMode != "off" || exactFixtureNat)))
    throw new ArgumentException("B11A requires isolated default T46 real validation cases.");
var b11dMode=Environment.GetEnvironmentVariable("E5D5B11D_REFERENCE")??"off";
if(b11dMode is not ("off" or "1" or "capacity-control" or "cross-class")) throw new ArgumentException("Invalid B11D reference mode");
var b11dOnly=b11dMode!="off";
if(b11dOnly && (b11aMode!="off" || nwgOnly || b10dAnnexOnly || candidateMode!="default" || b9GlobalMode!="off" || b8aMode!="off" || exactFixtureNat || legacyGasCount || scopedReference || referenceBoilerDiagnostic)) throw new ArgumentException("B11D requires isolated default T46 maximum reference.");
var b11gMode=Environment.GetEnvironmentVariable("E5D5B11G_MODE")??"off";
if(b11gMode is not ("off" or "hp-buffer" or "boiler-buffer" or "hp-buffer-rated-dhw" or "boiler-buffer-rated-dhw") || b11gMode!="off" && (b11dOnly||b11aMode!="off"||nwgOnly||b10dAnnexOnly||candidateMode!="default"||b8aMode!="off"||b9GlobalMode!="off"||legacyGasCount||scopedReference||referenceBoilerDiagnostic||exactFixtureNat||b7iMode!="off")) throw new ArgumentException("B11G requires isolated real T48 fixtures.");
var b11iMax=args.Contains("--b11i-t48-max-shared-reference",StringComparer.Ordinal);
var b11iEight=args.Contains("--b11i-t48-declared-rating",StringComparer.Ordinal);
if(b11iEight&&!b11iMax||b11iMax&&(b11dMode!="cross-class"||b11gMode!="off")) throw new ArgumentException("B11I T48 reference requires isolated cross-class archetype.");
if(b11iMax)
{
    var t46=realReference[46];var t48=realReference[48];
    if(t46.Fixture!=t48.Fixture||t46.ProjectFile!=t48.ProjectFile)throw new InvalidOperationException("B11I: distinct reference geometry.");
    using var t=JsonDocument.Parse(File.ReadAllText(Path.Combine(root,"validation","AT2025_IMMUTABLE_ORACLE","H5056_2_2025","source-tables.json")));
    foreach(var n in new[]{45,47})
    {
        var raw=t.RootElement.GetProperty("tables").EnumerateArray().Single(x=>x.GetProperty("tableNumber").GetInt32()==n).GetProperty("rawText").GetString()!;
        if(!System.Text.RegularExpressions.Regex.Replace(raw,@"\s+"," ").Contains("Referenz-WB-System gemäß OIB-Richtlinie 6:2025"))throw new InvalidOperationException("B11I: missing common reference clause.");
    }
}
var caseSelection=manifest.Cases.Where(c=>(b11gMode=="off"||c.Table==48 && c.SemanticCase is "REAL_REFERENCE" or "REAL_SITE") && (!b11dOnly || c.Table==(b11iMax?48:46) && c.SemanticCase=="MAX_REFERENCE") && (b11aMode=="off" || (c.Table==46 && c.SemanticCase is "REAL_REFERENCE" or "REAL_SITE")) && (!nwgOnly || (c.SemanticCase=="MAX_REFERENCE" && c.Table is 43 or 44)) && (!b10dAnnexOnly || (c.Table is 29 or 35 && c.SemanticCase is "REAL_REFERENCE" or "REAL_SITE"))).ToArray();
var b12bT8Only=Environment.GetEnvironmentVariable("E5D5B12B_T8_EQ94_DIAGNOSTIC")=="1";
if(b12bT8Only) {
    if(candidateMode!="default" || b11gMode!="off" || b11dOnly || b11aMode!="off" || nwgOnly || b10dAnnexOnly || scopedReference || referenceBoilerDiagnostic || legacyGasCount || b9GlobalMode!="off" || b8aMode!="off") throw new ArgumentException("B12B T8 diagnostic requires isolated default configuration.");
    caseSelection=caseSelection.Where(c=>c.Table==8 && c.SemanticCase=="REAL_SITE").ToArray();
}
var b12bFanMode=Environment.GetEnvironmentVariable("E5D5B12B_T54_FAN_HOURS");
if(b12bFanMode is not null) {
    if(b12bFanMode is not ("16" or "24") || b12bT8Only || candidateMode!="default" || b11gMode!="off" || b11dOnly || b11aMode!="off" || nwgOnly || b10dAnnexOnly || scopedReference || referenceBoilerDiagnostic || legacyGasCount || b9GlobalMode!="off" || b8aMode!="off") throw new ArgumentException("B12B fan diagnostic requires isolated default configuration and 16 or 24 hours.");
    caseSelection=caseSelection.Where(c=>c.Table==54 && c.SemanticCase is "REAL_REFERENCE" or "REAL_SITE").ToArray();
}
var b12cFanMode=Environment.GetEnvironmentVariable("E5D5B12C_FAN_PERIOD");
if(b12cFanMode is not null && (b12cFanMode!="hwb" || b12bFanMode!="24")) throw new ArgumentException("B12C fan period requires isolated T54 24-hour fan diagnostic.");
var b12cDhwMode=Environment.GetEnvironmentVariable("E5D5B12C_DHW_TOPOLOGY");
if(b12cDhwMode is not null) {
    if(b12cDhwMode!="branch-only" || b12bFanMode!="24" || b12bT8Only || candidateMode!="default") throw new ArgumentException("B12C requires isolated T54 24-hour fan diagnostic.");
}
var b12cIrMode=Environment.GetEnvironmentVariable("E5D5B12C_IR");
if(b12cIrMode is not null && (b12cIrMode!="table38" || b12cDhwMode!="branch-only" || b12cFanMode!="hwb")) throw new ArgumentException("B12C infrared requires isolated branch-only/HWB fan diagnostic.");
var b12cRoomMode=Environment.GetEnvironmentVariable("E5D5B12C_ROOM_PERIOD");
if(b12cRoomMode is not null && (b12cRoomMode!="full" || !b12bT8Only)) throw new ArgumentException("B12C room period requires isolated T8 diagnostic.");
var b12dMode=Ref6iServiceOperators.Setting("E5D5B12D_MODE")??"off";
if(b12dMode is not ("off" or "period" or "elementary" or "consolidated")) throw new ArgumentException("Unknown B12D mode");
if(b12dMode!="off") {
    if(b12bT8Only || b12bFanMode is not null || b12cRoomMode is not null || b11gMode!="off" || b11dOnly || b11aMode!="off" || nwgOnly || b10dAnnexOnly || scopedReference || referenceBoilerDiagnostic || legacyGasCount || b10aPeriodMode!="inherited") throw new ArgumentException("B12D isolated campaign required");
    if(b12dMode=="consolidated" ? candidateMode!="b7d-cross-pre2025-full-runtime" || b8aMode!="b8d" || b9GlobalMode!="b9a-stop-01-ledger" : candidateMode!="default" || b8aMode!="off" || b9GlobalMode!="off") throw new ArgumentException("B12D baseline mismatch");
    if(b12dMode!="consolidated") caseSelection=caseSelection.Where(c=>(c.SemanticCase is "REAL_REFERENCE" or "REAL_SITE") && (b12dMode=="elementary" ? B12DElementary(c.Table) : B12DPeriodScope(c.Table))).ToArray();
}
var b12pReceipt=Environment.GetEnvironmentVariable("E5D5B12P_PV_RECEIPT")=="1";
if(b12pReceipt) {
    if(b12dMode!="elementary" || Ref6iServiceOperators.Setting("E5D5B5_TRACE")!="1") throw new ArgumentException("B12P requires isolated B12D elementary mode and trace");
    caseSelection=caseSelection.Where(c=>c.Table is >=54 and <=57).ToArray();
}
var b12eMode=Environment.GetEnvironmentVariable("E5D5B12E_REFERENCE")??"off";
var b12j=Environment.GetEnvironmentVariable("E5D5B12J_MODE")??"off";
if(b12j is not ("off" or "monthly" or "interval" or "full-interval") || (b12j!="off" && !(b11aMode!="off" && b12eMode=="off" || b11aMode=="off" && b12eMode=="hp-default-rating" && b12j!="full-interval"))) throw new ArgumentException("B12J requires isolated T46 actual or A/W reference diagnostic");
if(b12eMode is not ("off" or "conventional" or "hp12" or "hp-default-rating" or "gas-loss" or "gas-direct")) throw new ArgumentException("Unknown B12E reference mode");
if(b12eMode!="off") {
    if(b12dMode!="off" || b11dOnly || b11gMode!="off" || b11aMode!="off" || b12bT8Only || b12bFanMode is not null || nwgOnly || b10dAnnexOnly || scopedReference || referenceBoilerDiagnostic || legacyGasCount) throw new ArgumentException("B12E requires isolated reference validation");
    if(b12eMode=="conventional" ? b9GlobalMode!="b9a-stop-01-ledger" || b8aMode!="b8d" : candidateMode!="default" || b9GlobalMode!="off" || b8aMode!="off") throw new ArgumentException("B12E baseline mismatch");
    caseSelection=b12eMode.StartsWith("gas-") ? caseSelection.Where(c=>c.SemanticCase=="MAX_REFERENCE" && c.Table is 32 or 38).ToArray() : caseSelection.Where(c=>c.SemanticCase=="MAX_REFERENCE" && B12EReferenceEquipmentPlan.Resolve(c.Table,Enum.Parse<H5056HeatingDhwPreset>(c.Preset)) is {} plan && (b12eMode=="conventional"?plan.ScaffoldTable!=46:plan.ScaffoldTable==46)).ToArray();
}
var b12fMode=Environment.GetEnvironmentVariable("E5D5B12F_MODE")??"off";
if(b12fMode is not ("ref5s" or "ref5s-local" or "ref5s-shared" or "off" or "printed" or "full" or "direct" or "local-store" or "central-store" or "central-exchanger" or "central-all" or "central-circ-retain" or "central-hx-retain" or "central-both-retain" or "shared-geometry" or "annex-c-temp" or "shared-geometry-annex-c" or "recovery-feedback" or "shared-geometry-feedback" or "base-qh-runtime" or "base-qh-feedback" or "separate-shared-mains" or "separate-shared-feedback" or "solar-boundary" or "solar-cap" or "solar-split" or "solar-split-cap" or "solar-shared-boiler" or "shared-runtime" or "gross-runtime" or "gross-runtime-feedback" or "fan-runtime" or "gas-fan-loss" or "gas-fan-direct" or "gas-fan-rated-loss" or "gas-fan-rated-direct" or "gas-fan-reference-loss" or "gas-fan-reference-direct" or "gas-fan-net" or "gas-fan-hpstore-direct" or "gas-fan-hpstore-net" or "x-base-days" or "x-base-days-feedback" or "x-fan-actual" or "x-fan-reference" or "x-fan-reference-feedback" or "y-runtime-retain" or "y-runtime-local-store" or "y-runtime-gross-retain" or "z-central-store-rating" or "z-central-hx-rating" or "z-central-both-rating")) throw new ArgumentException("Unknown B12F mode");
if(b12fMode!="off") {
    if(candidateMode!="default" || b12eMode!="off" || b12dMode!="off" || b11gMode!="off" || b11dOnly || b11aMode!="off" || b8aMode!="off" || b9GlobalMode!="off" || b12bT8Only || b12bFanMode is not null || b12cDhwMode is not null || b12cRoomMode is not null || b12cIrMode is not null || legacyGasCount || scopedReference || referenceBoilerDiagnostic || nwgOnly || b10dAnnexOnly) throw new ArgumentException("B12F isolated validation required");
    caseSelection=caseSelection.Where(c=>(c.SemanticCase is "REAL_REFERENCE" or "REAL_SITE") && (b12fMode=="direct" || b12fMode.StartsWith("gas-fan-")?c.Table is 32 or 38:b12fMode.StartsWith("solar-")?c.Table==50:b12fMode=="fan-runtime" || b12fMode.StartsWith("x-fan-")?c.Table==36:b12fMode.StartsWith("x-base-days")?c.Table is 25 or 30 or 36:b12fMode is "separate-shared-mains" or "separate-shared-feedback"?c.Table==25:b12fMode is "y-runtime-retain" or "y-runtime-local-store" or "y-runtime-gross-retain" or "shared-runtime" or "gross-runtime" or "gross-runtime-feedback" or "shared-geometry" or "annex-c-temp" or "shared-geometry-annex-c" or "recovery-feedback" or "shared-geometry-feedback" or "base-qh-runtime" or "base-qh-feedback"?c.Table is 30 or 36:b12fMode.StartsWith("z-central-") || b12fMode is "local-store" or "central-store" or "central-exchanger" or "central-all" or "central-circ-retain" or "central-hx-retain" or "central-both-retain"?c.Table is 25 or 30 or 36:c.Table is 25 or 30 or 32 or 36 or 38 or 50)).ToArray();
}
if(b12fMode.StartsWith("ref5s")) caseSelection=caseSelection.Where(c=>c.Table is 25 or 30 or 32 or 36 or 38).ToArray();
var b12k=Environment.GetEnvironmentVariable("E5D5B12K_MODE")??"off";
var b12u=Environment.GetEnvironmentVariable("E5D5B12U_SITE_FREQUENCY")??"off";
var b12v=Environment.GetEnvironmentVariable("E5D5B12V_MEAN_CENTERED")??"off";
if(b12v is not ("off" or "1") || (b12v=="1" && b12k!="mixed" && b12eMode!="hp-default-rating")) throw new ArgumentException("B12V mean-centered requires isolated mixed or default-rated HP reference mode.");
if(b12u is not ("off" or "1") || (b12u=="1" && b12k!="mixed" && b12eMode!="hp-default-rating")) throw new ArgumentException("B12U site frequency requires isolated mixed or default-rated HP reference mode.");
if(b12k is not ("off" or "mixed" or "nwg" or "nwg-gates")) throw new ArgumentException("Unknown B12K mode");
if(b12k!="off") {
    if(b9GlobalMode!="b9a-stop-01-ledger" || b8aMode!="b8d" || b12eMode!="off" || b12dMode!="off" || b12fMode!="off" || nwgOnly || b11aMode!="off" || b11dOnly || b11gMode!="off" || b12bT8Only || b12bFanMode is not null || b10dAnnexOnly || scopedReference || referenceBoilerDiagnostic || legacyGasCount) throw new ArgumentException("B12K isolated guarded reference required");
    caseSelection=caseSelection.Where(c=>c.SemanticCase=="MAX_REFERENCE" && (b12k=="mixed" ? c.Table is 8 or 23 or 24 : c.Table is 43 or 44)).ToArray();
}
var b13aControl=args.Contains("--b13a-boiler-control",StringComparer.Ordinal);
if(b13aControl){
    if(b12dMode!="consolidated" || b12fMode!="off" || b12eMode!="off" || b12k!="off" || b11aMode!="off" || b11gMode!="off" || b11dOnly)
        throw new ArgumentException("B13A control requires the isolated B12D consolidated baseline");
    caseSelection=caseSelection.Where(c=>c.Table is 31 or 37 && c.SemanticCase is "REAL_REFERENCE" or "REAL_SITE").ToArray();
    if(caseSelection.Length!=4) throw new InvalidOperationException("B13A boiler control scope mismatch");
}
var ref5zThermalProbe = Environment.GetEnvironmentVariable("REF5Z_THERMAL_PROBE");
if (ref5zThermalProbe is not null) {
    if (ref5zThermalProbe is not ("printed" or "full-month")) throw new ArgumentException("REF5Z invalid thermal probe");
    if (candidateMode!="default" || b12fMode!="off" || b12eMode!="off" || b12dMode!="off" || b12k!="off" || b11gMode!="off" || b9GlobalMode!="off") throw new ArgumentException("REF5Z isolated thermal projection only");
    caseSelection=caseSelection.Where(c=>c.Table==59).ToArray();
}
var ref6tPowerTest=Environment.GetEnvironmentVariable("REF6T_DHW_RATING_TEST");
if (ref6tPowerTest is not null)
{
    if (ref6tPowerTest is not ("control" or "100" or "220") || args.Length != 2 ||
        Environment.GetEnvironmentVariables().Keys.Cast<string>().Any(k => (k.StartsWith("REF5") || k.StartsWith("REF6") || k.StartsWith("E5D5")) && k is not ("REF6T_DHW_RATING_TEST" or "E5D5B5_TRACE")))
        throw new ArgumentException("REF6T declared input test requires isolated ordinary route.");
    caseSelection=caseSelection.Where(c=>c.Table is 26 or 31 or 37 or 41 && c.SemanticCase is "REAL_REFERENCE" or "REAL_SITE").ToArray();
    if(caseSelection.Length!=8) throw new InvalidOperationException("REF6T scope mismatch");
}
var ref7dProbe=args.Contains("--ref7d-rating-probe",StringComparer.Ordinal);
var ref8aDistrict=args.Contains("--ref8a-district-evidence",StringComparer.Ordinal);
var ref7cUnified=ref8aDistrict || ref7dProbe || args.Contains("--ref7c-unified",StringComparer.Ordinal) || args.Contains("--ref7d-unified",StringComparer.Ordinal);
var ref7bUnified=ref7cUnified || args.Contains("--ref7b-unified",StringComparer.Ordinal);
var ref7Actual=ref7bUnified || args.Contains("--ref7-actual",StringComparer.Ordinal);
if(ref7Actual)
{
    if((args.Length!=3 && !(args.Length==4 && (args.Contains("--ref9c-production",StringComparer.Ordinal)||args.Contains("--ref10a-production",StringComparer.Ordinal)) && args.Contains("--ref7c-unified",StringComparer.Ordinal))) || Environment.GetEnvironmentVariables().Keys.Cast<string>().Any(k=>k.StartsWith("REF5")||k.StartsWith("REF6")||k.StartsWith("E5D5")))
        throw new ArgumentException("REF7 actual boiler comparison must not inherit historical switches.");
    if(ref8aDistrict) caseSelection=caseSelection.Where(c=>c.Table is 30 or 36).ToArray();
    if(ref7dProbe) caseSelection=caseSelection.Where(c=>c.Table is 46 or 48 && c.SemanticCase is "REAL_REFERENCE" or "REAL_SITE").ToArray();
    if(!ref7bUnified) caseSelection=caseSelection.Where(c=>c.SemanticCase is "REAL_REFERENCE" or "REAL_SITE" && H5056HeatingGenerationCatalog.TryResolve(Enum.Parse<H5056HeatingDhwPreset>(c.Preset),out var r) && ((r.Route==H5056HeatingGenerationRoute.CombinedBoiler && r.Modulating && r.Fuel!=H5056BoilerFuel.Oil && H5056HeatingGenerationCatalog.SupportsOibReferenceCoefficients(Enum.Parse<H5056HeatingDhwPreset>(c.Preset))) || (r.Route==H5056HeatingGenerationRoute.CombinedDistrictSecondary && !r.HasDhwStorage))).ToArray();
}
foreach (var c in caseSelection)
{
    var preset = Enum.Parse<H5056HeatingDhwPreset>(c.Preset, ignoreCase:false);
    var source = SourceState(preset);
    var classification = source.HasConflict ? "SOURCE_CONFLICT" : source.HasGap ? "SOURCE_GAP" : "";
    var execution = "NOT_EXECUTED";
    double? actual = null, delta = null;
    string reason;
    string[] diagnosticCodes = Array.Empty<string>();
    string[] runtimeOpen = Array.Empty<string>();
    double? actualHteb = null, monthlyMaxDelta = null;
    bool? monthlyPass = null;
    double[]? actualMonthlyHeb = null;
    if (!monthlyRows.TryGetValue((c.Table,c.Fall,c.SemanticCase),out var monthlyRow) ||
        monthlyRow.Vector.AnnualSpecificHEBKWhM2a != c.OfficialAnnualSpecificKWhM2a || monthlyRow.Table.Page != c.Page)
        throw new InvalidOperationException("Monthly and annual oracle mapping mismatch: " + c.Id);
    var monthlyOracle = monthlyRow.Vector;
    void CheckMonthly(ExecutionResult run) {
        actualHteb = run.ActualHteb;
        actualMonthlyHeb = run.MonthlyHeb;
        if(run.GasTrace is not null) gasTrace.Add(new { c.Id, c.Table, c.SemanticCase, Data=run.GasTrace });
        if(run.MaximumTrace is not null) maxTrace.Add(new { c.Id, c.Table, c.SemanticCase, Data=run.MaximumTrace });
        if(run.ServiceTrace is not null) serviceTrace.Add(new { c.Id,c.Table,c.SemanticCase,Data=run.ServiceTrace });
        if(run.B5Trace is not null) b5Trace.Add(new { c.Id,c.Table,c.SemanticCase,Data=run.B5Trace });
        if (run.MonthlyHeb is null) return;
        if (monthlyOracle.MonthlyHEBKWh.Length != 12 || run.MonthlyHeb.Length != 12) throw new InvalidOperationException("Invalid monthly oracle length: " + c.Id);
        monthlyMaxDelta = run.MonthlyHeb.Zip(monthlyOracle.MonthlyHEBKWh, (a,b)=>Math.Abs(a-b)).Max();
        monthlyPass = monthlyMaxDelta <= 0.011;
    }

    if(ref7bUnified && (!(c.SemanticCase=="MAX_REFERENCE"?H5050ReferenceComparisonMethod.Supports(preset):H5056ActualReferenceMethod.Supports(preset)) || (!ref7cUnified && (c.SemanticCase=="MAX_REFERENCE"?H5050ReferenceComparisonMethod.NeedsClimateClasses(preset):H5056ActualReferenceMethod.UsesLocalServiceCalendar(preset))))) {
        execution=ref7cUnified?"REF7C_NOT_INTEGRATED":"REF7B_NOT_INTEGRATED"; classification="SOURCE_GAP"; reason="Outside integrated reference-compatible scope; no numerical result or statutory admission";
        runtimeOpen=new[]{ref7cUnified?"REF7C_PENDING_INTEGRATION":"REF7B_PENDING_INTEGRATION"};
    }
    else if(ref7Actual) {
        var result=TryExecute(root,c.SemanticCase=="MAX_REFERENCE"?c with {ProjectFile=realReference[c.Table].ProjectFile}:c,preset,monthlyRow.Table.GrossFloorAreaM2,false,false,false,ref7Actual:true,ref7dRatingProbe:ref7dProbe,ref8aDistrictEvidence:ref8aDistrict);
        execution=result.State;actual=result.Actual;delta=actual-c.OfficialAnnualSpecificKWhM2a;
        diagnosticCodes=result.DiagnosticCodes;runtimeOpen=result.RuntimeOpenFindings;CheckMonthly(result);
        classification="SOURCE_GAP";reason=(ref7cUnified?"REF7C":"REF7B")+" unified reference-compatible H5056 method; no statutory admission";
    }
    else if(ref5zThermalProbe is not null) {
        // Table 58 matches Table 2 thermal-service topology (70/55, zone control,
        // 1/3 mains and riser, bare branches, steel DHW, no store/circulation).
        // Only use the existing gas combination scaffold to expose thermal loads.
        // Its generator output is deliberately discarded; it is NOT a CHP execution.
        var probe=TryExecute(root,c with {Preset=H5056HeatingDhwPreset.EfhGasCombination70_55.ToString()},H5056HeatingDhwPreset.EfhGasCombination70_55,monthlyRow.Table.GrossFloorAreaM2,false,false,false);
        execution=probe.Success?"THERMAL_PROJECTION_ONLY":probe.State;
        diagnosticCodes=probe.DiagnosticCodes; runtimeOpen=probe.RuntimeOpenFindings.Concat(new[]{"REF5Z_TABLE58_CHP_BLOCK_RETAINED"}).ToArray();
        if(probe.ServiceTrace is not null) serviceTrace.Add(new {c.Id,c.Table,c.SemanticCase,Data=probe.ServiceTrace});
        classification="SOURCE_GAP"; reason="REF5Z thermal-only Table 2 equivalent service projection, not CHP or a numerical HEB validation";
    }
    else if(b12k!="off")
    {
        var fixture=realReference[c.Table];
        if(fixture.Fixture!=c.Fixture || fixture.ProjectFile is null) throw new InvalidOperationException("B12K geometry mismatch");
        var result=TryExecute(root,c with {ProjectFile=fixture.ProjectFile},preset,monthlyRow.Table.GrossFloorAreaM2,false,false,false);
        execution=result.State;actual=result.Actual;delta=actual-c.OfficialAnnualSpecificKWhM2a;diagnosticCodes=result.DiagnosticCodes;runtimeOpen=result.RuntimeOpenFindings;CheckMonthly(result);
        classification="SOURCE_GAP";reason="B12K isolated reference service boundary; not admitted";
    }
    else if(b12fMode!="off")
    {
        var result=TryExecute(root,c,preset,monthlyRow.Table.GrossFloorAreaM2,false,false,false);
        execution=result.State;actual=result.Actual;delta=actual-c.OfficialAnnualSpecificKWhM2a;
        diagnosticCodes=result.DiagnosticCodes;runtimeOpen=result.RuntimeOpenFindings.Concat(new[]{"B12F_CONDITIONAL_ACTUAL_BOUNDARY"}).ToArray();CheckMonthly(result);
        classification="SOURCE_GAP";reason="B12F isolated validation-only actual equipment; no admission: "+b12fMode;
    }
    else if(b12eMode.StartsWith("gas-"))
    {
        var fixture=realReference[c.Table];
        if(fixture.Fixture!=c.Fixture || fixture.ProjectFile is null) throw new InvalidOperationException("B12I geometry mismatch");
        var result=TryExecute(root,c with {ProjectFile=fixture.ProjectFile},preset,monthlyRow.Table.GrossFloorAreaM2,false,false,false);
        execution=result.State;actual=result.Actual;delta=actual-c.OfficialAnnualSpecificKWhM2a;diagnosticCodes=result.DiagnosticCodes;runtimeOpen=result.RuntimeOpenFindings;CheckMonthly(result);
        classification="SOURCE_GAP";reason="B12I OIB gas absorption reference, conditional eAWZ and auxiliaries; not admitted";
    }
    else if(b12eMode!="off")
    {
        var plan=B12EReferenceEquipmentPlan.Resolve(c.Table,preset)??throw new InvalidOperationException("B12E missing reference plan");
        var fixture=realReference[c.Table]; var scaffold=realReference[plan.ScaffoldTable];
        if(fixture.Fixture!=scaffold.Fixture || fixture.ProjectFile!=scaffold.ProjectFile || fixture.ProjectFile is null) throw new InvalidOperationException("B12E scaffold geometry mismatch");
        // Evaluate each original geometry anew. No computed or published HEB is transferred from a sibling case.
        var result=TryExecute(root,c with {Table=plan.ScaffoldTable,Preset=plan.Scaffold.ToString(),ProjectFile=fixture.ProjectFile},plan.Scaffold,monthlyRow.Table.GrossFloorAreaM2,false,false,false);
        var tagged=result with {State=result.Success?"EXECUTED_B12E_REFERENCE_SCAFFOLD":result.State,MaximumTrace=new {Plan=plan,ActualPreset=preset.ToString(),OriginalTable=c.Table,Fixture=fixture.Fixture,Mode=b12eMode,Parent=result.MaximumTrace,StatutoryAdmission=false}};
        execution=tagged.State;actual=tagged.Actual;delta=actual-c.OfficialAnnualSpecificKWhM2a;diagnosticCodes=tagged.DiagnosticCodes;runtimeOpen=tagged.RuntimeOpenFindings.Concat(new[]{"B12E_REFERENCE_INHERITANCE_AND_OPERATOR_GATES"}).ToArray();CheckMonthly(tagged);
        classification="SOURCE_GAP";reason="B12E independently executed reference scaffold; OIB "+plan.Clause+"; "+plan.OpenInheritance+"; not admitted.";
    }
    else if(b11iMax)
    {
        // A shared reference archetype is an explicit conditional projection, not the actual T48 bivalent route.
        // Identical geometry and OIB reference clause are checked before evaluation. No oracle number is used to size the HP.
        var run=TryExecute(root,c with {ProjectFile=realReference[48].ProjectFile},H5056HeatingDhwPreset.EfhGroundwaterHeatPump,monthlyRow.Table.GrossFloorAreaM2,legacyGasCount,referenceBoilerDiagnostic,scopedReference,b11iEight?8:12);
        var tagged=run with {State=run.Success?"EXECUTED_B11I_SHARED_REFERENCE_DIAGNOSTIC":run.State,MaximumTrace=new {SharedReferenceArchetype="T46 conditional OIB reference construction on identical EFH_V2 geometry; not actual T48 generator dispatch",ReferenceRatingKw=b11iEight?8:12,Parent=run.MaximumTrace,StatutoryAdmission=false}};
        execution=tagged.State;actual=tagged.Actual;delta=actual-c.OfficialAnnualSpecificKWhM2a;diagnosticCodes=tagged.DiagnosticCodes;runtimeOpen=tagged.RuntimeOpenFindings;CheckMonthly(tagged);
        classification="SOURCE_GAP";reason="B11I shared OIB reference archetype; T48 actual graph and reference HP rating/thermal assumptions remain unqualified.";
    }
    else if(b11gMode!="off")
    {
        var run=TryExecute(root,c,preset,monthlyRow.Table.GrossFloorAreaM2,legacyGasCount,referenceBoilerDiagnostic,scopedReference);
        execution=run.State;actual=run.Actual;delta=actual-c.OfficialAnnualSpecificKWhM2a;
        diagnosticCodes=run.DiagnosticCodes;runtimeOpen=run.RuntimeOpenFindings;CheckMonthly(run);
        classification="SOURCE_GAP";reason="B11G/B11H isolated diagnostic; unresolved Table33, modulation, exact boundary, common timebase, boiler loss ownership and declared DHW charging rating applicability; never admitted.";
    }
    else if(c.SemanticCase == "MAX_REFERENCE")
    {
        // Fall 2 has no independent B8110 project; use the matched real-RK geometry
        // to materialize the explicitly distinct H5050 allowable LT/LV state.
        if(source.ExecutionAllowed && realReference.TryGetValue(c.Table,out var sibling) && sibling.ProjectFile is not null)
        {
            var run=TryExecute(root,c with { ProjectFile=sibling.ProjectFile },preset,monthlyRow.Table.GrossFloorAreaM2,legacyGasCount,referenceBoilerDiagnostic,scopedReference);
            execution=run.State; actual=run.Actual; delta=actual-c.OfficialAnnualSpecificKWhM2a;
            diagnosticCodes=run.DiagnosticCodes;runtimeOpen=run.RuntimeOpenFindings;CheckMonthly(run);
        }
        if(classification.Length==0) classification="VALIDATION_CONFLICT";
        reason=source.Reason+" H5050 §7.4.3 allowable reference diagnostic candidate; gain-state and reference equipment semantics remain unqualified; no statutory acceptance is granted.";
    }
    else if (classification.Length > 0)
    {
        reason = source.Reason;
        // Execute only when generic production is allowed. This confirms fail-visible source-open routes without bypassing blockers.
        if (source.ExecutionAllowed && c.SemanticCase != "MAX_REFERENCE" && c.ProjectFile is not null)
        {
            var run = TryExecute(root,c,preset,monthlyRow.Table.GrossFloorAreaM2,legacyGasCount,referenceBoilerDiagnostic,scopedReference);
            execution = run.State; actual=run.Actual; delta=actual.HasValue ? actual.Value-c.OfficialAnnualSpecificKWhM2a : null;
            diagnosticCodes=run.DiagnosticCodes; runtimeOpen=run.RuntimeOpenFindings; CheckMonthly(run);
        }
    }
    else
    {
        var run = TryExecute(root,c,preset,monthlyRow.Table.GrossFloorAreaM2,legacyGasCount,referenceBoilerDiagnostic,scopedReference);
        execution=run.State; actual=run.Actual; delta=actual.HasValue ? actual.Value-c.OfficialAnnualSpecificKWhM2a : null;
        diagnosticCodes=run.DiagnosticCodes; runtimeOpen=run.RuntimeOpenFindings; CheckMonthly(run);
        if (!(Environment.GetEnvironmentVariable("E5D5B12B_T8_EQ94_DIAGNOSTIC") == "1" && c.Table==8 && c.SemanticCase=="REAL_SITE") && candidateMode == "default" && run.Success && runtimeOpen.Length == 0 && delta.HasValue && Math.Abs(delta.Value) <= AnnualDisplayTolerance && monthlyPass == true)
        {
            classification = "SOURCE_EXACT_PASS";
            reason = $"Source semantics closed and executable; annual HEB is within printed 0.01 kWh/(m2 a) display tolerance ({delta.Value:+0.000000;-0.000000;0.000000}). All twelve monthly values also pass.";
        }
        else if (run.Success)
        {
            classification = "VALIDATION_CONFLICT";
            reason = $"Source semantics are closed, but current production does not reproduce the published annual H 5056-2 result (delta={delta:+0.000000;-0.000000;0.000000} kWh/(m2 a)); no target-derived correction is permitted.";
        }
        else
        {
            classification = "VALIDATION_CONFLICT";
            reason = "Source semantics are closed at the preset boundary, but the official vector cannot be materialized end-to-end with the current validation fixture/runtime. This is classified as validation-surface conflict rather than silently promoted.";
        }
    }

    if(b12bFanMode is not null) {
        classification="VALIDATION_CONFLICT";
        if(actual.HasValue) execution="EXECUTED_B12B_T54_FAN_DIAGNOSTIC";
        reason += " B12B conditional residential fan schedule; no statutory admission.";
    }
    if(b12cFanMode is not null) {
        classification="SOURCE_GAP";
        if(actual.HasValue) execution="EXECUTED_B12C_HWB_FAN_DIAGNOSTIC";
        reason += " B12C HWB fan-only counterfactual; no statutory admission.";
    }
    if(b12cDhwMode is not null) {
        classification="SOURCE_GAP";
        if(actual.HasValue) execution="EXECUTED_B12C_BRANCH_ONLY_DIAGNOSTIC";
        reason += " B12C branch-only topology counterfactual contradicts explicit Table 51 pipe descriptions; not admitted.";
    }
    if(b12bT8Only) {
        classification="VALIDATION_CONFLICT";
        if(actual.HasValue) execution="EXECUTED_B12B_T8_EQ94_DIAGNOSTIC";
        reason += " B12B Eq94 zero-fraction reconciliation is a validation-only hypothesis; no statutory admission.";
    }
    if(b12cIrMode is not null || b12cRoomMode is not null) {
        classification="SOURCE_GAP";
        if(actual.HasValue) execution="EXECUTED_B12C_FULL_MONTH_DIAGNOSTIC";
        reason += " B12C full positive month replaces printed fractional period only in validation; conditional Table38 area basis where applicable; no statutory admission.";
    }
    if (b12j!="off" && b11aMode!="off") { classification="SOURCE_GAP"; if(actual.HasValue) execution="EXECUTED_B12J_GROUNDWATER_DIAGNOSTIC"; reason += " B12J isolated generator sink and conditional period; not admitted."; }
    if (b11aMode == "local-dhw")
    {
        classification = "SOURCE_GAP";
        if (actual.HasValue) execution = "EXECUTED_B11A_TOPOLOGY_DIAGNOSTIC";
        reason += " B11A local DHW is a validation-only topology hypothesis; Table 45 presence unresolved. No statutory admission.";
    }

    if(b12dMode!="off" && c.SemanticCase!="MAX_REFERENCE" && (b12dMode=="consolidated"?B12DElementary(c.Table):B12DPeriodScope(c.Table))) {
        classification="SOURCE_GAP";
        if(actual.HasValue) execution="EXECUTED_B12D_DIAGNOSTIC";
        reason += " B12D conditional cross-family period/topology/fan replay; no normative admission.";
    }
    if(Ref6nDhwAudit.Mode is not null && preset==H5056HeatingDhwPreset.NwgDistrictHeating60_35 && c.SemanticCase is "REAL_REFERENCE" or "REAL_SITE") {
        classification="SOURCE_GAP"; reason += " REF6N explicit pipe insulation sensitivity; no normative admission.";
        if(actual.HasValue) execution="EXECUTED_REF6N_PIPE_DIAGNOSTIC";
    }
    if(ref6tPowerTest is not null) {
        classification="SOURCE_GAP"; reason += " REF6T synthetic explicit equipment input test, not a reconstruction of the published fixture; no statutory admission.";
        runtimeOpen=runtimeOpen.Concat(new[]{"REF6T_SYNTHETIC_INPUT_NOT_NORMATIVE_FIXTURE"}).ToArray();
        if(actual.HasValue) execution="EXECUTED_REF6T_DECLARED_INPUT_TEST";
    }
    for (int i=0;i<12;i++) {
        double? observed = actualMonthlyHeb?[i];
        double expected = monthlyOracle.MonthlyHEBKWh[i];
        cells.Add(new MonthlyCell(c.Id,c.Table,c.Fall,c.SemanticCase,i+1,expected,observed,observed-expected,observed.HasValue ? Math.Abs(observed.Value-expected)<=0.011 : null,execution));
    }
    results.Add(new CaseResult(c.Id,c.Table,c.Page,c.Family,c.Fall,c.SemanticCase,c.Preset,c.Fixture,
        c.OfficialAnnualSpecificKWhM2a,actual,delta,classification,execution,source.ExecutionAllowed && !ref7bUnified && ref6tPowerTest is null && b12k=="off" && b11dMode!="cross-class" && !b11iMax && !b12bT8Only && b12fMode=="off" && !b12eMode.StartsWith("gas-"),
        source.OpenFindings, runtimeOpen, diagnosticCodes,reason,c.OracleStatus,actualHteb,c.Id,monthlyMaxDelta,monthlyPass));
}

var allowed = new HashSet<string>(new[]{"SOURCE_EXACT_PASS","SOURCE_CONFLICT","SOURCE_GAP","VALIDATION_CONFLICT"},StringComparer.Ordinal);
if (results.Any(x=>!allowed.Contains(x.Classification))) throw new InvalidOperationException("Unclassified vector exists.");
var counts = results.GroupBy(x=>x.Classification).ToDictionary(g=>g.Key,g=>g.Count(),StringComparer.Ordinal);
var executed = results.Count(x=>x.ActualAnnualSpecificKWhM2a.HasValue);
var strictAnnualPass = results.Count(x=>x.Classification=="SOURCE_EXACT_PASS");
var report = new FinalReport("AT2025-H5056-E5D4A6-HEB-Recertification-v4",Release,DateTimeOffset.UtcNow,
    caseSelection.Length,executed,strictAnnualPass,counts,results,
    "B11G mode: "+b11gMode+"; B11D mode: "+b11dMode+"; B11A mode: "+b11aMode+"; E5D5B3 mode: "+candidateMode+". All non-default routes are diagnostic only. Maximum-reference candidates are diagnostic only. Only selected official vectors are classified; --b9c-nwg-only selects T43/T44 maximum-reference. SOURCE_EXACT_PASS is granted only when source semantics are closed, the production route executes without a validation-only bypass, and the published annual HEB and all twelve monthly values are reproduced within display tolerances. SOURCE_CONFLICT/SOURCE_GAP dominate target compatibility. No H 5056-2 target is a production input.");
var outDir=args.Length > 1 ? Path.GetFullPath(args[1]) : Path.Combine(root,"artifacts","wp23-r7h6-e5d4a-h5056-recertification"); Directory.CreateDirectory(outDir);
Ref6kPeriodPolicy.Write(outDir,JsonOptions());
File.WriteAllText(Path.Combine(outDir,"gas-equation-trace.json"),JsonSerializer.Serialize(gasTrace,JsonOptions())+Environment.NewLine);
File.WriteAllText(Path.Combine(outDir,"service-balance-trace.json"),JsonSerializer.Serialize(serviceTrace,JsonOptions())+Environment.NewLine);
if(Ref6iServiceOperators.Setting("E5D5B5_TRACE")=="1" || b10dAnnexOnly) File.WriteAllText(Path.Combine(outDir,"b5-boundary-trace.json"),JsonSerializer.Serialize(b5Trace,JsonOptions())+Environment.NewLine);
File.WriteAllText(Path.Combine(outDir,"maximum-reference-trace.json"),JsonSerializer.Serialize(maxTrace,JsonOptions())+Environment.NewLine);
File.WriteAllText(Path.Combine(outDir,b12bT8Only?"B12B_T8_DIAGNOSTIC_1.json":b11iMax?"B11I_T48_REFERENCE_1.json":b11dOnly?"B11D_T46_REFERENCE_1.json":b11aMode!="off"?"B11A_T46_TARGETED_2.json":b10dAnnexOnly?"B10D_ANNEX_TARGETED_4.json":nwgOnly?"H5056_2_NWG_TARGETED_2.json":"H5056_2_FINAL_RECERTIFICATION_113.json"),JsonSerializer.Serialize(report,JsonOptions())+Environment.NewLine);
WriteCsv(Path.Combine(outDir,b12bT8Only?"B12B_T8_DIAGNOSTIC_1.csv":b11iMax?"B11I_T48_REFERENCE_1.csv":b11dOnly?"B11D_T46_REFERENCE_1.csv":b11aMode!="off"?"B11A_T46_TARGETED_2.csv":b10dAnnexOnly?"B10D_ANNEX_TARGETED_4.csv":nwgOnly?"H5056_2_NWG_TARGETED_2.csv":"H5056_2_FINAL_RECERTIFICATION_113.csv"),results);
using (var w = new StreamWriter(Path.Combine(outDir,b12bT8Only?"B12B_T8_DIAGNOSTIC_MONTHLY_12.csv":b11iMax?"B11I_T48_REFERENCE_MONTHLY_12.csv":b11dOnly?"B11D_T46_REFERENCE_MONTHLY_12.csv":b11aMode!="off"?"B11A_T46_TARGETED_MONTHLY_24.csv":b10dAnnexOnly?"B10D_ANNEX_TARGETED_MONTHLY_48.csv":nwgOnly?"H5056_2_NWG_TARGETED_MONTHLY_24.csv":"H5056_2_MONTHLY_1356.csv"))) {
    w.WriteLine("id,table,fall,semantic_case,month,expected_heb_kwh,actual_heb_kwh,delta_kwh,numeric_pass,execution_state");
    foreach(var c in cells) w.WriteLine(string.Join(',',Csv(c.Id),c.Table,c.Fall,Csv(c.SemanticCase),c.Month,F(c.ExpectedHebKWh),F(c.ActualHebKWh),F(c.DeltaKWh),c.NumericPass?.ToString()??"",Csv(c.ExecutionState)));
}
Console.WriteLine($"E5D4A6 H5056 CENSUS COMPLETE: classified={results.Count}/{caseSelection.Length} executed={executed}; "+string.Join("; ",counts.OrderBy(x=>x.Key).Select(x=>$"{x.Key}={x.Value}")));
Console.WriteLine($"Numerical/source acceptance: {strictAnnualPass}/{caseSelection.Length}; matched monthly oracle execution: {results.Count(x=>x.MonthlyPass.HasValue)}; monthly pass: {results.Count(x=>x.MonthlyPass==true)}");
return strictAnnualPass == caseSelection.Length && results.All(x=>x.MonthlyPass==true) ? 0 : 2;

    static MixedReference.Receipt CalculateLegacyMixedClasses(H5050MaximumReferenceDiagnostic.Receipt hp,string file)
    {
        var header=File.ReadLines(file).First().Trim();
        if(header is not ("month,lower,hours" or "month,midpoint,hours")) throw new InvalidOperationException("REF6Q explicit class convention required");
        var midpoint=header=="month,midpoint,hours";
        var hist=File.ReadLines(file).Skip(1).Select(line=>line.Split(',')).Select(p=>(Month:int.Parse(p[0],System.Globalization.CultureInfo.InvariantCulture),Lower:int.Parse(p[1],System.Globalization.CultureInfo.InvariantCulture),Hours:double.Parse(p[2],System.Globalization.CultureInfo.InvariantCulture))).ToArray();
        if(hist.Length!=792 || hist.Select(x=>(x.Month,x.Lower)).Distinct().Count()!=792 || hist.Any(x=>x.Month<1||x.Month>12||x.Lower< -30||x.Lower>35||!double.IsFinite(x.Hours)||x.Hours<0)) throw new InvalidOperationException("REF5Y invalid histogram");
        var hours=Enumerable.Range(1,12).Select(m=>hist.Where(x=>x.Month==m).OrderBy(x=>x.Lower).Select(x=>x.Hours).ToArray()).ToArray();
        return MixedReference.Calculate(hp,new H5056ComparisonClimateClasses("Legacy explicit class-file input",hours),midpoint);
    }

static H5056ComparisonClimateClasses LoadComparisonClimate(string root,ClimateBasis basis)
{
    var data=System.Text.Json.JsonSerializer.Deserialize<Dictionary<string,double[][]>>(File.ReadAllText(Path.Combine(root,"validation","REF7C","comparison_climate.json")))!;
    var key=basis==ClimateBasis.Site?"SK":"RK";
    return new H5056ComparisonClimateClasses("Archived AP hourly frequency, "+key+"; not independent Annex C",data[key],basis);
}
static H5056GeneratorSinkPolicy B11JSinkPolicy()=>Environment.GetEnvironmentVariable("E5D5B11J_SINK") switch {null or "legacy"=>H5056GeneratorSinkPolicy.LegacyMonthlyCircuit,"monthly"=>H5056GeneratorSinkPolicy.MonthlyGeneratorLinear,"interval"=>H5056GeneratorSinkPolicy.IntervalGeneratorLinear,_=>throw new InvalidOperationException("Unknown B11J sink policy")};

static SourceAssessment SourceState(H5056HeatingDhwPreset preset)
{
    var md=H5056HeatingDhwCatalog.Metadata(preset);
    var open=H5056ConventionalGeneratorSourceSemantics.OpenFindingIdsForPreset(preset)
        .Concat(H5056HeatPumpSourceSemantics.OpenFindingIdsForPreset(preset))
        .Concat(H5056SolarThermalSourceSemantics.OpenFindingIdsForPreset(preset))
        .Concat(H5056ChpSourceSemantics.OpenFindingIdsForPreset(preset)).Distinct(StringComparer.Ordinal).ToList();
    if (preset is H5056HeatingDhwPreset.EfhPvDirectElectric or H5056HeatingDhwPreset.EfhPvDirectElectricBattery or H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandate or H5056HeatingDhwPreset.EfhPvDirectElectricBatterySolarMandateMonthlyConversion)
        open.AddRange(new[]{"AUD-H5056-034","AUD-H5056-035","AUD-H5056-036"});
    if (preset == H5056HeatingDhwPreset.MfhOldIndividualStoveWithElectricBoiler)
        open.Add("B12D-T16-DHW-PRESENCE-CONFLICT"); // Table 16 describes mains/risers; catalog excludes them. Numerical agreement is not source closure.
    open=open.Distinct(StringComparer.Ordinal).ToList();
    var conflicts=new HashSet<string>(new[]{"AUD-H5056-001","AUD-H5056-003","AUD-H5056-013","AUD-H5056-016","B12D-T16-DHW-PRESENCE-CONFLICT"},StringComparer.Ordinal);
    var hasConflict=open.Any(conflicts.Contains);
    var allowed=H5056ConventionalGeneratorSourceSemantics.ProductionExecutionAllowedForPreset(preset)
        && H5056HeatPumpSourceSemantics.ProductionExecutionAllowedForPreset(preset)
        && H5056SolarThermalSourceSemantics.ProductionExecutionAllowedForPreset(preset)
        && H5056ChpSourceSemantics.ProductionExecutionAllowedForPreset(preset);
    var reason = hasConflict
        ? "One or more unresolved H 5056-1/H 5056-2 or internal source semantics conflicts govern this route: "+string.Join(", ",open)+"."
        : open.Count>0 ? "One or more required normative inputs/semantics remain source-open: "+string.Join(", ",open)+"." : "Source semantics closed for this preset.";
    return new SourceAssessment(open.Count>0,hasConflict,allowed,open.ToArray(),reason);
}

static bool B12DElementary(int table)=>table is 8 or 23 or 24 or >=54 and <=57;
static bool B12DPeriodScope(int table)=>B12DElementary(table)||table is 5 or 6 or 7 or 9 or 10 or 11 or 21 or 22 or 26 or 27 or 28 or 29 or 31 or 33 or 34 or 35 or 37 or 39 or 40 or 41 or 43 or 44;
static ExecutionResult TryExecute(string root, CaseDefinition c, H5056HeatingDhwPreset preset,double expectedBgf,bool legacyGasCount,bool referenceBoilerDiagnostic,bool scopedReference,double? b11iReferenceRatingKw=null,bool ref7Actual=false,bool ref7dRatingProbe=false,bool ref8aDistrictEvidence=false)
{
    try
    {
        var path=Path.Combine(root,"validation","B8110_6_2_2025","execution","projects",c.Fixture,c.ProjectFile!);
        var project=EawJson.DeserializeProject(File.ReadAllText(path));
        project=ResolveLocation(project);
        var zone=project.UseZones.Single();
        var basis=c.SemanticCase=="REAL_SITE"?ClimateBasis.Site:ClimateBasis.Reference;
        var definition=new H5056HeatingDhwDefinition(zone.Id,preset,"Phase 5.10 mandatory 113-vector recertification");
        definition = H5056FixtureEquipment.Materialize(definition, legacyGasCount);
        if (Environment.GetEnvironmentVariable("REF6T_DHW_RATING_TEST") is string powerTest)
        {
            // Synthetic actual-equipment declaration, NOT a reconstruction of Table19's blank P_TW,KN.
            // The input is used through the ordinary calculator and never admitted against the fixture oracle.
            if (c.Table is not (26 or 31 or 37 or 41) || c.SemanticCase is not ("REAL_REFERENCE" or "REAL_SITE")) throw new InvalidOperationException("REF6T test scope");
            var row=H5056DhwLossCatalog.Resolve(preset);
            var volume=H5056DhwLossCatalog.StorageVolumeLitres(row.StorageType,0.8*(row.GrossFloorAreaPerSystemSquareMetres ?? zone.ConditionedGrossFloorAreaSquareMetres/row.SystemUnitCount));
            row=row with {StorageVolumeLitres=volume,SourceTranscribed=false,ProjectDeclaredAndValidated=true,Source="REF6T synthetic physical topology for actual input integration test only"};
            const string gen="REF6T-SYNTHETIC-GENERATOR",tank="REF6T-SYNTHETIC-CYLINDER";
            definition=definition with {DhwTopology=new H5056DhwPhysicalTopology(row,H5056DhwGeneratorConnection.SharedHeatingGenerator,gen,row.Source),
                StorageTopology=new[]{new H5056StorageTopologyDescriptor(H5056StorageServiceRole.DomesticHotWater,row.StorageType.ToString(),volume,row.StorageLocation.ToString(),row.Source){PhysicalStorageId=tank}},
                ActualDhwServiceRating=powerTest=="control"?null:new H5056ActualDhwServiceRating(gen,tank,double.Parse(powerTest,System.Globalization.CultureInfo.InvariantCulture),"REF6T synthetic test input; not normative fixture evidence")};
        }
        var b12d=Ref6iServiceOperators.Setting("E5D5B12D_MODE")??"off";
        var b12dReal=c.SemanticCase is "REAL_REFERENCE" or "REAL_SITE";
        var b12dPeriod=b12dReal && (b12d=="period" && B12DPeriodScope(c.Table) || (b12d is "elementary" or "consolidated") && B12DElementary(c.Table));
        var b12dLocal=b12dPeriod && (b12d is "elementary" or "consolidated") && (c.Table is 23 or >=54 and <=57);
        var b12dIr=b12dLocal && c.Table>=54;
        if(b12dLocal) {
            var row=H5056DhwLossCatalog.Resolve(preset) with {DistributionAndRiserApplicable=false,SourceTranscribed=false,ProjectDeclaredAndValidated=false,Source="B12D decentralized absence counterfactual, pipe descriptions unresolved"};
            definition=definition with {DhwTopology=new H5056DhwPhysicalTopology(row,H5056DhwGeneratorConnection.IndependentDirectElectric,"B12D-DHW-"+zone.Id.Value,"B12D branch-only counterfactual; no admission")};
        }
        if (Environment.GetEnvironmentVariable("E5D5B12C_DHW_TOPOLOGY") == "branch-only" && c.Table==54 && c.SemanticCase is "REAL_REFERENCE" or "REAL_SITE") {
            var row=H5056DhwLossCatalog.Resolve(preset) with { DistributionAndRiserApplicable=false, SourceTranscribed=false, ProjectDeclaredAndValidated=false,
                Source="B12C validation-only absence counterfactual; Table 51 describes distribution and riser" };
            definition=definition with { DhwTopology=new H5056DhwPhysicalTopology(row,H5056DhwGeneratorConnection.IndependentDirectElectric,"B12C-DHW-"+zone.Id.Value,"B12C branch-only counterfactual; no admission") };
        }
        // B12B isolated T8 negative-state diagnostic; not an approved Eq.94 replacement.
        if ((Environment.GetEnvironmentVariable("E5D5B12B_T8_EQ94_DIAGNOSTIC") == "1" || b12dPeriod) && c.Table==8 && c.SemanticCase=="REAL_SITE")
            definition=definition with { ReconcilePositiveH5050DemandWithZeroHeatingFraction=true, SourceId=definition.SourceId+"; B12B validation-only Eq94 fallback" };

        // Diagnostic-only isolated invocation: the run is used only for Fall 2 output.
        // Use §18 rows identical to the OIB reference coefficients; retain the fixture's power
        // and other topology. Representative year selects the coefficient row, not an installed year.
        H5056Section18BoilerSelector? referenceSelector = null;
        if (referenceBoilerDiagnostic && c.SemanticCase == "MAX_REFERENCE")
        {
            referenceSelector = preset switch
            {
                H5056HeatingDhwPreset.EfhGasCombination70_55 or H5056HeatingDhwPreset.MfhGasCombinationPost1994 or H5056HeatingDhwPreset.MfhCondensingBoilerImprovedPost1999 =>
                    new(H5056Section18FuelClass.Gaseous,H5056Section18BoilerFamily.Condensing,2015,H5056HeatingGenerationCatalog.Resolve(preset).NominalPowerPerSystemKilowatts),
                H5056HeatingDhwPreset.EfhPelletLowTemperature70_55 or H5056HeatingDhwPreset.MfhPelletCondensing70_55 =>
                    new(H5056Section18FuelClass.Solid,H5056Section18BoilerFamily.PelletAutomatic,2021,H5056HeatingGenerationCatalog.Resolve(preset).NominalPowerPerSystemKilowatts),
                _ => null
            };
            if (referenceSelector is not null)
            {
                var metadata = H5056HeatingDhwCatalog.Metadata(preset);
                definition = definition with { GeneratorClassification = new H5056GeneratorClassification(
                    metadata.GeneratorKind, metadata.EnergyCarrier, "OIB_REFERENCE_DIAGNOSTIC_ONLY", null, referenceSelector.NominalPowerKilowatts)
                    { Section18BoilerSelector = referenceSelector },
                    SourceId = definition.SourceId + "; diagnostic OIB-RL6 reference boiler coefficients" };
            }
        }
        var candidateMode = Ref6iServiceOperators.Setting("E5D5B3_MODE") ?? "default";
        if (Ref6nDhwAudit.Mode is not null && preset==H5056HeatingDhwPreset.NwgDistrictHeating60_35 && b12dReal)
        {
            var row=Ref6nDhwAudit.Apply(H5056DhwLossCatalog.Resolve(preset));
            definition=definition with {DhwTopology=new H5056DhwPhysicalTopology(row,H5056DhwGeneratorConnection.SharedHeatingGenerator,
                "REF6N-NWG-"+zone.Id.Value,"Explicit insulation sensitivity; non-admitted")};
        }

        if ((candidateMode.StartsWith("calendar-fw-",StringComparison.Ordinal) && preset == H5056HeatingDhwPreset.NwgDistrictHeating60_35) || (candidateMode.StartsWith("b7d-pre2025-",StringComparison.Ordinal) && preset is H5056HeatingDhwPreset.NwgDistrictHeating60_35 or H5056HeatingDhwPreset.EfhDistrictHeating70_55) || ((candidateMode is "b7d-cross-pre2025-full-runtime" or "b7d-cross-pre2025-runtime") && preset is H5056HeatingDhwPreset.NwgDistrictHeating60_35 or H5056HeatingDhwPreset.EfhDistrictHeating70_55 or H5056HeatingDhwPreset.MfhDistrictHeating))
        {
            // H5056-2 Table 42 gives 3/3 thickness, but no installation era. Restrict the hypothesis to this fixture.
            var row=H5056DhwLossCatalog.Resolve(preset) with {
                DistributionInsulation=H5056PipeInsulationRatio.EqualDiameterPre2025,
                RiserInsulation=H5056PipeInsulationRatio.EqualDiameterPre2025,
                SourceTranscribed=false, ProjectDeclaredAndValidated=false,
                Source="Pre-2025 DHW insulation diagnostic only; 3/3 installation era unspecified" };
            definition=definition with { DhwTopology=new H5056DhwPhysicalTopology(row,H5056DhwGeneratorConnection.SharedHeatingGenerator,
                "E5D5B3-FW-"+zone.Id.Value,"Unspecified installation era; numerical hypothesis") };
        }
        if((candidateMode.Contains("both-pipes",StringComparison.Ordinal) && preset==H5056HeatingDhwPreset.NwgDistrictHeating60_35) || (candidateMode.StartsWith("b7d-pre2025-",StringComparison.Ordinal) && preset is H5056HeatingDhwPreset.NwgDistrictHeating60_35 or H5056HeatingDhwPreset.EfhDistrictHeating70_55) || ((candidateMode is "b7d-cross-pre2025-full-runtime" or "b7d-cross-pre2025-runtime") && preset is H5056HeatingDhwPreset.NwgDistrictHeating60_35 or H5056HeatingDhwPreset.EfhDistrictHeating70_55 or H5056HeatingDhwPreset.MfhDistrictHeating))
            definition=definition with {HeatingDistributionAuthoring=new H5056HeatingDistributionAuthoringDefinition(
                DistributionInsulation:H5056PipeInsulationRatio.EqualDiameterPre2025,RiserInsulation:H5056PipeInsulationRatio.EqualDiameterPre2025,
                SourceId:"Pre-2025 heating pipe hypothesis; installation era unspecified")};
        // E5D5B4: Table 45 says "2-fach gedämmt", not "2/3 gedämmt".
        // Test double-diameter Table 10/27 separately for DHW and heating; no default catalog promotion.
        if(candidateMode.StartsWith("b4-hp-double-",StringComparison.Ordinal) && preset==H5056HeatingDhwPreset.EfhGroundwaterHeatPump)
        {
            if(candidateMode == "b4-hp-double-dhw" || candidateMode.StartsWith("b4-hp-double-both",StringComparison.Ordinal))
            {
                var row=H5056DhwLossCatalog.Resolve(preset) with {
                    DistributionInsulation=H5056PipeInsulationRatio.DoubleDiameter,
                    RiserInsulation=H5056PipeInsulationRatio.DoubleDiameter,
                    SourceTranscribed=false, ProjectDeclaredAndValidated=false,
                    Source="E5D5B4 Table 45 double-diameter interpretation diagnostic" };
                definition=definition with { DhwTopology=new H5056DhwPhysicalTopology(row,H5056DhwGeneratorConnection.IndependentDirectElectric,
                    "E5D5B4-HP-"+zone.Id.Value,"Table 45 double-insulation interpretation, non-admitted") };
            }
            if(candidateMode == "b4-hp-double-heating" || candidateMode.StartsWith("b4-hp-double-both",StringComparison.Ordinal))
                definition=definition with { HeatingDistributionAuthoring=new H5056HeatingDistributionAuthoringDefinition(
                    DistributionInsulation:H5056PipeInsulationRatio.DoubleDiameter,RiserInsulation:H5056PipeInsulationRatio.DoubleDiameter,
                    BranchInsulation:H5056PipeInsulationRatio.DoubleDiameter,SourceId:"E5D5B4 Table 45 double-insulation interpretation diagnostic") };
        }
        if(preset==H5056HeatingDhwPreset.EfhGroundwaterHeatPump && candidateMode.StartsWith("b4-hp-double-both-",StringComparison.Ordinal))
        {
            var period=candidateMode switch {
                "b4-hp-double-both-2017"=>H5056HeatPumpConstructionPeriod.From2017To2022,
                "b4-hp-double-both-2023"=>H5056HeatPumpConstructionPeriod.From2023To2024,
                "b4-hp-double-both-2025"=>H5056HeatPumpConstructionPeriod.From2025,
                _=>throw new ArgumentException("Unsupported Table 41 period")};
            definition=definition with {Overrides=new H5056SystemOverrides(HeatPumpConstructionPeriod:period)};
        }
        // B5 counterfactual: Table 15 declares distribution/riser defaults, so local-only
        // topology is NOT source-admitted. Keep equipment and dwelling counts fixed.
        if (candidateMode.StartsWith("b5-local-",StringComparison.Ordinal) && preset==H5056HeatingDhwPreset.MfhGasCombinationPost1994)
        {
            if(candidateMode is "b5-local-heating" or "b5-local-both")
                definition=definition with {HeatingDistributionAuthoring=new H5056HeatingDistributionAuthoringDefinition(
                    DistributionLengthMetres:0,RiserLengthMetres:0,SourceId:"B5 local branch-only heating counterfactual; contradicts Table 15 default lengths")};
            if(candidateMode is "b5-local-dhw" or "b5-local-both")
            {
                var row=H5056DhwLossCatalog.Resolve(preset) with {DistributionAndRiserApplicable=false,SourceTranscribed=false,ProjectDeclaredAndValidated=false,
                    Source="B5 local branch-only DHW counterfactual; contradicts Table 15 default lengths"};
                definition=definition with {DhwTopology=new H5056DhwPhysicalTopology(row,H5056DhwGeneratorConnection.SharedHeatingGenerator,
                    "B5-local-"+zone.Id.Value,"Non-admitted topology sensitivity")};
            }
        }
        // B11A: test local DHW topology as a declared counterfactual, not as a new default.
        if (Environment.GetEnvironmentVariable("E5D5B11A_MODE")=="local-dhw" && preset==H5056HeatingDhwPreset.EfhGroundwaterHeatPump)
        {
            var row=H5056DhwLossCatalog.Resolve(preset) with { DistributionAndRiserApplicable=false,
                SourceTranscribed=false, ProjectDeclaredAndValidated=false,
                Source="B11A Table 45 decentralized electric storage topology hypothesis, not source-admitted" };
            definition=definition with { DhwTopology=new H5056DhwPhysicalTopology(row,H5056DhwGeneratorConnection.IndependentDirectElectric,
                "B11A-local-DHW-"+zone.Id.Value,"Validation only; actual distribution/riser existence unresolved") };
        }
        var b11g=Environment.GetEnvironmentVariable("E5D5B11G_MODE")??"off";
        if(b11g!="off")
        {
            var row=H5056DhwLossCatalog.Resolve(preset);
            definition=definition with { SourceId="B11G_VALIDATION_ONLY:"+b11g+(Environment.GetEnvironmentVariable("REF5U_TOPOLOGY")=="1"?":REF5U":""),
                DhwTopology=new H5056DhwPhysicalTopology(row,H5056DhwGeneratorConnection.SharedHeatingGenerator,"B11G-HP","Table47 separate HP DHW tank"),
                HeatingStorageAuthoring=new H5056HeatingStorageAuthoringDefinition(ExplicitVolumeLitres:200,Location:H5056PipeLocation.Conditioned,
                    TemperatureRoute:b11g.StartsWith("hp-buffer",StringComparison.Ordinal)?H5056HeatingStorageTemperatureRoute.HeatPumpWithoutDhw:H5056HeatingStorageTemperatureRoute.ManuallyFedHeatingBoiler,
                    SourceId:"B11G conditional temperature, fixed Table30 HP buffer volume") {PhysicalStorageId="B11G-HEATING-BUFFER"} };
        }
        // B13B: change the volume only, before pre-balance. Preserve the explicitly indirect
        // storage type and 60 C MFH temperature. Table 13 HP applicability remains conditional.
        if ((Environment.GetEnvironmentVariable("E5D5B12F_MODE")??"").StartsWith("gas-fan-hpstore-"))
        {
            if(preset!=H5056HeatingDhwPreset.MfhGasHeatPump) throw new InvalidOperationException("B13B HP storage scope");
            var row=H5056DhwLossCatalog.Resolve(preset) with {StorageVolumeLitres=Math.Max(250,2.50*0.8*zone.ConditionedGrossFloorAreaSquareMetres),SourceTranscribed=false,ProjectDeclaredAndValidated=false,Source="B13B Table13 HP volume candidate; generic indirect loss row retained"};
            definition=definition with {DhwTopology=new H5056DhwPhysicalTopology(row,H5056DhwGeneratorConnection.SharedHeatingGenerator,"B13B-GAS-HP","B13B isolated HP volume candidate")};
        }
        var ref5sMode=Environment.GetEnvironmentVariable("E5D5B12F_MODE")??"off";
        var ref5s=ref5sMode.StartsWith("ref5s");
        if(ref5s && preset==H5056HeatingDhwPreset.MfhGasHeatPump) {
            var row=H5056DhwLossCatalog.Resolve(preset) with {LocalStorageUnitCount=36, StorageType=H5056DhwStorageType.IndirectHeatPumpPost1994,SourceTranscribed=false,ProjectDeclaredAndValidated=false,Source="REF5S candidate: central plant, 36 local stores; Table20 conditioned placement retained"};
            if(ref5sMode is "ref5s-local" or "ref5s-shared") row=row with { DistributionAndRiserApplicable=false, StorageLocation=H5056PipeLocation.Unconditioned, Source="REF5S alternative topology hypothesis, not source-admitted"};
            if(ref5sMode=="ref5s-shared") row=row with {GrossFloorAreaPerSystemSquareMetres=null};
            definition=definition with {DhwTopology=new H5056DhwPhysicalTopology(row,H5056DhwGeneratorConnection.SharedHeatingGenerator,"REF5S-CENTRAL-GAS","REF5S explicit mixed ownership candidate")};
            if(ref5sMode=="ref5s-shared") definition=definition with {HeatingDistributionAuthoring=new H5056HeatingDistributionAuthoringDefinition(DistributionLengthMetres:0,RiserLengthMetres:0,SourceId:"REF5S diagnostic local heating pipes; central distribution presence source-open")};
        }
        var ref5tStage=ref5sMode=="ref5s-shared" ? Environment.GetEnvironmentVariable("REF5T_STAGE") ?? "off" : "off";
        if(ref5tStage is not ("off" or "tertiary" or "network" or "calendar")) throw new InvalidOperationException("Unknown REF5T stage");
        bool ref5t=ref5tStage!="off" && c.Table is 25 or 30 or 36;
        bool ref5tNetwork=ref5t && (ref5tStage is "network" or "calendar") && c.Table is 30 or 36;
        if(ref5t && c.Table==25) definition=definition with {HeatingDistributionAuthoring=new H5056HeatingDistributionAuthoringDefinition(DistributionLengthMetres:0,RiserLengthMetres:0,SourceId:"REF5T conditional local tertiary heating topology")};
        if(ref5sMode=="ref5s-shared" && c.Table==25) {
            var row=H5056DhwLossCatalog.Resolve(preset) with {DistributionAndRiserApplicable=false,SourceTranscribed=false,ProjectDeclaredAndValidated=false,Source="REF5S diagnostic local-only DHW topology"};
            definition=definition with {DhwTopology=new H5056DhwPhysicalTopology(row,H5056DhwGeneratorConnection.SharedHeatingGenerator,"REF5S-TERTIARY","REF5S conditional local storage")};
        }
        var localValidationBufferTopology=Environment.GetEnvironmentVariable("REF5U_TOPOLOGY")=="1";
        var ref5w=Environment.GetEnvironmentVariable("REF5W_MODE");
        double[][]? ref5wHours=null;
        if(ref5w is not null) {
            if(!localValidationBufferTopology || c.Table is not (46 or 48) || c.SemanticCase is not ("REAL_REFERENCE" or "REAL_SITE")) throw new InvalidOperationException("REF5W fixture scope");
            if(ref5w=="replay") ref5wHours=System.Text.Json.JsonSerializer.Deserialize<Dictionary<string,double[][]>>(File.ReadAllText(Environment.GetEnvironmentVariable("REF5W_REPLAY")!))![c.Id];
        }
        if(localValidationBufferTopology) {
            if(c.SemanticCase is not ("REAL_REFERENCE" or "REAL_SITE") || !(c.Table==46 && Environment.GetEnvironmentVariable("E5D5B11A_MODE")=="local-dhw" && Environment.GetEnvironmentVariable("E5D5B12J_MODE")=="full-interval" || c.Table==48 && b11g!="off" || c.Table==50 && ref5sMode.StartsWith("solar-"))) throw new InvalidOperationException("REF5U isolated actual cases only");
            definition=definition with { HeatingDistributionAuthoring=new H5056HeatingDistributionAuthoringDefinition(DistributionLengthMetres:0,RiserLengthMetres:0,SourceId:"REF5U alternative local-only topology, source-open") };
            if(Environment.GetEnvironmentVariable("REF5U_LEGACY_PIPES")=="1" && c.Table is 48 or 50) definition=definition with {HeatingDistributionAuthoring=definition.HeatingDistributionAuthoring! with {BranchInsulation=H5056PipeInsulationRatio.EqualDiameterPre2025} };
            if(Environment.GetEnvironmentVariable("REF5U_SOLAR_REGISTER")=="1" && c.Table==50) definition=definition with {HeatingStorageAuthoring=new H5056HeatingStorageAuthoringDefinition(HasSolarRegister:true,SolarRegisterConnectionsInsulated:true,SourceId:"REF5U conditional solar connection pair Table32")};
            if(c.Table==48) definition=definition with { DhwTopology=definition.DhwTopology! with { LossInput=definition.DhwTopology!.LossInput with {DistributionAndRiserApplicable=false,SourceTranscribed=false,ProjectDeclaredAndValidated=false,Source="REF5U local DHW hypothesis"} }, HeatingStorageAuthoring=definition.HeatingStorageAuthoring! with {TemperatureRoute=H5056HeatingStorageTemperatureRoute.HeatingBoiler} };
            if(c.Table==50) {
                var row=H5056DhwLossCatalog.Resolve(preset) with {DistributionAndRiserApplicable=false,SourceTranscribed=false,ProjectDeclaredAndValidated=false,Source="REF5U local DHW hypothesis"};
                definition=definition with {DhwTopology=new H5056DhwPhysicalTopology(row,H5056DhwGeneratorConnection.SharedHeatingGenerator,"REF5U-WOODCHIP","REF5U conditional local topology")};
            }
        }
        var ref7Reference=ref7Actual && c.SemanticCase=="MAX_REFERENCE";
        var ref7District=ref7Actual && (!ref7Reference || preset==H5056HeatingDhwPreset.NwgDistrictHeating60_35) && H5056HeatingGenerationCatalog.TryResolve(preset,out var ref7Gen) && ref7Gen.Route==H5056HeatingGenerationRoute.CombinedDistrictSecondary;
        if(ref7Actual && !ref7Reference && H5056ActualReferenceMethod.UsesLocalServiceCalendar(preset)) {
            var gw=preset==H5056HeatingDhwPreset.EfhGroundwaterHeatPump;
            var solar=H5056ActualReferenceMethod.IsSolarWoodchip(preset);
            var row=H5056DhwLossCatalog.Resolve(preset) with {DistributionAndRiserApplicable=false,SourceTranscribed=false,ProjectDeclaredAndValidated=false,Source="Explicit comparison input: local service topology; source open"};
            definition=definition with {DhwTopology=new H5056DhwPhysicalTopology(row,gw?H5056DhwGeneratorConnection.IndependentDirectElectric:H5056DhwGeneratorConnection.SharedHeatingGenerator,"LOCAL-SERVICE",row.Source),HeatingDistributionAuthoring=new H5056HeatingDistributionAuthoringDefinition(DistributionLengthMetres:0,RiserLengthMetres:0,SourceId:row.Source)};
            if(!gw) definition=definition with {HeatingDistributionAuthoring=definition.HeatingDistributionAuthoring! with {BranchInsulation=H5056PipeInsulationRatio.EqualDiameterPre2025},HeatingStorageAuthoring=solar?new H5056HeatingStorageAuthoringDefinition(HasSolarRegister:true,SolarRegisterConnectionsInsulated:true,SourceId:"Explicit solar register comparison input"):new H5056HeatingStorageAuthoringDefinition(ExplicitVolumeLitres:200,Location:H5056PipeLocation.Conditioned,TemperatureRoute:H5056HeatingStorageTemperatureRoute.HeatingBoiler,SourceId:"Explicit boiler-buffer comparison input"){PhysicalStorageId="LOCAL-HEATING-BUFFER"}};
        }
        if(ref7Actual && !ref7Reference && H5056ActualReferenceMethod.IsGasAbsorption(preset)) {
            var row=H5056DhwLossCatalog.Resolve(preset) with {LocalStorageUnitCount=36, StorageType=H5056DhwStorageType.IndirectHeatPumpPost1994,DistributionAndRiserApplicable=false,StorageLocation=H5056PipeLocation.Unconditioned,GrossFloorAreaPerSystemSquareMetres=null,SourceTranscribed=false,ProjectDeclaredAndValidated=false,Source="Declared central gas HP/local storage comparison configuration; source open"};
            definition=definition with {DhwTopology=new H5056DhwPhysicalTopology(row,H5056DhwGeneratorConnection.SharedHeatingGenerator,"GAS-CENTRAL",row.Source),HeatingDistributionAuthoring=new H5056HeatingDistributionAuthoringDefinition(DistributionLengthMetres:0,RiserLengthMetres:0,SourceId:row.Source),Overrides=new H5056SystemOverrides(NominalHeatingPowerKilowatts:220)};
        }
        if(ref7Actual && !ref7Reference && H5056ActualReferenceMethod.IsTertiary(preset) && !H5056ActualReferenceMethod.IsTwoPipe(preset)) {
            var row=H5056DhwLossCatalog.Resolve(preset) with {DistributionAndRiserApplicable=false,SourceTranscribed=false,ProjectDeclaredAndValidated=false,Source="Declared local tertiary comparison topology"};
            definition=definition with {DhwTopology=new H5056DhwPhysicalTopology(row,H5056DhwGeneratorConnection.SharedHeatingGenerator,"LOCAL-TERTIARY",row.Source),HeatingDistributionAuthoring=new H5056HeatingDistributionAuthoringDefinition(DistributionLengthMetres:0,RiserLengthMetres:0,SourceId:row.Source)};
        }
        if(ref7Actual && !ref7Reference && (preset==H5056HeatingDhwPreset.MfhGasRoomHeaterWithElectricBoiler || H5056ActualReferenceMethod.IsInfrared(preset))) {
            var row=H5056DhwLossCatalog.Resolve(preset) with {DistributionAndRiserApplicable=false,SourceTranscribed=false,ProjectDeclaredAndValidated=false,Source="Declared local-only DHW comparison topology; source open"};
            definition=definition with {DhwTopology=new H5056DhwPhysicalTopology(row,H5056DhwGeneratorConnection.IndependentDirectElectric,"LOCAL-DHW-"+zone.Id.Value,row.Source)};
        }
        if(ref7Actual && !ref7Reference && H5056ActualReferenceMethod.IsRoom(preset)) definition=definition with {ReconcilePositiveH5050DemandWithZeroHeatingFraction=true};
        if(ref7District)
        {
            var row=H5056DhwLossCatalog.Resolve(preset) with {DistributionInsulation=H5056PipeInsulationRatio.EqualDiameterPre2025,RiserInsulation=H5056PipeInsulationRatio.EqualDiameterPre2025,SourceTranscribed=false,ProjectDeclaredAndValidated=false,Source="Explicit historical insulation comparison input; era unspecified in table"};
            definition=definition with {DhwTopology=new H5056DhwPhysicalTopology(row,H5056DhwGeneratorConnection.SharedHeatingGenerator,"REF7-FW-"+zone.Id.Value,"Declared comparison input, not confirmed installation era"),HeatingDistributionAuthoring=new H5056HeatingDistributionAuthoringDefinition(DistributionInsulation:H5056PipeInsulationRatio.EqualDiameterPre2025,RiserInsulation:H5056PipeInsulationRatio.EqualDiameterPre2025,SourceId:"Explicit historical heating insulation comparison input")};
        }
        var request=new EawCalculationRequest(project,basis,Array.Empty<OpaqueSolarGainInput>(),
            EawPreBalanceTransfers.FromCurrentProjectContracts(project,null,null),Array.Empty<EawLightingSystemDefinition>(),
            new[]{definition},
            EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault) with
            { InternalGainTimeBasis = ref7District && project.RegulatoryContext.BuildingCategory==BuildingCategory.NonResidentialBuilding ? MonthlyTimeBasisPolicy.CalendarMonthHours : candidateMode == "default" || candidateMode.StartsWith("b4-",StringComparison.Ordinal) || candidateMode.StartsWith("b5-",StringComparison.Ordinal) || (candidateMode.StartsWith("b7d-",StringComparison.Ordinal) && !((candidateMode is "b7d-cross-pre2025-full-runtime" or "b7d-cross-pre2025-runtime") && preset==H5056HeatingDhwPreset.NwgDistrictHeating60_35)) ? At2025MonthlyTimeBasis.InternalGainsProduction : MonthlyTimeBasisPolicy.CalendarMonthHours })
        { UseOibReferenceBoilerCoefficientsInAllowableScenarios = scopedReference };
        var b12bFanHours=Environment.GetEnvironmentVariable("E5D5B12B_T54_FAN_HOURS");
        if(b12dIr || (b12bFanHours is not null && c.Table==54 && c.SemanticCase is "REAL_REFERENCE" or "REAL_SITE")) {
            var ventilation=project.VentilationDefinitions.Single();
            var def=new H5057RltDefinition(ventilation.Id,H5057SystemKind.AirRenewal,H5057ConditioningKind.None,"B12B conditional T54 fan diagnostic",
                MaximumVolumeFlowCubicMetresPerHour:129.024, SourceInputsClosed:true,
                SourceNote:"Conditional EFH ordinary mechanical ventilation only; night ventilation and daily runtime not source-admitted",
                SfpUsageClass:H5057SfpUsageClass.SingleFamilyOrDecentralizedMultiFamily,UseNormativeDefaultSfp:true,
                DailyRltHoursOverride:double.Parse(b12dIr?"24":b12bFanHours!,System.Globalization.CultureInfo.InvariantCulture)) {ResidentialMechanicalNightVentilation=false, DiagnosticEquipmentIndependentHeatingDays=b12dIr || Environment.GetEnvironmentVariable("E5D5B12C_FAN_PERIOD")=="hwb"};
            request=request with {RltDefinitions=new[]{def}};
        }
        if(ref7Reference)
        {
            var benchmark=c.Fixture switch {
                "B8110_6_2_EFH_V1" or "B8110_6_2_MFH_V1" or "B8110_6_2_NWG_V1"=>H5050AllowableHwbDiagnostic.DesignBenchmark.MajorRenovation,
                _=>H5050AllowableHwbDiagnostic.DesignBenchmark.TightenedNewBuilding};
            request=request with {ReferenceComparisonMethod=new H5050ReferenceComparisonMethod(benchmark,"Explicit fixture design benchmark; not inferred from expected HEB",H5050ReferenceComparisonMethod.NeedsClimateClasses(preset)?LoadComparisonClimate(root,ClimateBasis.Reference):null)};
        }
        else if(ref7Actual)
        {
            // Source-side declaration from the fixture, independent of the oracle. The site design
            // value -13.4 C is the tabulated project input, not a rounded climate coefficient fitted to HEB.
            var inputProfiles=new At2025UsageProfileService(new At2025ClimateDataRepository());
            var p=zone.ResolveUsageProfile(inputProfiles);
            var fans=project.VentilationDefinitions.Where(x=>x.Mode==VentilationMode.Mechanical).Select(x=>
                new H5057RltDefinition(x.Id,H5057SystemKind.AirRenewal,H5057ConditioningKind.None,"Fixture ordinary LE, comparison input",
                    SourceInputsClosed:true,SourceNote:"H5057 residential default SFP, heating-only LE comparison",
                    SfpUsageClass:project.RegulatoryContext.BuildingCategory==BuildingCategory.SingleFamilyHouse?H5057SfpUsageClass.SingleFamilyOrDecentralizedMultiFamily:H5057SfpUsageClass.CentralMultiFamily,
                    UseNormativeDefaultSfp:true,DailyRltHoursOverride:(H5056ActualReferenceMethod.IsInfrared(preset) || H5056ActualReferenceMethod.UsesIndependentBaseCalendar(preset))?24:p.DailyRltHours??p.DailyUsageHours, MaximumVolumeFlowCubicMetresPerHour:H5056ActualReferenceMethod.IsInfrared(preset)?129.024:null) {ResidentialMechanicalNightVentilation=false}).ToArray();
            var local=H5056ActualReferenceMethod.UsesLocalServiceCalendar(preset);
            var classes=H5056ActualReferenceMethod.IsElectricalHeatPump(preset)?LoadComparisonClimate(root,basis):null;
            var method=new H5056ActualReferenceMethod("H5056-2 fixture input; shared reference-compatible actual-system convention",basis==ClimateBasis.Site && !H5056ActualReferenceMethod.IsInfrared(preset)?-13.40:null,classes);
            if(H5056ActualReferenceMethod.IsElectricalHeatPump(preset)) {
                var gw=preset==H5056HeatingDhwPreset.EfhGroundwaterHeatPump;
                var eq=ref7dRatingProbe?new H5056LocalHeatPumpEquipment("Synthetic alternative ratings; not an oracle fixture",gw?16:10,gw?0:250,gw?0:450,gw?0:12,.06):new H5056LocalHeatPumpEquipment("Declared Table45/47 comparison ratings and ventilation input",gw?12:8,gw?0:200,gw?0:384,gw?0:8,192*2.6*.8*.28*1500/3600/1000);
                definition=definition with {Overrides=new H5056SystemOverrides(NominalHeatingPowerKilowatts:eq.NominalHeatPumpKilowatts)};
                if(!gw)definition=definition with {DhwTopology=definition.DhwTopology! with {LossInput=definition.DhwTopology!.LossInput with {StorageVolumeLitres=eq.DhwStorageLitres}},HeatingStorageAuthoring=definition.HeatingStorageAuthoring! with {ExplicitVolumeLitres=eq.HeatingBufferLitres}};
                method=method with {LocalHeatPumpEquipment=eq};
                request=request with {HeatingDhwDefinitions=new[]{definition}};
            }
            request=request with {ActualReferenceMethod=method,RltDefinitions=local?Array.Empty<H5057RltDefinition>():fans};
        }
#if REF7E_GH_TEST
        // Production-only replay: source-side fixture materialization is shared, but
        // the historical diagnostic solver is NOT executed and cannot gate Calculate.
        if(ref7Actual && Environment.GetCommandLineArgs().Contains("--ref10a-production",StringComparer.Ordinal))
        {
            if(ref7Reference)return Ref10aProductionProbe.Allowable(c.Table);
            var benchmark=c.Fixture switch {
                "B8110_6_2_EFH_V1" or "B8110_6_2_MFH_V1" or "B8110_6_2_NWG_V1"=>H5050AllowableHwbDiagnostic.DesignBenchmark.MajorRenovation,
                _=>H5050AllowableHwbDiagnostic.DesignBenchmark.TightenedNewBuilding};
            var hp=H5056ActualReferenceMethod.IsElectricalHeatPump(preset);
            return Ref10aProductionProbe.Actual(request,c.Id,c.Table,benchmark,hp||H5050ReferenceComparisonMethod.NeedsClimateClasses(preset)?LoadComparisonClimate(root,ClimateBasis.Reference):null,hp?LoadComparisonClimate(root,ClimateBasis.Site):null);
        }
#endif
        if(ref7Actual){var settings=EawReferenceCompatibleSettings.FromRequest(request);request=settings.ApplyTo(request with {ActualReferenceMethod=null,ReferenceComparisonMethod=null});}
        var run=new At2025EawCalculationOrchestrator().Calculate(request);
#if REF7E_GH_TEST
        if(ref7Actual && Environment.GetCommandLineArgs().Contains("--ref9c-production",StringComparer.Ordinal))
        {
            if(!ref7Reference && run.GetReferenceCompatibleResult() is not null)
            {
                var benchmark=c.Fixture switch {
                    "B8110_6_2_EFH_V1" or "B8110_6_2_MFH_V1" or "B8110_6_2_NWG_V1"=>H5050AllowableHwbDiagnostic.DesignBenchmark.MajorRenovation,
                    _=>H5050AllowableHwbDiagnostic.DesignBenchmark.TightenedNewBuilding};
                var hp=H5056ActualReferenceMethod.IsElectricalHeatPump(preset);
                Ref9cProductionProbe.Check(request,c.Id,c.Table,benchmark,hp||H5050ReferenceComparisonMethod.NeedsClimateClasses(preset)?LoadComparisonClimate(root,ClimateBasis.Reference):null,hp?LoadComparisonClimate(root,ClimateBasis.Site):null);
            }
        }
        else if(ref7Actual)Ref7eGhProbe.Check(request,run,c.Id);
#endif
        if(ref7Reference)
        {
            var result=run.ReferenceComparison; var compatible=run.GetReferenceCompatibleResult(); var rc=run.Diagnostics.Select(x=>x.Code).Distinct().ToArray();
            if(result is null || compatible?.State!=EawReferenceCompatibleState.Allowable) return new ExecutionResult(false,"REF7B_REFERENCE_BLOCKED",null,rc,new[]{run.Exception?.ToString()??string.Join(";",run.Diagnostics.Select(d=>d.Message))});
            var vv=compatible.MonthlyHebKilowattHours.ToArray();
            return new ExecutionResult(true,"EXECUTED_REFERENCE_COMPATIBLE_ALLOWABLE",vv.Sum()/zone.ConditionedGrossFloorAreaSquareMetres,rc,new[]{"REF7B_REFERENCE_COMPARISON_SOURCE_OPEN"},null,vv,MaximumTrace:result);
        }
        if(ref7Actual)
        {
            var result=run.H5056HeatingDhw?.Zones.SingleOrDefault();
            var compatible=run.GetReferenceCompatibleResult();
            var rc=run.Diagnostics.Select(x=>x.Code).Distinct().ToArray();
            if(result is null || compatible?.State!=EawReferenceCompatibleState.Actual)
                return new ExecutionResult(false,"REF7_ACTUAL_COMPARISON_BLOCKED",null,rc,new[]{run.Exception?.ToString()??string.Join(";",run.Diagnostics.Select(d=>d.Message))});
            var vv=compatible.MonthlyHebKilowattHours.ToArray();
            if(ref8aDistrictEvidence)
            {
                // Reuse the national carrier factory and its component-level provenance checks;
                // the comparison H5056 output is deliberately never admitted to production.
                var dg=new List<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>();
                var ledger=H5050EnergyFlowFactory.Build(run.EffectiveProject,run.H5056HeatingDhw,null,null,Enumerable.Repeat(1d,12).ToArray(),dg);
                var serviceLedger=ledger with {Flows=ledger.Flows.Where(f=>f.Use is H5050EnergyUse.SpaceHeating or H5050EnergyUse.DomesticHotWater or H5050EnergyUse.HeatingAuxiliary or H5050EnergyUse.Ventilation).ToArray()};
                var rows=H5050DistrictHeatingServiceReport.Build(serviceLedger);
                var profiles=new At2025UsageProfileService(new At2025ClimateDataRepository());
                var household=new H5050HouseholdElectricityCalculator().Calculate(run.EffectiveProject,profiles);
                var balance=rows.Select(r=>new {r.Name,Carrier=r.Carrier.ToString(),Energy=r.Energy.ToArray(),PEB=r.Converted.PrimaryTotal.ToArray(),PEBnr=r.Converted.PrimaryNonRenewable.ToArray(),PEBr=r.Converted.PrimaryRenewable.ToArray(),CO2=r.Converted.CarbonDioxideEquivalentKilograms.ToArray()}).ToArray();
                for(int m=0;m<12;m++) if(Math.Abs(balance.Sum(r=>r.Energy[m])-vv[m])>1e-6) throw new InvalidOperationException("REF8A H5056/H5050 service transfer mismatch");
                if(dg.Any(d=>d.Severity==IVANCALC.Eaw.Core.Diagnostics.DiagnosticSeverity.Error)) throw new InvalidOperationException("REF8A ledger error: "+string.Join(";",dg.Select(d=>d.Message)));
                Console.WriteLine("REF8A_DISTRICT_RECEIPT,"+JsonSerializer.Serialize(new {c.Id,c.Table,Area=zone.ConditionedGrossFloorAreaSquareMetres,StatutoryAdmission=false,Service=balance,Household=household.ToArray(),HEB=vv,Dhw=result.DhwLosses,HeatingDistribution=result.HeatingDistribution,Pre=run.H5056DhwPreBalance,Period=result.HeatingPeriod,Final=result.FinalBalance,Generation=result.HeatingGeneration,Auxiliary=result.AuxiliaryEnergy,Fan=run.H5057Rlt?.FanFinalEnergyHeating.ToArray(),Native=serviceLedger.Flows.SelectMany(f=>f.NativeAuxiliaryComponents).Select(x=>new{x.SourceComponentPath,x.Owner,Energy=x.MonthlyKilowattHours.ToArray()}),Readiness=result.Readiness},JsonOptions()));
            }
            return new ExecutionResult(true,"EXECUTED_REFERENCE_COMPATIBLE_ACTUAL",vv.Sum()/zone.ConditionedGrossFloorAreaSquareMetres,rc,result.Readiness.OpenFindings.ToArray(),result.AnnualHeatingTechnologyEnergyDemandKilowattHours/zone.ConditionedGrossFloorAreaSquareMetres,vv,
                ServiceTrace:new {Profile=result.ExecutionProfileId,StatutoryAdmission=false,ClimateClassSource=request.ActualReferenceMethod?.ClimateClasses?.SourceId,LocalHeatPumpEquipment=request.ActualReferenceMethod?.LocalHeatPumpEquipment,LocalHeatPumpMonths=result.HourlyDiagnosticMonths,Definition=definition,Pre=run.H5056DhwPreBalance,Periods=result.HeatingPeriod,Generation=result.HeatingGeneration,Auxiliary=result.AuxiliaryEnergy,FinalBalance=result.FinalBalance,Rlt=run.H5057Rlt,HEB=vv});
        }
        if(c.Table==59 && Environment.GetEnvironmentVariable("REF5Z_THERMAL_PROBE") is { } zMode) {
            var periods=run.H5056HeatingPeriods ?? throw new InvalidOperationException("REF5Z no periods");
            if(zMode=="full-month") periods=periods with {Zones=periods.Zones.Select(z=>z with {Months=Ref6iServiceOperators.FullActiveMonthDiagnostic(z.Months,"REF5Z alternative full active month, nonadmitted")}).ToArray()};
            var climate=run.Climate!;
            if(basis==ClimateBasis.Site) climate=new ClimateResult(climate.Basis,climate.MonthlyOutdoorTemperatureCelsius,climate.MonthlyHorizontalGlobalIrradiationKWhPerSquareMetre,climate.MonthlyDailyTemperatureAmplitudeKelvin,climate.MonthlyTemperatureAmplitudeKelvin,-13.40,climate.NormalSummerOutdoorTemperatureCelsius,climate.ClimateRegionCode,climate.Location,climate.SurfaceIrradiation,climate.Provenance);
            var profiles=new At2025UsageProfileService(new At2025ClimateDataRepository());
            var z=new H5056HeatingDhwCalculator().CompleteSystemCalculation(run.EffectiveProject,new[]{definition},run.H5056DhwPreBalance!,run.MonthlyDemand!,climate,profiles,periods,run.Transmission,run.Ventilation,executionContext:new H5056ExecutionContext(H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance,true,"REF5Z thermal scaffold only")).Zones.Single();
            var household=new H5050HouseholdElectricityCalculator().Calculate(run.EffectiveProject,profiles);
            var l=z.Ledger; var zBalances=z.FinalBalance!.ServiceBalanceMonths!;
            return new ExecutionResult(true,"THERMAL_PROJECTION_ONLY",null,run.Diagnostics.Select(x=>x.Code).Distinct().ToArray(),z.Readiness.OpenFindings.ToArray(),ServiceTrace:new {Mode=zMode,StatutoryAdmission=false,Area=expectedBgf,Scaffold=preset.ToString(),Household=household.ToArray(),Months=Enumerable.Range(0,12).Select(i=>new {Month=i+1,Balance=zBalances[i],Circuit=z.HeatingDistribution!.Months[i],Period=periods.Zones.Single().Months[i],HeatingEmission=l.HeatingEmissionLosses[i],HeatingDistribution=l.HeatingDistributionLosses[i],HeatingStorage=l.HeatingStorageLosses[i],DhwEmission=l.DhwEmissionLosses[i],DhwDistribution=l.DhwDistributionLosses[i],DhwStorage=l.DhwStorageLosses[i],UsefulDhw=z.UsefulDhwHeatDemandKilowattHours[i],ScaffoldAuxHeating=l.AuxiliaryEnergyHeating[i],ScaffoldAuxDhw=l.AuxiliaryEnergyDhw[i]}).ToArray()});
        }

        H5056HeatingPeriodResult Ref5uCalendar(H5056HeatingPeriodResult input) => input with {Zones=input.Zones.Select(z=>z with {Months=z.Months.Select(m=>{
            var loss=m.HeatTransferHeatingKilowattHours; var gain=m.BaseHeatGainsHeatingKilowattHours;
            var active=loss>0 && gain/loss<=2;
            return m with {HeatingDays=active?m.CalendarDays:0,HeatingFraction=active?1d:0d,HeatingFractionBranch="REF5U base calendar hypothesis"};
        }).ToArray()}).ToArray()};
        ClimateResult Ref5uClimate(ClimateResult x) => c.SemanticCase=="REAL_SITE" ? new ClimateResult(x.Basis,x.MonthlyOutdoorTemperatureCelsius,x.MonthlyHorizontalGlobalIrradiationKWhPerSquareMetre,x.MonthlyDailyTemperatureAmplitudeKelvin,x.MonthlyTemperatureAmplitudeKelvin,-13.40,x.NormalSummerOutdoorTemperatureCelsius,x.ClimateRegionCode,x.Location,x.SurfaceIrradiation,x.Provenance) : x;
        var b12f=Environment.GetEnvironmentVariable("E5D5B12F_MODE")??"off";
        if(b12f!="off") {
            if(run.H5056DhwPreBalance is null || run.MonthlyDemand is null || run.Climate is null || run.H5056HeatingPeriods is null)
                throw new InvalidOperationException("B12F upstream state unavailable: "+run.Exception+"; "+string.Join(";",run.Diagnostics.Select(x=>x.Message)));
            var periods=run.H5056HeatingPeriods;
            if(b12f=="full") periods=periods with {Zones=periods.Zones.Select(z=>z with {Months=Ref6iServiceOperators.FullActiveMonthDiagnostic(z.Months,"B12F full-month hypothesis"),MappingState="B12F_DIAGNOSTIC_ONLY",SourceNote="Not source-admitted"}).ToArray()};
            var profiles=new At2025UsageProfileService(new At2025ClimateDataRepository());
            // B12X: independently evaluate H5050 §7.2.4 without DHW system gains.
            // No published target enters the calendar-day selection. Preserve Eq.61–63 fH.
            double BaseQh(H5056HeatingPeriodMonthResult m)
            {
                var loss=m.HeatTransferHeatingKilowattHours; var gain=m.BaseHeatGainsHeatingKilowattHours;
                if(loss<=0) return 0; if(gain<=0) return loss;
                var gamma=gain/loss; if(gamma>2) return 0;
                return Math.Max(0,loss-gain*H5056NormativeEquationKernel.Eq17To18UtilizationFactor(gamma,m.NumericalParameterHeating!.Value));
            }
            H5056HeatingPeriodResult SelectBaseDays(H5056HeatingPeriodResult input) => input with {Zones=input.Zones.Select(z=>z with {
                Months=z.Months.Select(m=>m with {HeatingDays=BaseQh(m)>1e-12?m.CalendarDays:0, CrossStandardHeatingMonthContradiction=(BaseQh(m)>1e-12)!=(m.HeatingFraction>1e-12),UsefulHeatingProxyPositive=BaseQh(m)>1e-12,UsefulHeatingDemandForMonthStateKilowattHours=BaseQh(m),UsefulHeatingDemandBranch="B12X Eq18–27 equipment-independent diagnostic"}).ToArray(),MappingState="B12X_DIAGNOSTIC_ONLY",SourceNote="Independent H5050 building calendar candidate; Eq61–63 unchanged"}).ToArray()};
            if(b12f.StartsWith("x-base-days") || ref5s) periods=SelectBaseDays(periods);
            if(ref5sMode is "ref5s-local" or "ref5s-shared") periods=periods with {Zones=periods.Zones.Select(z=>z with {Months=Ref6iServiceOperators.FullActiveMonthDiagnostic(z.Months,"REF5S full-month hypothesis")}).ToArray()};
            var context=new H5056ExecutionContext(H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance,true,"B12F actual equipment diagnostic") {HourlyDiagnosticSolar=localValidationBufferTopology&&c.Table==50&&Environment.GetEnvironmentVariable("REF5W_SOLAR")=="1",DiagnosticSolarZeroDemandShutdown=c.Table==50,DiagnosticSharedRating=ref5sMode=="ref5s-shared",DiagnosticTertiaryOnly=ref5t && Environment.GetEnvironmentVariable("REF6Q_DISTRICT_BOUNDARY")!="both",DiagnosticContinuousTwoPipe=ref5tNetwork,DiagnosticGasAbsorptionDirectInput=(ref5s && c.Table is 32 or 38) || b12f=="direct" || (b12f.StartsWith("gas-fan-") && b12f.EndsWith("-direct")),DiagnosticGasAbsorptionNetExpenditure=b12f is "gas-fan-net" or "gas-fan-hpstore-net",DiagnosticTertiaryAuxiliaryPolicy=ref5s && c.Table is 25 or 30 or 36 ? H5056B12GAuxiliaryPolicy.LocalStorageOnly : b12f switch {"z-central-store-rating"=>H5056B12GAuxiliaryPolicy.CentralStorageWholeAreaRating,"z-central-hx-rating"=>H5056B12GAuxiliaryPolicy.CentralExchangerWholeAreaRating,"z-central-both-rating"=>H5056B12GAuxiliaryPolicy.CentralBothChargingWholeAreaRating,"y-runtime-retain" or "y-runtime-gross-retain"=>H5056B12GAuxiliaryPolicy.LocalRetainBothChargingPumps,"local-store" or "y-runtime-local-store"=>H5056B12GAuxiliaryPolicy.LocalStorageOnly,"central-store"=>H5056B12GAuxiliaryPolicy.CentralStorageOnly,"central-exchanger"=>H5056B12GAuxiliaryPolicy.CentralExchangerOnly,"central-all"=>H5056B12GAuxiliaryPolicy.CentralExchangerAndCirculation,"central-circ-retain"=>H5056B12GAuxiliaryPolicy.CentralCirculationRetainBothChargingPumps,"central-hx-retain"=>H5056B12GAuxiliaryPolicy.CentralExchangerRetainStorage,"central-both-retain"=>H5056B12GAuxiliaryPolicy.CentralCirculationAndExchangerRetainStorage,"shared-runtime" or "gross-runtime" or "gross-runtime-feedback" or "fan-runtime"=>H5056B12GAuxiliaryPolicy.CentralExchangerOnly,_=>H5056B12GAuxiliaryPolicy.Inherited},DiagnosticSolarAllocationBoundary=b12f.StartsWith("solar-"),DiagnosticSolarAllocationCap=b12f is "solar-cap" or "solar-split-cap",DiagnosticSolarAuxiliaryServiceSplit=b12f is "solar-split" or "solar-split-cap" or "solar-shared-boiler",DiagnosticSolarSharedBoilerAuxiliary=b12f=="solar-shared-boiler",DiagnosticTertiarySharedHydronicRuntime=b12f is "shared-runtime" or "gross-runtime" or "gross-runtime-feedback" or "fan-runtime" or "y-runtime-retain" or "y-runtime-local-store" or "y-runtime-gross-retain",DiagnosticTwoPipeGrossRuntimeDemand=b12f is "gross-runtime" or "gross-runtime-feedback" or "y-runtime-gross-retain",DiagnosticSharedNetworkGeometry=(ref5s && c.Table is 25 or 30 or 36 && !(ref5sMode=="ref5s-shared" && c.Table==25)) || b12f is "shared-geometry" or "shared-geometry-annex-c" or "shared-geometry-feedback" or "separate-shared-mains" or "separate-shared-feedback",DiagnosticAnnexCServiceTemperature=b12f is "annex-c-temp" or "shared-geometry-annex-c",DiagnosticTwoPipeBaseQh=(ref5s && c.Table is 30 or 36) || b12f is "base-qh-runtime" or "base-qh-feedback"};
            if(b12f.StartsWith("gas-fan-rated-") || (ref5s && c.Table is 32 or 38)) {
                if(definition.Preset!=H5056HeatingDhwPreset.MfhGasHeatPump) throw new InvalidOperationException("B13A gas rating scope");
                definition=definition with {Overrides=(definition.Overrides??new H5056SystemOverrides()) with {NominalHeatingPowerKilowatts=220}};
            }
            var solver = new H5056HeatingDhwCalculator();
            // H5056-2:2025 fixture specifies Schladming NAT -13.40 C; monthly climate is not overridden.
            var ref5sClimate = run.Climate;
            if(ref5sMode=="ref5s-shared" && Environment.GetEnvironmentVariable("REF5S_FIXTURE_NAT")=="1" && c.SemanticCase=="REAL_SITE")
                ref5sClimate=new ClimateResult(run.Climate.Basis,run.Climate.MonthlyOutdoorTemperatureCelsius,run.Climate.MonthlyHorizontalGlobalIrradiationKWhPerSquareMetre,run.Climate.MonthlyDailyTemperatureAmplitudeKelvin,run.Climate.MonthlyTemperatureAmplitudeKelvin,-13.40,run.Climate.NormalSummerOutdoorTemperatureCelsius,run.Climate.ClimateRegionCode,run.Climate.Location,run.Climate.SurfaceIrradiation,run.Climate.Provenance);
            if(localValidationBufferTopology) { periods=Ref5uCalendar(periods); ref5sClimate=Ref5uClimate(ref5sClimate); }
            if(context.HourlyDiagnosticSolar && Environment.GetEnvironmentVariable("REF5X_SOLAR")=="1") {
                var rd=H5050IndependentHeatingMonthDiagnostic.Calculate(run,profiles).Zones.Single();
                context=context with {SolarFanOperatingDays=rd.CalendarHeatingDays};
            }
            var result=solver.CompleteSystemCalculation(project,new[]{definition},run.H5056DhwPreBalance,run.MonthlyDemand,ref5sClimate,profiles,periods,run.Transmission,run.Ventilation,executionContext:context);
            if (ref5tNetwork && ref5tStage=="calendar") {
                // H5050 service-gain threshold candidate, distinct from equipment-independent base and fan calendar.
                var recovery=result.Zones.Single().RecoverableDhwLossesKilowattHours;
                periods=periods with {Zones=periods.Zones.Select(z=>z with {Months=z.Months.Select((m,i)=>{
                    var loss=m.HeatTransferHeatingKilowattHours; var gain=m.BaseHeatGainsHeatingKilowattHours+recovery[i];
                    var active=loss>0 && gain/loss<=2;
                    return m with {HeatingDays=active?m.CalendarDays:0,HeatingFraction=active?1d:0d,HeatingFractionBranch="REF5T service-recovery threshold candidate"};
                }).ToArray()}).ToArray()};
                result=solver.CompleteSystemCalculation(project,new[]{definition},run.H5056DhwPreBalance,run.MonthlyDemand,ref5sClimate,profiles,periods,run.Transmission,run.Ventilation,executionContext:context);
            }
            var feedback = new List<object>();
            var ref6o = ref5tNetwork && ref5tStage=="calendar" ? Ref6oRecoveryAudit.Mode : null;
            var frozenPeriods=periods;
            if (ref6o is not null || b12f is "gross-runtime-feedback" or "recovery-feedback" or "shared-geometry-feedback" or "base-qh-feedback" or "separate-shared-feedback" or "x-base-days-feedback" or "x-fan-reference-feedback")
            {
                // Diagnostic fixed point: replace the preliminary gain, rebuild B8110 demand
                // and H5056 periods, then reevaluate the thermal network. No oracle input.
                var originalPre=run.H5056DhwPreBalance; var previous=originalPre.Zones.Single().RecoverableDhwLossesKilowattHours;
                var policies=run.Request.Policies;
                var effective=run.EffectiveProject;
                var oldTransfer=effective.ExternalBalanceTransfers.ZoneTransfers.SingleOrDefault(x=>x.ZoneId==zone.Id);
                const double tol=1e-6; bool converged=false;
                for(int iteration=0;iteration<60;iteration++)
                {
                    var current=(result.Zones.SingleOrDefault()??throw new InvalidOperationException("Recovery feedback result missing: "+string.Join(";",result.Diagnostics.Select(d=>d.Code+":"+d.Message)))).RecoverableDhwLossesKilowattHours;
                    var delta=Enumerable.Range(0,12).Max(i=>Math.Abs(current[i]-previous[i]));
                    feedback.Add(new {Iteration=iteration,MaxGainDelta=delta,InputRecovery=previous.ToArray(),OutputRecovery=current.ToArray(),HEB=result.Zones.Single().HeatingEnergyDemandKilowattHours.ToArray(), UsefulHeating=result.Zones.Single().UsefulSpaceHeatingDemandKilowattHours.ToArray(), HeatingDays=periods.Zones.Single().Months.Select(m=>m.HeatingDays).ToArray()});
                    if(delta<=tol){converged=true;break;}
                    var pre=originalPre with {Zones=new[]{originalPre.Zones.Single() with {RecoverableDhwLossesKilowattHours=current}}};
                    var candidate=effective with {ExternalBalanceTransfers=new ExternalBalanceTransfers(new[]{new ZoneExternalBalanceTransfer(zone.Id,current,oldTransfer?.LightingHeatGains??MonthlyValues<EnergyKWh>.Zero,"B12W recovery feedback diagnostic")})};
                    var prepared=run.Prepared! with {Project=candidate};
                    var internalGains=new B8110InternalHeatGainCalculator(profiles).Calculate(prepared,null,new InternalHeatGainCalculationOptions(policies.LightingRoomLoadFactorPolicy,true,true,policies.InternalGainTimeBasis)).Result ?? throw new InvalidOperationException("B12W internal gains unavailable");
                    if (Enumerable.Range(0,12).Any(i=>Math.Abs(internalGains.Zones.Single().RecoverableDomesticHotWaterGains[i]-current[i])>1e-8)) throw new InvalidOperationException("B12W replacement gain not materialized");
                    var gains=new B8110TotalHeatGainCalculator(profiles).Calculate(prepared,run.Climate,run.Transmission!,internalGains,run.SolarGains!,new TotalHeatGainCalculationOptions(policies.ReversedFlowGainPolicy,policies.InternalGainBasis,true)).Result ?? throw new InvalidOperationException("B12W gains unavailable");
                    var demand=new B8110MonthlyDemandCalculator().Calculate(prepared,run.HeatTransfer!,gains,run.ThermalStorage!,new MonthlyDemandCalculationOptions(policies.CoolingBalancePolicy,policies.ZeroGainRatioPolicy,true,1e-12)).Result ?? throw new InvalidOperationException("B12W demand unavailable");
                    if (Enumerable.Range(0,12).Any(i=>Math.Abs(demand.Zones.Single().HeatGainsHeating[i]-run.MonthlyDemand.Zones.Single().HeatGainsHeating[i]-current[i]+originalPre.Zones.Single().RecoverableDhwLossesKilowattHours[i])>1e-6)) throw new InvalidOperationException("B12W non-DHW gain changed or transfer not applied");
                    var newPeriods=new H5056HeatingPeriodCalculator().Calculate(candidate,pre,demand,run.Climate);
                    if(b12f.StartsWith("x-base-days")) newPeriods=SelectBaseDays(newPeriods);
                    if(ref6o is not null) {
                        newPeriods=newPeriods with {Zones=newPeriods.Zones.Select(z=>z with {Months=z.Months.Select((m,i)=> {
                            var old=frozenPeriods.Zones.Single().Months[i];
                            var active=Ref6oRecoveryAudit.Active(m.HeatTransferHeatingKilowattHours,m.BaseHeatGainsHeatingKilowattHours,current[i]);
                            var days=ref6o=="frozen"?old.HeatingDays:active?m.CalendarDays:0;
                            var fraction=ref6o=="frozen"?old.HeatingFraction:active?1d:0d;
                            return m with {HeatingDays=days,HeatingFraction=fraction,HeatingFractionBranch="REF6O "+ref6o+" non-admitted recovery feedback"};
                        }).ToArray(),HeatingDaysSourceClosed=false,HeatingFractionSourceClosed=false,MappingState="REF6O_DIAGNOSTIC_ONLY"}).ToArray()};
                        periods=newPeriods;
                    }
                    result=solver.CompleteSystemCalculation(candidate,new[]{definition},pre,demand,ref6o is not null?ref5sClimate:run.Climate,profiles,newPeriods,run.Transmission,run.Ventilation,executionContext:context);
                    previous=current;
                }
                if(!converged) throw new InvalidOperationException("B12W recovery iteration failed to converge in 60 iterations");
            }
            var z=result.Zones.SingleOrDefault()??throw new InvalidOperationException("B12F: "+string.Join(";",result.Diagnostics.Select(x=>x.Message)));
            object? b12gFanReceipt=null;
            object? b12gSolarReceipt=b12f.StartsWith("solar-") ? new {Horizontal=run.Climate.MonthlyHorizontalGlobalIrradiationKWhPerSquareMetre.ToArray(), South45=Enumerable.Range(0,12).Select(i=>H5056RenewableSpecialRoutes.South45Irradiation(run.Climate,i)).ToArray()} : null;
            if(b12f=="fan-runtime" || (b12f.StartsWith("gas-fan-") && !b12f.StartsWith("gas-fan-reference-") && c.Table==38))
            {
                var v=run.Ventilation!.Zones.Single(); var pr=zone.ResolveUsageProfile(profiles); var def=project.VentilationDefinitions.Single();
                if(def.Mode!=VentilationMode.Mechanical || v.MechanicallyVentilatedVolumeCubicMetres<=0 || z.Ledger.VentilationFanAuxiliaryElectricity.AnnualSum!=0)
                    throw new InvalidOperationException("B12G invalid residential fan owner");
                var sp=H5057NormativeDefaults.DefaultSpecificFanPower(H5057SfpUsageClass.CentralMultiFamily,false,false)!.Value;
                var ep=H5057NormativeDefaults.DefaultSpecificFanPower(H5057SfpUsageClass.CentralMultiFamily,false,true)!.Value;
                var flow=v.MechanicallyVentilatedVolumeCubicMetres*pr.HygienicAirChangePerHour;
                var power=H5057EquationKernel.Eq36To37FanPowerKilowatts(flow,sp)+H5057EquationKernel.Eq36To37FanPowerKilowatts(flow,ep);
                var days=periods.Zones.Single().Months.Select(m=>(double)m.CalendarDays).ToArray();
                var hd=periods.Zones.Single().Months.Select(m=>m.HeatingDays!.Value).ToArray();
                var ud=pr.MonthlyUsageDays.ToArray();var hours=pr.DailyRltHours??pr.DailyUsageHours;
                var pm=days.Select((d,i)=>new H5057OperatingPeriodMonthResult(d,ud[i],hd[i],hd[i],d-hd[i],H5057EquationKernel.Eq3UsageDaysHeating(ud[i],hd[i],d),H5057EquationKernel.Eq4UsageDaysCooling(ud[i],hd[i],d))).ToArray();
                var fan=new MonthlyValues<EnergyKWh>(pm.Select(x=>H5056NormativeEquationKernel.Eq244AirHeatingDistributionAuxiliary(power*hours*x.UsageDaysHeating!.Value)));
                var zero=MonthlyValues<EnergyKWh>.Zero;
                var rltDef=new H5057RltDefinition(def.Id,H5057SystemKind.AirRenewal,H5057ConditioningKind.None,"B12G conditional central residential fan",SourceInputsClosed:true);
                var ach=new MonthlyValues<AirChangeRatePerHour>(Enumerable.Repeat(pr.HygienicAirChangePerHour,12));
                var rz=new H5057ZoneResult(zone.Id,def.Id,H5057SystemKind.AirRenewal,H5057ConditioningKind.None,ach,ach,fan,zero,zero,zero,zero,zero,true,"B12G heating-only fan diagnostic");
                var rlt=new H5057RltResult(new[]{rz},Array.Empty<IVANCALC.Eaw.Core.Calculation.Ventilation.NonResidentialRltAirChangeTransfer>(),Array.Empty<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>(),false,false) { OperatingPeriods=new[]{new H5057ZoneOperatingPeriodResult(zone.Id,pm,true,"B12G_DIAGNOSTIC","conditional Eq59 heating days")} };
                result=H5056RltCoupling.Apply(result,rlt,new[]{rltDef}); z=result.Zones.Single();
                b12gFanReceipt=new {Flow=flow,SupplySFP=sp,ExtractSFP=ep,Power=power,DailyHours=hours,CalendarDays=days,HeatingDays=hd,UsageDays=ud,Fan=fan.ToArray(),SourceAdmission=false};
            }
            object? b12xFan=null;
            if (b12f.StartsWith("x-fan-") || (ref5s && c.Table is 36 or 38) || (b12f.StartsWith("gas-fan-reference-") && c.Table==38))
            {
                if(c.Table is not (36 or 38) || z.Ledger.VentilationFanAuxiliaryElectricity.AnnualSum!=0) throw new InvalidOperationException("B12X fan ownership guard");
                var vd=project.VentilationDefinitions.Single(); if(vd.Mode!=VentilationMode.Mechanical) throw new InvalidOperationException("B12X requires mechanical ventilation");
                var pr=zone.ResolveUsageProfile(profiles);
                var rd=H5050IndependentHeatingMonthDiagnostic.Calculate(run,profiles).Zones.Single();
                var hd=b12f=="x-fan-actual"?z.HeatingPeriod!.Months.Select(m=>m.HeatingDays!.Value).ToArray():rd.CalendarHeatingDays;
                if(ref5tNetwork && ref5tStage=="calendar") {
                    var rec=z.RecoverableDhwLossesKilowattHours;
                    hd=Enumerable.Range(0,12).Select(i=>rd.HeatTransferKWh[i]>0 && (rd.GainsKWh[i]+rec[i])/rd.HeatTransferKWh[i]<=2 ? (double)DateTime.DaysInMonth(2025,i+1):0d).ToArray();
                }
                var cal=Enumerable.Range(1,12).Select(m=>(double)DateTime.DaysInMonth(2025,m)).ToArray();
                var usage=pr.MonthlyUsageDays.ToArray();
                // The fixture omits explicit fan hours and mechanical night operation. 24 h and no night are conditional.
                var def=new H5057RltDefinition(vd.Id,H5057SystemKind.AirRenewal,H5057ConditioningKind.None,"B12X conditional central LE",SourceInputsClosed:true,SfpUsageClass:H5057SfpUsageClass.CentralMultiFamily,UseNormativeDefaultSfp:true,DailyRltHoursOverride:24) {ResidentialMechanicalNightVentilation=false};
                var rlt=new H5057RltCalculator();
                var sched=new H5057OperatingPeriodSchedule(zone.Id,cal,usage,hd,true,"B12X conditional season only");
                var post=rlt.CompletePostBalance(project,new[]{def},rlt.CalculatePreBalance(project,new[]{def},profiles),run.MonthlyDemand!,run.Climate!,profiles,new[]{sched});
                var rz=post.Zones.Single(); if(rz.ResidentialHeatingFanSourceClosed!=true) throw new InvalidOperationException("B12X fan calculation held: "+string.Join(";",post.Diagnostics.Select(d=>d.Message)));
                var old=z.HeatingEnergyDemandKilowattHours; result=H5056RltCoupling.Apply(result,post,new[]{def}); z=result.Zones.Single();
                for(int m=0;m<12;m++) if(Math.Abs(z.HeatingEnergyDemandKilowattHours[m]-old[m]-rz.FanFinalEnergyHeating[m])>1e-7) throw new InvalidOperationException("B12X fan double count");
                b12xFan=new {Reference=rd,Calendar=cal,Usage=usage,Days=hd,DailyHours=24,ProfileHours=pr.DailyRltHours,Volume=rz.EffectiveAirVolumeCubicMetres,Ach=pr.HygienicAirChangePerHour,SupplySfp=1250,ExtractSfp=1250,Fan=rz.FanFinalEnergyHeating.ToArray(),Before=old.ToArray(),SourceAdmission=false};
            }
            if(z.CompleteHeatingEnergyDemandCalculated || z.ValidationCaseNumericallyAccepted) throw new InvalidOperationException("B12F admission violation");
            var areaF=project.UseZones.Sum(x=>x.ConditionedGrossFloorAreaSquareMetres);
            var dg=new List<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>();
            var ledger=H5050EnergyFlowFactory.Build(project,result,null,null,Enumerable.Repeat(1d,12).ToArray(),dg);
            var flows=ledger.Flows.Where(x=>x.Use is H5050EnergyUse.SpaceHeating or H5050EnergyUse.DomesticHotWater or H5050EnergyUse.HeatingAuxiliary or H5050EnergyUse.Ventilation).Select(x=>new {Use=x.Use.ToString(),Carrier=x.Carrier.ToString(),Energy=x.EnergyKilowattHours.ToArray()}).ToArray();
            var monthly=z.HeatingEnergyDemandKilowattHours.ToArray();
            object? b12z=null;
            if(c.Table is 25 or 30 or 36 || (c.Table is 32 or 38 && b12f.StartsWith("gas-fan-")))
            {
                var isolatedLedger=ledger with {Flows=ledger.Flows.Where(x=>x.Use is H5050EnergyUse.SpaceHeating or H5050EnergyUse.DomesticHotWater or H5050EnergyUse.HeatingAuxiliary or H5050EnergyUse.Ventilation).ToArray()};
                var districtService=c.Table is 32 or 38 ? H5050DistrictHeatingServiceReport.BuildGas(isolatedLedger) : H5050DistrictHeatingServiceReport.Build(isolatedLedger);
                var scenario=new H5050ScenarioCalculator().Calculate(new H5050ScenarioInput(c.SemanticCase=="REAL_SITE"?H5050ScenarioKind.RealSiteClimate:H5050ScenarioKind.RealReferenceClimate,isolatedLedger,z.HeatingEnergyDemandKilowattHours,MonthlyValues<EnergyKWh>.Zero,MonthlyValues<EnergyKWh>.Zero,MonthlyValues<EnergyKWh>.Zero,areaF,false,"B12Z isolated heating technology only; no household or certification"));
                if(scenario.IsComplete) throw new InvalidOperationException("B12Z admission leak");
                for(int m=0;m<12;m++)
                {
                    if(Math.Abs(districtService[1].Energy[m]-z.Ledger.AuxiliaryEnergyDhw[m])>1e-6 || Math.Abs(districtService[3].Energy[m]-z.Ledger.AuxiliaryEnergyHeating[m])>1e-6 || Math.Abs(districtService.Sum(r=>r.Energy[m])-monthly[m])>1e-6 || Math.Abs(districtService.Sum(r=>r.Converted.PrimaryTotal[m])-scenario.PrimaryEnergyDemand[m])>1e-6 || Math.Abs(districtService.Sum(r=>r.Converted.PrimaryNonRenewable[m])-scenario.PrimaryEnergyNonRenewable[m])>1e-6 || Math.Abs(districtService.Sum(r=>r.Converted.PrimaryRenewable[m])-scenario.PrimaryEnergyRenewable[m])>1e-6 || Math.Abs(districtService.Sum(r=>r.Converted.CarbonDioxideEquivalentKilograms[m])-scenario.CarbonDioxideEquivalentKilograms[m])>1e-6 || Math.Abs(scenario.FinalEnergyDemand[m]-monthly[m])>1e-6) throw new InvalidOperationException("B12Z reporting service conservation failure");
                }
                b12z=new {StatutoryAdmission=false,Service=districtService.Select(r=>new {r.Name,Carrier=r.Carrier.ToString(),Energy=r.Energy.ToArray(),PEB=r.Converted.PrimaryTotal.ToArray(),PEBnr=r.Converted.PrimaryNonRenewable.ToArray(),PEBr=r.Converted.PrimaryRenewable.ToArray(),CO2=r.Converted.CarbonDioxideEquivalentKilograms.ToArray()}),Native=isolatedLedger.Flows.SelectMany(f=>f.NativeAuxiliaryComponents).Select(x=>new{x.SourceComponentPath,x.Owner,Energy=x.MonthlyKilowattHours.ToArray()}),Scenario=new {EEB=scenario.FinalEnergyDemand.ToArray(),PEB=scenario.PrimaryEnergyDemand.ToArray(),PEBnr=scenario.PrimaryEnergyNonRenewable.ToArray(),PEBr=scenario.PrimaryEnergyRenewable.ToArray(),CO2=scenario.CarbonDioxideEquivalentKilograms.ToArray()}};
            }
            return new ExecutionResult(true,"EXECUTED_B12F_DIAGNOSTIC",monthly.Sum()/areaF,run.Diagnostics.Select(x=>x.Code).Distinct().ToArray(),z.Readiness.OpenFindings.ToArray(),null,monthly,
                ServiceTrace:new {Mode=b12f,StatutoryAdmission=false,Area=areaF,Definition=definition,Zone=z,Flows=flows,LedgerDiagnostics=dg.Select(x=>x.Code).ToArray(),B12GFan=b12gFanReceipt,B12GSolar=b12gSolarReceipt,B12WFeedback=feedback,B12XFan=b12xFan,B12Z=b12z,REF5TStage=ref5tStage,REF5SCalendar=ref5s?periods.Zones.Single().Months:null,REF5SNat=ref5s?new {Location=run.Climate.NormalOutdoorTemperatureCelsius,Applied=ref5sClimate.NormalOutdoorTemperatureCelsius}:null});
        }
        if(b11g!="off")
        {
            if(run.H5056DhwPreBalance is null || run.MonthlyDemand is null || run.Climate is null || run.H5056HeatingPeriods is null)
                throw new InvalidOperationException("B11G thermal state missing: "+run.Exception+"; "+string.Join(";",run.Diagnostics.Select(x=>x.Message)));
            var profiles=new At2025UsageProfileService(new At2025ClimateDataRepository());
            var result=new H5056HeatingDhwCalculator().CompleteSystemCalculation(project,new[]{definition},run.H5056DhwPreBalance,run.MonthlyDemand,localValidationBufferTopology?Ref5uClimate(run.Climate):run.Climate,profiles,localValidationBufferTopology?Ref5uCalendar(run.H5056HeatingPeriods):run.H5056HeatingPeriods,run.Transmission,run.Ventilation,
                executionContext:new H5056ExecutionContext(H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance,true,"B11G isolated Table47 evidence") {HourlyDiagnosticMode=ref5w,HourlyDiagnosticReplayHours=ref5wHours,DiagnosticBivalentJointTimebase=true,DiagnosticBivalentSiteFrequency=Environment.GetEnvironmentVariable("E5D5B11L_SITE_FREQUENCY")=="1",GeneratorSinkPolicy=B11JSinkPolicy(),DiagnosticBivalentDeclaredDhwChargingRating=b11g.EndsWith("-rated-dhw",StringComparison.Ordinal)});
            var z=result.Zones.SingleOrDefault()??throw new InvalidOperationException("B11G: "+string.Join(";",result.Diagnostics.Select(x=>x.Message)));
            if(z.CompleteHeatingEnergyDemandCalculated||z.ValidationCaseNumericallyAccepted||(ref5w is null?z.BivalentJointCells is null:z.HourlyDiagnosticMonths is null)) throw new InvalidOperationException("B11G admission or receipt violation");
            var areaG=project.UseZones.Sum(x=>x.ConditionedGrossFloorAreaSquareMetres);
            var dg=new List<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>();
            var ledger=H5050EnergyFlowFactory.Build(project,result,null,null,Enumerable.Repeat(1d,12).ToArray(),dg);
            var flows=ledger.Flows.Where(x=>x.Use is H5050EnergyUse.SpaceHeating or H5050EnergyUse.DomesticHotWater or H5050EnergyUse.HeatingAuxiliary or H5050EnergyUse.Ventilation).Select(x=>new {Use=x.Use.ToString(),Carrier=x.Carrier.ToString(),Energy=x.EnergyKilowattHours.ToArray(),x.SourceId,AuxiliaryComponents=x.NativeAuxiliaryComponents.Select(c=>new {c.SourceComponentPath,c.Owner,Energy=c.MonthlyKilowattHours.ToArray()}).ToArray()}).ToArray();
            var monthly=z.HeatingEnergyDemandKilowattHours.ToArray();
            for(int m=0;m<12;m++)
                if(Math.Abs(flows.Sum(x=>x.Energy[m])-monthly[m])>1e-7) throw new InvalidOperationException("B11G H5050 service ledger failed closure");
            object? b11kAudit=null;
            if(Environment.GetEnvironmentVariable("E5D5B11K_AUDIT")=="1" && ref5w is null)
            {
                if (Environment.GetEnvironmentVariable("E5D5B11L_SITE_FREQUENCY")=="1")
                    throw new InvalidOperationException("B11L: use the B11L frequency audit, not B11K frozen mixed-frequency audit.");
                // Table47 Schladming frequency rows (Annex C); same inputs as B11J independent replay.
                // Verify class margins against the compiled joint calendar, not just monthly means.
                var tyear=B8110_5SemiSyntheticTemperatureCalculator.Materialize(run.Climate.MonthlyOutdoorTemperatureCelsius.ToArray(),
                    new double[]{7.4,6.6,5.5,7.7,6.2,6.9,6.1,6.2,5.2,5.9,8.2,7.8},new double[]{3.2,6.3,6.7,6.1,6.4,5.8,6.1,6,6.6,5.4,4.8,3.8});
                var sc=z.FinalBalance!.ServiceBalanceMonths!;var dist=z.HeatingDistribution!.Months;var aux=z.AuxiliaryEnergy!.Months;var l=z.Ledger;
                var inputs=Enumerable.Range(0,12).Select(i=>{
                    var a=sc[i];var d=dist[i];var m=tyear.Months[i];var daily=m.DailyMeanOutdoorTemperatureCelsius;
                    var cells=z.BivalentJointCells!.Where(c=>c.Month==i+1).ToArray();
                    var actual=cells.GroupBy(c=>c.DailyClass).ToDictionary(g=>g.Key,g=>g.Sum(c=>c.CalendarHours));
                    var expected=daily.GroupBy(t=>(int)Math.Round(t,MidpointRounding.AwayFromZero)).ToDictionary(g=>g.Key,g=>g.Count()*24d);
                    if(actual.Count!=expected.Count||expected.Any(k=>!actual.TryGetValue(k.Key,out var h)||Math.Abs(h-k.Value)>1e-8))throw new InvalidOperationException("B11K: source climate class margin differs");
                    var scale=a.HeatingDays/daily.Count;
                    var raw=daily.Sum(t=>20-t)*scale;var rounded=expected.Sum(k=>Math.Max(0,20-k.Key)*k.Value/24)*scale;
                    var cold=expected.Where(k=>k.Key< -2).Sum(k=>Math.Max(0,20-k.Key)*k.Value/24)*scale;
                    var exact=expected.GetValueOrDefault(-2)*22/24*scale;
                    var coldHours=expected.Where(k=>k.Key< -2).Sum(k=>k.Value)*scale;var inclHours=coldHours+expected.GetValueOrDefault(-2)*scale;
                    return new H5056BivalentSourceBoundaryMonth(i+1,a.HeatingDays,d.CalendarDays,d.CalendarDays*24,a.RequiredHeating,a.RequiredDhw,
                        l.GenerationFinalEnergyElectricityHeating.ToArray()[i],l.GenerationFinalEnergyElectricityDhw.ToArray()[i],l.HeatPumpEnvironmentalYieldHeating.ToArray()[i],l.HeatPumpEnvironmentalYieldDhw.ToArray()[i],
                        cells.Sum(c=>c.HeatingRuntime),cells.Sum(c=>c.DhwRuntime),raw,rounded,cold,exact,coldHours,inclHours,d.MeanHeatingCircuitTemperatureCelsius,
                        l.HeatingGenerationLosses.ToArray()[i],l.DhwGenerationLosses.ToArray()[i],l.AuxiliaryEnergyHeating.ToArray()[i],l.AuxiliaryEnergyDhw.ToArray()[i],aux[i].HeatingRuntimePowerTotalKilowatts);
                }).ToArray();
                var e=new H5056BivalentSourceBoundaryEquipment(8,8,z.DhwLosses!.TotalReferenceFloorAreaSquareMetres,20,45,z.HeatingStorage!.VolumeLitres,z.DhwLosses.StorageVolumePerSystemLitres);
                b11kAudit=new {H5056BivalentSourceBoundaryAudit.Profile,Equipment=e,Inputs=inputs,Receipts=H5056BivalentSourceBoundaryAudit.Calculate(inputs,e),StatutoryAdmission=false};
            }
            return new ExecutionResult(true,"EXECUTED_B11G_DIAGNOSTIC",monthly.Sum()/areaG,run.Diagnostics.Select(x=>x.Code).Distinct().ToArray(),z.Readiness.OpenFindings.ToArray(),null,monthly,
                ServiceTrace:new {Mode=b11g,StatutoryAdmission=false,Area=areaG,Definition=definition,Zone=z,Flows=flows,LedgerDiagnostics=dg.Select(x=>x.Code).ToArray(),Outdoor=run.Climate.MonthlyOutdoorTemperatureCelsius.ToArray(),B11lSiteFrequency=Environment.GetEnvironmentVariable("E5D5B11L_SITE_FREQUENCY")=="1",B11lBuilding=Environment.GetEnvironmentVariable("E5D5B11L_RECEIPT")=="1"?run.MonthlyDemand.Zones.Single():null,B11lFrequency=Environment.GetEnvironmentVariable("E5D5B11L_RECEIPT")=="1"?BuildB11BClimateReceipt(Environment.GetEnvironmentVariable("E5D5B11L_SITE_FREQUENCY")=="1"?new At2025ClimateService(new At2025ClimateDataRepository()).Resolve(new ClimateServiceRequest(ClimateBasis.Site,project.Location.CadastralCommunityNumber,project.Location.ElevationMetres,Array.Empty<SurfaceOrientation>())):run.Climate,project):null,B11kAudit=b11kAudit});
        }

        if (Environment.GetEnvironmentVariable("E5D5B10_AUDIT")=="1" && run.H5050FinalEnergy is {} report)
        {
            var allowable=report.Scenarios.Where(x=>x.Scenario is H5050ScenarioKind.AllowableReferenceClimate or H5050ScenarioKind.AllowableSiteClimate).ToArray();
            if(allowable.Length!=2 || allowable.Any(x=>x.IsComplete || !x.CompletenessNote.Contains("OIB_REFERENCE_EQUIPMENT_ADMISSION_HOLD",StringComparison.Ordinal)))
                throw new InvalidOperationException("B10: incomplete OIB reference equipment incorrectly admitted.");
            Console.WriteLine($"B10_GATE_PASS {c.Id} {allowable.Length}");
        }
        var retainPrintedHeatingFraction = Environment.GetEnvironmentVariable("E5D5B10A_PERIOD") == "printed";
        if(Ref6jHeatingPeriodAudit.Enabled && !retainPrintedHeatingFraction) throw new InvalidOperationException("REF6J requires printed fH");
        var hz=run.H5056HeatingDhw?.Zones.SingleOrDefault();
        var jMode=Environment.GetEnvironmentVariable("E5D5B12J_MODE")??"off";
        if(jMode!="off" && c.Table==46 && c.SemanticCase!="MAX_REFERENCE") {
            var periods=run.H5056HeatingPeriods!;
            if(jMode=="full-interval") periods=periods with {Zones=periods.Zones.Select(z=>z with {Months=Ref6iServiceOperators.FullActiveMonthDiagnostic(z.Months,"B12J conditional full positive month")}).ToArray()};
            if(localValidationBufferTopology) periods=Ref5uCalendar(periods);
            hz=new H5056HeatingDhwCalculator().CompleteSystemCalculation(run.EffectiveProject,new[]{definition},run.H5056DhwPreBalance!,run.MonthlyDemand!,localValidationBufferTopology?Ref5uClimate(run.Climate!):run.Climate!,new At2025UsageProfileService(new At2025ClimateDataRepository()),periods,run.Transmission,run.Ventilation,executionContext:new H5056ExecutionContext(H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance,true,"B12J isolated actual groundwater") {HourlyDiagnosticMode=ref5w,HourlyDiagnosticReplayHours=ref5wHours,DiagnosticGroundwaterGeneratorSink=true,GeneratorSinkPolicy=jMode=="monthly"?H5056GeneratorSinkPolicy.MonthlyGeneratorLinear:H5056GeneratorSinkPolicy.IntervalGeneratorLinear}).Zones.Single();
        }
        if(b12dPeriod || Environment.GetEnvironmentVariable("E5D5B12C_IR")=="table38" || Environment.GetEnvironmentVariable("E5D5B12C_ROOM_PERIOD")=="full")
        {
            var original=run.H5056HeatingPeriods ?? throw new InvalidOperationException("B12C missing original period");
            var diagnostic=original with { Zones=original.Zones.Select(z=>z with {
                Months=Ref6iServiceOperators.FullActiveMonthDiagnostic(z.Months,"B12C FULL POSITIVE MONTH HYPOTHESIS"),
                MappingState="B12C_DIAGNOSTIC_ONLY",SourceNote="Nonposting full active month, not Eq.60-63 admission"}).ToArray() };
            var ir=b12dIr || Environment.GetEnvironmentVariable("E5D5B12C_IR")=="table38";
            double? factor=null;
            if(ir) {
                var lc=run.Geometry!.CharacteristicLengthMetres;
                var bgf=project.Building.ConditionedGrossFloorAreaSquareMetres;
                var annualSpecific=original.Zones.Single().Months.Sum(m=>m.UsefulHeatingDemandForMonthStateKilowattHours)/bgf;
                var firstBand=10*(1+3/lc);
                if(c.Table is <54 or >57 || zone.ConstructionMassClass!=ConstructionMassClass.Light || annualSpecific>firstBand || lc<=0 || bgf<=0)
                    throw new InvalidOperationException("B12C: first-band light construction Table38 scope not satisfied");
                factor=0.93;
                Console.WriteLine($"B12C_TABLE38 {c.Id} annualSpecific={annualSpecific:R} lc={lc:R} threshold={firstBand:R} factor={factor:R} (conditional area basis)");
            }
            var profiles=new At2025UsageProfileService(new At2025ClimateDataRepository());
            var rerun=new H5056HeatingDhwCalculator().CompleteSystemCalculation(run.EffectiveProject,new[]{definition},run.H5056DhwPreBalance!,run.MonthlyDemand!,run.Climate!,profiles,
                diagnostic,run.Transmission,run.Ventilation,executionContext:new H5056ExecutionContext(H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance,true,"B12C isolated full month") {DiagnosticInfraredCorrectionFactor=factor});
            hz=H5056RltCoupling.Apply(rerun,run.H5057Rlt,request.RltDefinitions).Zones.Single();
        }
        var b7iMode=Ref6iServiceOperators.Setting("E5D5B7I_MODE") ?? "off";
        object? b7iFanReceipt=null;
        // Re-evaluate only the actual NWG heating state, not the independently materialized allowable H5050 state.
        if(candidateMode.Contains("full-fraction",StringComparison.Ordinal) && preset==H5056HeatingDhwPreset.NwgDistrictHeating60_35 && c.SemanticCase!="MAX_REFERENCE" && hz is not null)
        {
            var original=run.H5056HeatingPeriods ?? throw new InvalidOperationException("Missing H5056 period");
            var diagnostic=original with {Zones=original.Zones.Select(z=>z with {
                Months=Ref6iServiceOperators.FullActiveMonthDiagnostic(z.Months,"E5D5B3 FULL POSITIVE MONTH HYPOTHESIS"),
                MappingState="E5D5B3_DIAGNOSTIC_ONLY",SourceNote="Non-posting positive-month fraction hypothesis; not Eq. (60)-(63) admission"}).ToArray()};
            var profiles=new At2025UsageProfileService(new At2025ClimateDataRepository());
            hz=new H5056HeatingDhwCalculator().CompleteSystemCalculation(run.EffectiveProject,new[]{definition},run.H5056DhwPreBalance!,run.MonthlyDemand!,run.Climate!,profiles,
                diagnostic,run.Transmission,run.Ventilation,executionContext:new H5056ExecutionContext(H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance,true,"E5D5B3 diagnostic period override only")).Zones.Single();
        }

        if (candidateMode.StartsWith("b7d-",StringComparison.Ordinal) && c.SemanticCase!="MAX_REFERENCE" && hz is not null &&
            preset is H5056HeatingDhwPreset.EfhDistrictHeating70_55 or H5056HeatingDhwPreset.MfhDistrictHeating or H5056HeatingDhwPreset.NwgDistrictHeating60_35)
        {
            var profiles=new At2025UsageProfileService(new At2025ClimateDataRepository());
            var periods=Ref6kPeriodPolicy.Select(Ref6jHeatingPeriodAudit.Select(run.H5056HeatingPeriods!),run,profiles,c.Id,"district");
            if(!retainPrintedHeatingFraction && candidateMode is ("b7d-pre2025-full-runtime" or "b7d-cross-pre2025-full-runtime"))
                periods=periods with {Zones=periods.Zones.Select(z=>z with {
                    Months=Ref6iServiceOperators.FullActiveMonthDiagnostic(z.Months,"B7D FULL ACTIVE MONTH HYPOTHESIS"),
                    MappingState="E5D5B7D_DIAGNOSTIC_ONLY",SourceNote="Nonposting full active month, not source-exact Eq.60-63"}).ToArray()};
            var diagnosticClimate=run.Climate!;
            var sharedScope=Ref6iServiceOperators.Setting("E5D5B7H_SHARED_PUMP") ?? "off";
            if(Ref6iServiceOperators.Setting("E5D5B7E_EXACT_FIXTURE_NAT")=="1" && c.SemanticCase=="REAL_SITE" &&
                (c.Table is 7 or 22 or 28 || (sharedScope=="extension" && c.Table is 11 or 34 or 40 or 43 or 44)))
            {
                // Printed Schladming fixture NAT is -13.40 C, independently of the resolved location service.
                // Only H5056 downstream calculations receive the copied climate. Monthly climate and upstream states are unchanged.
                diagnosticClimate=new ClimateResult(diagnosticClimate.Basis,diagnosticClimate.MonthlyOutdoorTemperatureCelsius,
                    diagnosticClimate.MonthlyHorizontalGlobalIrradiationKWhPerSquareMetre,diagnosticClimate.MonthlyDailyTemperatureAmplitudeKelvin,
                    diagnosticClimate.MonthlyTemperatureAmplitudeKelvin,-13.40,diagnosticClimate.NormalSummerOutdoorTemperatureCelsius,
                    diagnosticClimate.ClimateRegionCode,diagnosticClimate.Location,diagnosticClimate.SurfaceIrradiation,diagnosticClimate.Provenance);
            }
            var sharedPump=sharedScope=="extension" || (sharedScope=="core" && c.Table is 7 or 22 or 28);
            hz=new H5056HeatingDhwCalculator().CompleteSystemCalculation(run.EffectiveProject,new[]{definition},run.H5056DhwPreBalance!,run.MonthlyDemand!,diagnosticClimate,profiles,
                periods,run.Transmission,run.Ventilation,executionContext:new H5056ExecutionContext(H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance,true,sharedPump ? "B7H shared-pump ownership candidate" : "B7D combined secondary runtime candidate") {DiagnosticCombinedSecondaryExchangerRuntime=true,DiagnosticSharedSecondaryExchangerPump=sharedPump, DiagnosticOfficeMaximumExchangerRating=b7iMode!="off" && c.Table is 43 or 44}).Zones.Single();
            if(b7iMode!="off" && c.Table is 11 or 34 or 40)
            {
                var v=run.Ventilation!.Zones.Single();
                var pr=zone.ResolveUsageProfile(profiles);
                var def=project.VentilationDefinitions.Single();
                if(def.Mode!=VentilationMode.Mechanical || v.MechanicallyVentilatedVolumeCubicMetres<=0 || hz.Ledger.VentilationFanAuxiliaryElectricity.AnnualSum!=0)
                    throw new InvalidOperationException("B7I invalid fixture fan ownership");
                var sfpClass=c.Table==11?H5057SfpUsageClass.SingleFamilyOrDecentralizedMultiFamily:H5057SfpUsageClass.CentralMultiFamily;
                var supply=H5057NormativeDefaults.DefaultSpecificFanPower(sfpClass,false,false)!.Value;
                var extract=H5057NormativeDefaults.DefaultSpecificFanPower(sfpClass,false,true)!.Value;
                var flow=v.MechanicallyVentilatedVolumeCubicMetres*pr.HygienicAirChangePerHour;
                var scenarioKind=b7iMode=="reference"?(basis==ClimateBasis.Site?H5050ScenarioKind.ReferenceVentilationSiteClimate:H5050ScenarioKind.ReferenceVentilationReferenceClimate):(basis==ClimateBasis.Site?H5050ScenarioKind.RealSiteClimate:H5050ScenarioKind.RealReferenceClimate);
                var raw=run.H5050FinalEnergy!.Scenarios.Single(x=>x.Scenario==scenarioKind).BuildingDemandState!.RawHeatingDemand;
                var days=periods.Zones.Single().Months.Select(m=>(double)m.CalendarDays).ToArray();
                var hdays=days.Select((d,i)=>b7iMode=="literal"?periods.Zones.Single().Months[i].HeatingDays!.Value:raw[i]>1e-12?d:0).ToArray();
                hdays=Ref6kPeriodPolicy.FanDays(hdays,run,profiles,c.Id);
                var ud=pr.MonthlyUsageDays.ToArray(); var hours=pr.DailyRltHours??pr.DailyUsageHours;
                var fanResult=Ref6iServiceOperators.CalculateHeatingFan(flow,supply,extract,hours,days,ud,hdays);
                var pm=fanResult.Months;
                var fan=fanResult.Energy;
                var powerS=fanResult.SupplyPower;
                var powerE=fanResult.ExtractPower;
                var zero=MonthlyValues<EnergyKWh>.Zero;
                var rltDef=new H5057RltDefinition(def.Id,H5057SystemKind.AirRenewal,H5057ConditioningKind.None,"B7I residential fan diagnostic",SourceInputsClosed:true);
                var ach=new MonthlyValues<AirChangeRatePerHour>(Enumerable.Repeat(pr.HygienicAirChangePerHour,12));
                var rz=new H5057ZoneResult(zone.Id,def.Id,H5057SystemKind.AirRenewal,H5057ConditioningKind.None,ach,ach,fan,zero,zero,zero,zero,zero,true,"B7I heating fan-only diagnostic; cooling not materialized");
                var rlt=new H5057RltResult(new[]{rz},Array.Empty<IVANCALC.Eaw.Core.Calculation.Ventilation.NonResidentialRltAirChangeTransfer>(),Array.Empty<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>(),false,false) { OperatingPeriods=new[]{new H5057ZoneOperatingPeriodResult(zone.Id,pm,true,"B7I_DIAGNOSTIC",b7iMode)} };
                hz=H5056RltCoupling.Apply(new H5056HeatingDhwResult(run.H5056DhwPreBalance!,new[]{hz},Array.Empty<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>()),rlt,new[]{rltDef}).Zones.Single();
                b7iFanReceipt=new {Mode=b7iMode,Flow=flow,Volume=v.MechanicallyVentilatedVolumeCubicMetres,ACH=pr.HygienicAirChangePerHour,SupplySFP=supply,ExtractSFP=extract,DailyHours=hours,PowerSupply=powerS,PowerExtract=powerE,Days=days,HeatingDays=hdays,RawDemand=raw.ToArray(),UsageDays=ud,Fan=fan.ToArray(),SourceAdmission=false};
            }
        }

        var b8aMode=Ref6iServiceOperators.Setting("E5D5B8A_MODE") ?? "off";
        bool b8aSelected=b8aMode!="off" && c.SemanticCase is "REAL_REFERENCE" or "REAL_SITE" && c.Table is 5 or 6 or 9 or 10 or 21 or 26 or 27 or 29 or 31 or 33 or 35 or 37 or 39 or 41;
        object? b8aFanReceipt=null;
        var b8dPreBalance=run.H5056DhwPreBalance;
        if(b8aSelected && hz is not null && b8aMode!="audit")
        {
            var profiles=new At2025UsageProfileService(new At2025ClimateDataRepository());
            var periods=Ref6kPeriodPolicy.Select(Ref6jHeatingPeriodAudit.Select(run.H5056HeatingPeriods!),run,profiles,c.Id,"boiler");
            if(!retainPrintedHeatingFraction && b8aMode is ("full" or "b8b" or "b8c-cycling" or "b8c" or "b8c-extended" or "b8d")) periods=periods with {Zones=periods.Zones.Select(z=>z with {
                Months=Ref6iServiceOperators.FullActiveMonthDiagnostic(z.Months,"B8A FULL ACTIVE MONTH HYPOTHESIS"),
                MappingState="E5D5B8A_DIAGNOSTIC_ONLY",SourceNote="Nonposting full active month, not source-exact Eq.60-63"}).ToArray()};
            var diagnosticClimate=run.Climate!;
            if(c.SemanticCase=="REAL_SITE") diagnosticClimate=new ClimateResult(diagnosticClimate.Basis,diagnosticClimate.MonthlyOutdoorTemperatureCelsius,
                diagnosticClimate.MonthlyHorizontalGlobalIrradiationKWhPerSquareMetre,diagnosticClimate.MonthlyDailyTemperatureAmplitudeKelvin,
                diagnosticClimate.MonthlyTemperatureAmplitudeKelvin,-13.40,diagnosticClimate.NormalSummerOutdoorTemperatureCelsius,
                diagnosticClimate.ClimateRegionCode,diagnosticClimate.Location,diagnosticClimate.SurfaceIrradiation,diagnosticClimate.Provenance);
            var b8dSelected=b8aMode=="b8d" && c.Table is 6 or 10 or 29 or 35;
            var ctx=new H5056ExecutionContext(H5056BuildingDemandBoundaryMode.ReconciledProductionPhysicalBalance,true,"B8A boiler period/NAT diagnostic") { DiagnosticCombinedBoilerAuxiliaryOwnership=b8aMode is "b8b" or "b8c-cycling" or "b8c" or "b8c-extended" or "b8d",
                    DiagnosticStoredCombinedBoilerSharedCycling=((c.Table is 21 or 26 or 27 or 31 or 33 or 37 or 39 or 41) && (b8aMode is "b8c-cycling" or "b8c" or "b8c-extended" or "b8d")) || ((c.Table is 5 or 9) && (b8aMode is "b8c-extended" or "b8d")),
                    DiagnosticStoredCombinedBoilerBoundedAuxiliaryRuntime=((c.Table is 21 or 26 or 27 or 31 or 33 or 37 or 39 or 41) && (b8aMode is "b8c" or "b8c-extended" or "b8d")) || ((c.Table is 5 or 9) && (b8aMode is "b8c-extended" or "b8d")),
                    DiagnosticInstantaneousCombinedBoilerLocalTopology=b8dSelected };
            var solver=new H5056HeatingDhwCalculator();
            var demand=run.MonthlyDemand!;
            if (b8dSelected)
            {
                // Rebind the normative gain state to the changed recoverable DHW loss only.
                b8dPreBalance=solver.CalculatePreBalance(run.EffectiveProject,new[]{definition},profiles,ctx);
                var oldPre=run.H5056DhwPreBalance!.Zones.Single(); var newPre=b8dPreBalance.Zones.Single();
                var oldZone=demand.Zones.Single();
                var gains=new MonthlyValues<EnergyKWh>(Enumerable.Range(0,12).Select(i=>oldZone.HeatGainsHeating[i]-oldPre.RecoverableDhwLossesKilowattHours[i]+newPre.RecoverableDhwLossesKilowattHours[i]));
                var gamma=new MonthlyValues<DimensionlessFraction>(Enumerable.Range(0,12).Select(i=>gains[i]/oldZone.HeatTransferHeating[i]));
                var eta=new MonthlyValues<DimensionlessFraction>(Enumerable.Range(0,12).Select(i=>H5050EquationKernel.UtilizationFactor(gamma[i],oldZone.NumericalParameterHeating[i])));
                var h=new MonthlyValues<EnergyKWh>(Enumerable.Range(0,12).Select(i=>H5050EquationKernel.AllowableMonthlyUsefulHeating(oldZone.HeatTransferHeating[i],gains[i],oldZone.NumericalParameterHeating[i])));
                var z=oldZone with { HeatGainsHeating=gains,GainLossRatioHeating=gamma,UtilizationFactorHeating=eta,HeatingDemand=h,AnnualHeatingDemandKilowattHours=h.AnnualSum,
                    HeatingBranchByMonth=Enumerable.Range(0,12).Select(i=>h[i]>1e-12?"B8D heating balance":"B8D inactive").ToArray() };
                demand=demand with { Zones=new[]{z},HeatingDemand=h,AnnualHeatingDemandKilowattHours=h.AnnualSum };
                periods=Ref6kPeriodPolicy.Select(Ref6jHeatingPeriodAudit.Select(new H5056HeatingPeriodCalculator().Calculate(run.EffectiveProject,b8dPreBalance,demand,diagnosticClimate)),run,profiles,c.Id,"boiler-rebound");
                if(!retainPrintedHeatingFraction) periods=periods with {Zones=periods.Zones.Select(z=>z with { Months=Ref6iServiceOperators.FullActiveMonthDiagnostic(z.Months,"B8D FULL ACTIVE MONTH HYPOTHESIS"),MappingState="E5D5B8D_DIAGNOSTIC_ONLY",SourceNote="Local branch-only and full active month, not source-admitted"}).ToArray()};
            }
            hz=solver.CompleteSystemCalculation(run.EffectiveProject,new[]{definition},b8dPreBalance!,demand,diagnosticClimate,profiles,periods,run.Transmission,run.Ventilation,executionContext:ctx).Zones.Single();
            if(c.Table is 9 or 10 or 33 or 35 or 37 or 39 or 41)
            {
                var v=run.Ventilation!.Zones.Single();
                var pr=zone.ResolveUsageProfile(profiles);
                var def=project.VentilationDefinitions.Single();
                if(def.Mode!=VentilationMode.Mechanical || v.MechanicallyVentilatedVolumeCubicMetres<=0 || hz.Ledger.VentilationFanAuxiliaryElectricity.AnnualSum!=0)
                    throw new InvalidOperationException("B8A invalid fixture fan ownership");
                var sfpClass=c.Table is 9 or 10?H5057SfpUsageClass.SingleFamilyOrDecentralizedMultiFamily:H5057SfpUsageClass.CentralMultiFamily;
                var supply=H5057NormativeDefaults.DefaultSpecificFanPower(sfpClass,false,false)!.Value;
                var extract=H5057NormativeDefaults.DefaultSpecificFanPower(sfpClass,false,true)!.Value;
                var flow=v.MechanicallyVentilatedVolumeCubicMetres*pr.HygienicAirChangePerHour;
                var scenarioKind=b7iMode=="reference"?(basis==ClimateBasis.Site?H5050ScenarioKind.ReferenceVentilationSiteClimate:H5050ScenarioKind.ReferenceVentilationReferenceClimate):(basis==ClimateBasis.Site?H5050ScenarioKind.RealSiteClimate:H5050ScenarioKind.RealReferenceClimate);
                var raw=run.H5050FinalEnergy!.Scenarios.Single(x=>x.Scenario==scenarioKind).BuildingDemandState!.RawHeatingDemand;
                var days=periods.Zones.Single().Months.Select(m=>(double)m.CalendarDays).ToArray();
                var hdays=days.Select((d,i)=>b7iMode=="literal"?periods.Zones.Single().Months[i].HeatingDays!.Value:raw[i]>1e-12?d:0).ToArray();
                hdays=Ref6kPeriodPolicy.FanDays(hdays,run,profiles,c.Id);
                var ud=pr.MonthlyUsageDays.ToArray(); var hours=pr.DailyRltHours??pr.DailyUsageHours;
                var fanResult=Ref6iServiceOperators.CalculateHeatingFan(flow,supply,extract,hours,days,ud,hdays);
                var pm=fanResult.Months;
                var fan=fanResult.Energy;
                var powerS=fanResult.SupplyPower;
                var powerE=fanResult.ExtractPower;
                var zero=MonthlyValues<EnergyKWh>.Zero;
                var rltDef=new H5057RltDefinition(def.Id,H5057SystemKind.AirRenewal,H5057ConditioningKind.None,"B8A residential fan diagnostic",SourceInputsClosed:true);
                var ach=new MonthlyValues<AirChangeRatePerHour>(Enumerable.Repeat(pr.HygienicAirChangePerHour,12));
                var rz=new H5057ZoneResult(zone.Id,def.Id,H5057SystemKind.AirRenewal,H5057ConditioningKind.None,ach,ach,fan,zero,zero,zero,zero,zero,true,"B8A heating fan-only diagnostic; cooling not materialized");
                var rlt=new H5057RltResult(new[]{rz},Array.Empty<IVANCALC.Eaw.Core.Calculation.Ventilation.NonResidentialRltAirChangeTransfer>(),Array.Empty<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>(),false,false) { OperatingPeriods=new[]{new H5057ZoneOperatingPeriodResult(zone.Id,pm,true,"B8A_DIAGNOSTIC",b7iMode)} };
                hz=H5056RltCoupling.Apply(new H5056HeatingDhwResult(run.H5056DhwPreBalance!,new[]{hz},Array.Empty<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>()),rlt,new[]{rltDef}).Zones.Single();
                b8aFanReceipt=new {Mode=b7iMode,Flow=flow,Volume=v.MechanicallyVentilatedVolumeCubicMetres,ACH=pr.HygienicAirChangePerHour,SupplySFP=supply,ExtractSFP=extract,DailyHours=hours,PowerSupply=powerS,PowerExtract=powerE,Days=days,HeatingDays=hdays,RawDemand=raw.ToArray(),UsageDays=ud,Fan=fan.ToArray(),SourceAdmission=false};
            }
        }

        var codes=run.Diagnostics.Select(x=>x.Code).Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.Ordinal).ToArray();
        if (hz is null) return new ExecutionResult(false,"NO_H5056_ZONE",null,codes,new[]{ $"{run.Stage}: {run.Exception?.ToString() ?? string.Join(" | ", run.Diagnostics.Select(d=>d.Code+":"+d.Message))}" });
        var area=project.UseZones.Sum(x=>x.ConditionedGrossFloorAreaSquareMetres);
        if (!double.IsFinite(area) || Math.Abs(area-expectedBgf)>1e-5)
            throw new InvalidOperationException($"EAW-E5D4A-BGF: actual BGF {area:R} differs from published {expectedBgf:R}.");
        if(c.SemanticCase=="MAX_REFERENCE")
        {
            var scenario=run.H5050FinalEnergy?.Scenarios.SingleOrDefault(x=>x.Scenario==H5050ScenarioKind.AllowableReferenceClimate);
            if(scenario is null) return new ExecutionResult(false,"NO_ALLOWABLE_REFERENCE_STATE",null,codes,new[]{ $"{run.Stage}: {run.Exception?.ToString() ?? string.Join(" | ", run.Diagnostics.Select(d=>d.Code+":"+d.Message))}" });
            if(Environment.GetEnvironmentVariable("E5D5B12K_MODE") == "mixed") {
                var conventional=H5050MaximumReferenceDiagnostic.Calculate(run,"b12k-room-conventional",true,H5050AllowableHwbDiagnostic.DesignBenchmark.MajorRenovation,false);
                var hp=H5050MaximumReferenceDiagnostic.Calculate(run,"b12k-room-hp",true,H5050AllowableHwbDiagnostic.DesignBenchmark.MajorRenovation,true,null,H5056GeneratorSinkPolicy.LegacyMonthlyCircuit,true,b12uSiteFrequency:Environment.GetEnvironmentVariable("E5D5B12U_SITE_FREQUENCY")=="1",b12vMeanCentered:Environment.GetEnvironmentVariable("E5D5B12V_MEAN_CENTERED")=="1");
                var cz=conventional.Heating.Zones.Single(); var hzHp=hp.Heating.Zones.Single();
                // OIB §8.3.1 applies the direct-electric DHW service allowance, not the HP space-heating allowance.
                var ref5y = Environment.GetEnvironmentVariable("REF5Y_MIXED_CLASSES");
                var replay = ref5y is null ? null : CalculateLegacyMixedClasses(hp,ref5y);
                var m=Enumerable.Range(0,12).Select(i=>cz.FinalBalance!.HeatingComponentKilowattHours[i]+cz.Ledger.AuxiliaryEnergyHeating[i]+(replay is null ? hzHp.FinalBalance!.DhwComponentKilowattHours[i]+hzHp.Ledger.AuxiliaryEnergyDhw[i] : replay.Months[i].Drive+cz.Ledger.AuxiliaryEnergyDhw[i])).ToArray();
                return new ExecutionResult(true,"EXECUTED_B12K_MIXED_REFERENCE",m.Sum()/area,codes,new[]{"B12K_MIXED_REFERENCE_HP_AND_CONVENTIONAL_SOURCE_OPEN"},null,m,MaximumTrace:new {Conventional=conventional,HeatPump=hp,Ref5yReplay=replay,SelectedHEB=m,StatutoryAdmission=false});
            }
            if(Environment.GetEnvironmentVariable("E5D5B12K_MODE") is "nwg" or "nwg-gates") {
                var benchmark=c.Table==43?H5050AllowableHwbDiagnostic.DesignBenchmark.MajorRenovation:H5050AllowableHwbDiagnostic.DesignBenchmark.TightenedNewBuilding;
                var inherited=H5050MaximumReferenceDiagnostic.Calculate(run,"b9a-stop-01-ledger",true,benchmark,false);
                var actualGainBenchmark=H5050MaximumReferenceDiagnostic.Calculate(run,"b9a-stop-01-real",true,benchmark,false);
                var literalRealGamma=H5050MaximumReferenceDiagnostic.Calculate(run,"b9a-stop-01-nwg-real-gamma",true,benchmark,false,declaredActualOfficeVentilation:Environment.GetEnvironmentVariable("REF5Y_NWG")=="1");
                if(Environment.GetEnvironmentVariable("E5D5B12K_MODE")=="nwg-gates") {
                    var gates=H5050MaximumReferenceDiagnostic.Calculate(run,"b9a-stop-01-ledger",true,benchmark,false,b12lRealGainGate:true);
                    var gv=gates.Heating.Zones.Single().HeatingEnergyDemandKilowattHours.ToArray();
                    return new ExecutionResult(true,"EXECUTED_B12L_NWG_REAL_GATES",gv.Sum()/area,codes,new[]{"B12L_NWG_GAIN_INPUT_SOURCE_OPEN"},null,gv,MaximumTrace:new {Inherited=inherited,RealGates=gates,StatutoryAdmission=false});
                }
                var nwgVector=(Environment.GetEnvironmentVariable("REF5Y_NWG")=="1"?literalRealGamma:actualGainBenchmark).Heating.Zones.Single().HeatingEnergyDemandKilowattHours.ToArray();
                return new ExecutionResult(true,"EXECUTED_B12K_NWG_BOUNDARY",nwgVector.Sum()/area,codes,new[]{"B12K_NWG_BENCHMARK_GAIN_SOURCE_OPEN"},null,nwgVector,MaximumTrace:new {Inherited=inherited,ActualGainBenchmark=actualGainBenchmark,LiteralRealGamma=literalRealGamma,StatutoryAdmission=false});
            }
            if(Environment.GetEnvironmentVariable("E5D5B12E_REFERENCE") is "gas-loss" or "gas-direct") {
                var receipt=H5050MaximumReferenceDiagnostic.Calculate(run,Environment.GetEnvironmentVariable("E5D5B12E_REFERENCE")=="gas-direct"?"b12i-gas-reference-direct":"b12i-gas-reference-loss",true,H5050AllowableHwbDiagnostic.DesignBenchmark.TightenedNewBuilding,true,declaredSharedGasRating:Environment.GetEnvironmentVariable("REF5Y_GAS")=="1");
                var mv=receipt.Heating.Zones.Single().HeatingEnergyDemandKilowattHours.ToArray();
                return new ExecutionResult(true,"EXECUTED_B12I_GAS_REFERENCE",mv.Sum()/area,codes,new[]{"B12I_GAS_EAWZ_STORAGE_AUXILIARY_SOURCE_OPEN"},null,mv,MaximumTrace:new {Reference=receipt,StatutoryAdmission=false});
            }
            if(Environment.GetEnvironmentVariable("E5D5B12E_REFERENCE") is "hp12" or "hp-default-rating") {
                var receipt=H5050MaximumReferenceDiagnostic.Calculate(run,"b11e-air-water-cross-class",true,H5050AllowableHwbDiagnostic.DesignBenchmark.TightenedNewBuilding,true,null,jMode=="monthly"?H5056GeneratorSinkPolicy.MonthlyGeneratorLinear:jMode=="interval"?H5056GeneratorSinkPolicy.IntervalGeneratorLinear:H5056GeneratorSinkPolicy.LegacyMonthlyCircuit,Environment.GetEnvironmentVariable("E5D5B12E_REFERENCE")=="hp-default-rating",b12uSiteFrequency:Environment.GetEnvironmentVariable("E5D5B12U_SITE_FREQUENCY")=="1",b12vMeanCentered:Environment.GetEnvironmentVariable("E5D5B12V_MEAN_CENTERED")=="1");
                var mv=receipt.Heating.Zones.Single().HeatingEnergyDemandKilowattHours.ToArray();
                return new ExecutionResult(true,"EXECUTED_B12E_HP_REFERENCE",mv.Sum()/area,codes,new[]{"B12E_HP_RATING_AND_RUNTIME_SOURCE_OPEN"},null,mv,MaximumTrace:new {Reference=receipt,StatutoryAdmission=false});
            }
            if(Environment.GetEnvironmentVariable("E5D5B11D_REFERENCE") is "1" or "capacity-control" or "cross-class") {
                var b11d=H5050MaximumReferenceDiagnostic.Calculate(run,Environment.GetEnvironmentVariable("E5D5B11D_REFERENCE") switch {"capacity-control"=>"b11d-air-water-capacity-control","cross-class"=>"b11e-air-water-cross-class",_=>"b11d-air-water"},true,H5050AllowableHwbDiagnostic.DesignBenchmark.TightenedNewBuilding,true,b11iReferenceRatingKw,B11JSinkPolicy());
                var mv=b11d.Heating.Zones.Single().HeatingEnergyDemandKilowattHours.ToArray();
                var cross=Environment.GetEnvironmentVariable("E5D5B11D_REFERENCE")=="cross-class";
                return new ExecutionResult(true,cross?"EXECUTED_B11E_CROSS_CLASS_REFERENCE_DIAGNOSTIC":"EXECUTED_B11D_AIR_WATER_REFERENCE_DIAGNOSTIC",mv.Sum()/area,codes,new[]{cross?"B11E_CROSS_CLASS_RATING_STORAGE_AUXILIARY_SOURCE_OPEN":"B11D_REFERENCE_RATING_RUNTIME_AUXILIARY_SOURCE_OPEN"},null,mv,MaximumTrace:new {B11D=b11d,ParentHEB=scenario.HeatingEnergyDemand.ToArray(),StatutoryAdmission=false});
            }
            var b9Mode=Ref6iServiceOperators.Setting("E5D5B9_MODE") ?? "off";
            if(b9Mode!="off" && c.Table is 5 or 6 or 7 or 9 or 10 or 11 or 21 or 22 or 26 or 27 or 28 or 29 or 31 or 33 or 34 or 35 or 37 or 39 or 40 or 41 or 43 or 44)
            {
                if(b8aMode!="b8d") throw new InvalidOperationException("B9 requires B8D regression baseline.");
                H5050AllowableHwbDiagnostic.DesignBenchmark? benchmark=null;
                if(b9Mode.StartsWith("b9a-",StringComparison.Ordinal)) benchmark=c.Fixture switch {
                    "B8110_6_2_EFH_V1" or "B8110_6_2_MFH_V1" or "B8110_6_2_NWG_V1"=>H5050AllowableHwbDiagnostic.DesignBenchmark.MajorRenovation,
                    "B8110_6_2_EFH_V2" or "B8110_6_2_MFH_V2_1" or "B8110_6_2_MFH_V2_2" or "B8110_6_2_MFH_V2_3" or "B8110_6_2_NWG_V2"=>H5050AllowableHwbDiagnostic.DesignBenchmark.TightenedNewBuilding,
                    _=>throw new InvalidOperationException("B9A fixture benchmark not adjudicated") };
                var b9=H5050MaximumReferenceDiagnostic.Calculate(run,b9Mode,true,benchmark,retainPrintedHeatingFraction);
                var bv=b9.Scenario.HeatingEnergyDemand.ToArray();
                return new ExecutionResult(true,"EXECUTED_B9_MAXIMUM_REFERENCE_DIAGNOSTIC",bv.Sum()/area,codes,new[]{"B9_REFERENCE_EQUIPMENT_SOURCE_OPEN"},null,bv,
                    MaximumTrace:new {B9=b9,ParentHEB=scenario.HeatingEnergyDemand.ToArray(),ParentBuildingDemand=scenario.BuildingDemandState,ParentElectricity=run.H5050FinalEnergy!.Scenarios.Select(x=>new {x.Scenario,x.HouseholdOrOperationalElectricity,x.GrossFloorAreaSquareMetres,BaseElectricityFlows=x.Ledger.Flows.Where(f=>f.Use is H5050EnergyUse.HouseholdElectricity or H5050EnergyUse.OperationalElectricity).ToArray()}).ToArray(),StatutoryAdmission=false});
            }
            var v=scenario.HeatingEnergyDemand.ToArray();
            if(v.Length!=12 || v.Any(x=>!double.IsFinite(x)) || Math.Abs(scenario.GrossFloorAreaSquareMetres-area)>1e-5 ||
                !scenario.SystemFlowMetrics.TryGetValue("SYS.HEATING.HEB",out var heb) || heb.ToArray().Zip(v,(a,b)=>Math.Abs(a-b)).Max()>1e-8)
                throw new InvalidOperationException("EAW-E5D4A2-MAX: allowable HEB receipt or BGF mismatch.");
            var hteb=scenario.SystemFlowMetrics["SYS.HEATING.HTEB"].AnnualSum/area;
            return new ExecutionResult(true,"EXECUTED_ALLOWABLE_REFERENCE_DIAGNOSTIC",v.Sum()/area,codes,
                new[]{"ALLOWABLE_GAIN_STATE_AND_REFERENCE_EQUIPMENT_UNQUALIFIED",scenario.CompletenessNote},hteb,v,
                MaximumTrace:new { scenario.Scenario, scenario.StateIdentity, scenario.IsComplete, scenario.CompletenessNote,
                    BuildingDemand=scenario.BuildingDemandState, HEB=v, HTEB=hteb,
                    // Expose all six independently materialized states. Execution completeness is not statutory admission.
                    StatutoryAdmission=false, AdmissionReason="Unresolved gain-state and reference-equipment source assumptions; H5056-2 numerical acceptance required",
                    SiblingStates=run.H5050FinalEnergy!.Scenarios.Select(s=>new {
                        s.Scenario, s.StateIdentity, s.IsComplete, s.CompletenessNote, s.GrossFloorAreaSquareMetres,
                        BuildingDemand=s.BuildingDemandState, HEB=s.HeatingEnergyDemand.ToArray(),
                        SystemFlowMetrics=s.SystemFlowMetrics.ToDictionary(k=>k.Key,k=>k.Value.ToArray())
                    }).ToArray(),
                    ReferenceCoefficientDiagnostic=referenceSelector is null ? null : H5056Section18BoilerDefaultCatalog.Resolve(referenceSelector),
                    CoefficientDiagnosticOnly=referenceSelector is not null || (scopedReference && H5056HeatingGenerationCatalog.SupportsOibReferenceCoefficients(preset)), ScopedReference=scopedReference });
        }
        var monthlyHeb=hz.HeatingEnergyDemandKilowattHours.ToArray();
        if (monthlyHeb.Length!=12 || monthlyHeb.Any(x=>!double.IsFinite(x)))
            throw new InvalidOperationException("EAW-E5D4A-NONFINITE: HEB vector is invalid.");
        var annual=hz.AnnualHeatingEnergyDemandKilowattHours/area;
        object? gas = null;
        if(preset is H5056HeatingDhwPreset.EfhGasCombination70_55 or H5056HeatingDhwPreset.MfhGasCombinationPost1994)
        {
            var g=hz.HeatingGeneration ?? throw new InvalidOperationException("EAW-E5D4A2-GEN: gas generator diagnostic unavailable");
            var f=hz.FinalBalance ?? throw new InvalidOperationException("EAW-E5D4A2-BAL: gas final balance unavailable");
            var l=hz.Ledger;
            if(preset==H5056HeatingDhwPreset.MfhGasCombinationPost1994 && !legacyGasCount && hz.AnnexDAggregation?.UnitCount!=36)
                throw new InvalidOperationException("EAW-E5D4A2-ANNEXD: H5056-2 Table 15 explicit fixture count was not propagated.");
            gas=new { Area=area,g.SystemUnitCount,g.Source, AnnexD=hz.AnnexDAggregation,
                FixtureBuildingDwellingCount=project.Building.NumberOfDwellingUnits, DefinitionDwellingContext=definition.DwellingUnitContext,
                Months=Enumerable.Range(0,12).Select(i=>new {
                Month=i+1, HEB=monthlyHeb[i], Generation=g.Months[i], Auxiliary=hz.AuxiliaryEnergy?.Months[i],
                UsefulHeating=hz.UsefulSpaceHeatingDemandKilowattHours[i],UsefulDhw=hz.UsefulDhwHeatDemandKilowattHours[i],
                EmissionHeating=l.HeatingEmissionLosses[i], DistributionHeating=l.HeatingDistributionLosses[i],StorageHeating=l.HeatingStorageLosses[i],
                EmissionDhw=l.DhwEmissionLosses[i],DistributionDhw=l.DhwDistributionLosses[i],StorageDhw=l.DhwStorageLosses[i],
                AuxHeating=l.AuxiliaryEnergyHeating[i],AuxDhw=l.AuxiliaryEnergyDhw[i],
                HeatingComponent=f.HeatingComponentKilowattHours[i],DhwComponent=f.DhwComponentKilowattHours[i],
                HeatingDays=hz.HeatingPeriod?.Months[i].HeatingDays, HeatingFraction=f.HeatingPeriodFractions[i],Utilization=f.UtilizationFactors[i],RecoverableHeating=f.RecoverableHeatingLossesKilowattHours[i] }).ToArray()};
        }
        var service = hz.FinalBalance?.ServiceBalanceMonths is { } balances ? new {
            Area=area, AnnexD=hz.AnnexDAggregation, Preset=preset.ToString(), CandidateMode=candidateMode,
            PreBalance=b8dPreBalance?.Zones.SingleOrDefault(), AuxiliarySourceClosed=hz.AuxiliaryEnergy?.SourceClosed,
            Ref5wMonths=hz.HourlyDiagnosticMonths,
            Ref6nDhwPipeLedger=hz.DhwLosses?.PipeLedger,
            Ref6nDhwLossSource=hz.DhwLosses?.Source,
            Ref6nDhwTwoPipe=hz.DhwLosses?.TwoPipe,

            HeatPumpFrequency=preset==H5056HeatingDhwPreset.EfhGroundwaterHeatPump ? new {
                MonthlyMeans=run.Climate!.MonthlyOutdoorTemperatureCelsius.ToArray(),
                SiteMonthlyAmplitude=new At2025ClimateService(new At2025ClimateDataRepository()).Resolve(new ClimateServiceRequest(ClimateBasis.Site,project.Location.CadastralCommunityNumber,project.Location.ElevationMetres,Array.Empty<SurfaceOrientation>())).MonthlyTemperatureAmplitudeKelvin!.ToArray(),
                SiteDailyAmplitude=new At2025ClimateService(new At2025ClimateDataRepository()).Resolve(new ClimateServiceRequest(ClimateBasis.Site,project.Location.CadastralCommunityNumber,project.Location.ElevationMetres,Array.Empty<SurfaceOrientation>())).MonthlyDailyTemperatureAmplitudeKelvin!.ToArray(),
                Profile=zone.ResolveUsageProfile(new At2025UsageProfileService(new At2025ClimateDataRepository())).HeatingSetpointCelsius,
                NominalPower=12.0, Factor=0.40,
                ClimateReceipt=BuildB11BClimateReceipt(run.Climate!, project)
            } : null,
            Months=Enumerable.Range(0,12).Select(i=>new {
                Balance=balances[i], Period=hz.HeatingPeriod?.Months[i], Circuit=hz.HeatingDistribution?.Months[i],
                TransmissionConductance=run.Transmission?.Zones.Single(x=>x.ZoneId==zone.Id).TotalTransmissionConductanceHeatingWattsPerKelvin,
                VentilationConductance=run.Ventilation?.Zones.Single(x=>x.ZoneId==zone.Id).TotalConductanceHeating[i],
                HEB=monthlyHeb[i], HeatingComponent=hz.FinalBalance.HeatingComponentKilowattHours[i], DhwComponent=hz.FinalBalance.DhwComponentKilowattHours[i],
                HeatingEmission=hz.Ledger.HeatingEmissionLosses[i], HeatingDistribution=hz.Ledger.HeatingDistributionLosses[i],
                HeatingStorage=hz.Ledger.HeatingStorageLosses[i], ConditionedHeatingStorage=hz.HeatingStorage?.ConditionedMonthlyLosses[i]??0,
                HeatingGeneration=hz.Ledger.HeatingGenerationLosses[i], DhwEmission=hz.Ledger.DhwEmissionLosses[i],
                DhwDistribution=hz.Ledger.DhwDistributionLosses[i], DhwStorage=hz.Ledger.DhwStorageLosses[i], DhwGeneration=hz.Ledger.DhwGenerationLosses[i],
                ConditionedDhwDistribution=hz.DhwLosses?.ConditionedDistributionLosses[i], UnconditionedDhwDistribution=hz.DhwLosses?.UnconditionedDistributionLosses[i],
                DhwBranch=hz.DhwLosses?.BranchTemperatureChangeLosses[i], ConditionedDhwStorage=hz.DhwLosses?.ConditionedStorageLosses[i],
                Ref6nUnconditionedDhwStorage=hz.DhwLosses?.UnconditionedStorageLosses[i],
                Ref6nDhwRecoverable=hz.DhwLosses?.RecoverableLosses[i],

                RecoverableHeating=hz.FinalBalance.RecoverableHeatingLossesKilowattHours[i], RecoverableSolar=hz.FinalBalance.RecoverableSolarPipeLossesKilowattHours[i],
                AirLoss=hz.Ledger.AirHeatingLosses[i], RecoverableAir=hz.Ledger.AirHeatingRecoverableLosses[i],
                SolarHeating=hz.Ledger.SolarThermalYieldHeating[i], SolarDhw=hz.Ledger.SolarThermalYieldDhw[i],
                EnvironmentHeating=hz.Ledger.HeatPumpEnvironmentalYieldHeating[i], EnvironmentDhw=hz.Ledger.HeatPumpEnvironmentalYieldDhw[i],
                AuxHeating=hz.Ledger.AuxiliaryEnergyHeating[i], AuxDhw=hz.Ledger.AuxiliaryEnergyDhw[i], Ref6oVentilationFan=hz.Ledger.VentilationFanAuxiliaryElectricity[i],
                DhwDistributionAux=hz.FinalBalance.DhwDistributionAuxiliaryRecoveryKilowattHours[i], DhwExchangerAux=hz.FinalBalance.DhwHeatExchangerAuxiliaryRecoveryKilowattHours[i],
                GeneratorInlet=hz.RequiredHeatingGeneratorInletKilowattHours?[i], Generation=hz.HeatingGeneration?.Months[i], Auxiliary=hz.AuxiliaryEnergy?.Months[i]
            }).ToArray()} : null;
        object? b5=null;
        if(Ref6iServiceOperators.Setting("E5D5B5_TRACE")=="1")
        {
            if(Ref6iServiceOperators.Setting("E5D5B7E_EXACT_FIXTURE_NAT")=="1" && c.Table is 7 or 22 or 28 && c.SemanticCase!="MAX_REFERENCE")
                b5=new { DeclaredFixtureSiteNat=-13.40, LocationServiceNat=run.Climate!.NormalOutdoorTemperatureCelsius,
                    FinalPipeTemperature=hz.DhwLosses?.MeanPipeTemperatureCelsius,
                    StorageMeanTemperature=hz.DhwLosses?.StorageMeanTemperatureCelsius,
                    PreBalanceReportedTemperature=run.H5056DhwPreBalance!.Zones.Single().RecoverableDhwBreakdown.DhwMeanTemperatureCelsius };
            if(preset==H5056HeatingDhwPreset.MfhGasCombinationPost1994 && hz.AnnexDAggregation is {} a)
                b5=H5056AnnexDSeasonalDiagnostic.MeanUnit(a.WholeBuildingGrossFloorAreaSquareMetres,a.WholeBuildingReferenceFloorAreaSquareMetres,a.UnitCount,a.EquipmentMultiplicity);
            if(preset==H5056HeatingDhwPreset.NwgDistrictHeating60_35 && hz.FinalBalance?.ServiceBalanceMonths is {} bm)
            {
                var pr=zone.ResolveUsageProfile(new At2025UsageProfileService(new At2025ClimateDataRepository()));
                var ve=run.Ventilation!.Zones.Single(x=>x.ZoneId==zone.Id);
                var design=H5056AnnexDSeasonalDiagnostic.Design(run.Transmission!.Zones.Single(x=>x.ZoneId==zone.Id).TotalTransmissionConductanceHeatingWattsPerKelvin,
                    ve.TotalConductanceHeating[0],ve.EffectiveAirVolumeCubicMetres,pr.HygienicAirChangePerHour,pr.HeatingSetpointCelsius,run.Climate!.NormalOutdoorTemperatureCelsius);
                var bf=run.H5056DhwPreBalance!.Zones.Single().ReferenceFloorAreaSquareMetres;
                var powers=new Dictionary<string,double>{{"Eq44_DHW",H5056NormativeEquationKernel.Eq44DhwNominalPowerWithoutStorage(bf,pr.DailyDhwHeatDemandWhPerSquareMetre)},
                    {"Eq76_effective_proxy",design.EffectiveProxyPowerKW},{"Eq76_gross_hygienic",design.GrossHygienicPowerKW}};
                b5=new {Design=design,ReferenceArea=bf,DailyDhwWh=pr.DailyDhwHeatDemandWhPerSquareMetre,Months=Enumerable.Range(0,12).Select(i=>{
                    var x=new H5056GeneratorBoundaryDiagnostic.DistrictDhwMonth(bf,hz.HeatingPeriod!.Months[i].CalendarDays,pr.MonthlyUsageDays[i],bm[i].UsefulDhw,
                        hz.Ledger.DhwEmissionLosses[i],hz.Ledger.DhwDistributionLosses[i],hz.Ledger.DhwStorageLosses[i],hz.FinalBalance.HeatingComponentKilowattHours[i],hz.Ledger.AuxiliaryEnergyHeating[i]);
                    return new {Month=i+1,Input=x,Receipts=powers.ToDictionary(k=>k.Key,k=>H5056GeneratorBoundaryDiagnostic.DistrictDhw(x,k.Value)),Baseline=monthlyHeb[i]};}).ToArray()};
            }
            if(preset==H5056HeatingDhwPreset.EfhGroundwaterHeatPump && hz.FinalBalance?.ServiceBalanceMonths is {} hm)
            {
                var l=hz.Ledger;
                b5=new {Months=Enumerable.Range(0,12).Select(i=>new {Month=i+1,Receipt=H5056AnnexDSeasonalDiagnostic.Seasonal(hm[i].RequiredHeating,l.GenerationFinalEnergyElectricityHeating[i],l.HeatPumpEnvironmentalYieldHeating[i],hm[i].RequiredDhw,l.GenerationFinalEnergyElectricityDhw[i],l.DhwGenerationLosses[i],l.AuxiliaryEnergyHeating[i],l.AuxiliaryEnergyDhw[i],hm[i].HeatingDays,monthlyHeb[i]),
                    DhwStorage=l.DhwStorageLosses[i],DhwDistribution=l.DhwDistributionLosses[i],DhwEmission=l.DhwEmissionLosses[i],Recovery=hm[i].FinalDhwRecovery}).ToArray()};
            }
        }
        // B10D: non-posting diagnostic. Source topology, period and maximum flow are not
        // silently inferred from the reference HEB. Exercise the existing H5057 post-balance,
        // H5056 Eq.244 transfer and H5050 carrier ledger on explicit conditional inputs.
        if (Environment.GetEnvironmentVariable("E5D5B10D_ANNEX") == "1")
        {
            var profiles = new At2025UsageProfileService(new At2025ClimateDataRepository());
            var profile = zone.ResolveUsageProfile(profiles);
            var periods = run.H5056HeatingPeriods!.Zones.Single().Months;
            var calendar = periods.Select(m => (double)m.CalendarDays).ToArray();
            var heatingDays = periods.Select(m => m.HeatingDays!.Value).ToArray();
            var usageDays = profile.MonthlyUsageDays.ToArray();
            var dailyHours = profile.DailyRltHours ?? profile.DailyUsageHours;
            var ventilation = project.VentilationDefinitions.Single();
            var v = run.Ventilation!.Zones.Single();
            var referenceVolume = IVANCALC.Eaw.Normative.At2025.B8110_6_1.Geometry.B8110ReferenceGeometryConventions.ResolveZoneVentilationReferenceVolumeCubicMetres(project, zone);
            var baseHeating = new H5056HeatingDhwResult(run.H5056DhwPreBalance!, new[]{hz}, Array.Empty<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>());
            object Ledger(H5056HeatingDhwResult heating)
            {
                var diagnostics = new List<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>();
                var ledger = H5050EnergyFlowFactory.Build(run.EffectiveProject,heating,null,null,Enumerable.Repeat(1d,12).ToArray(),diagnostics);
                return new { Flows = ledger.Flows.Where(f=>f.Use is H5050EnergyUse.SpaceHeating or H5050EnergyUse.DomesticHotWater or H5050EnergyUse.HeatingAuxiliary or H5050EnergyUse.Ventilation).Select(f=>new {Use=f.Use.ToString(),Carrier=f.Carrier.ToString(),Energy=f.EnergyKilowattHours.ToArray()}).ToArray(), Diagnostics=diagnostics.Select(d=>d.Code).ToArray() };
            }
            // B10G: directly declared Table 15 design outdoor temperature; fixed upstream monthly boundary.
            // Non-posting comparison, no pipe deletion or fitted temperature.
            var originalClimate=run.Climate!;
            var declaredNat=basis==ClimateBasis.Site?-13.40:-13.00;
            var exactNatClimate=new ClimateResult(originalClimate.Basis,originalClimate.MonthlyOutdoorTemperatureCelsius,
                originalClimate.MonthlyHorizontalGlobalIrradiationKWhPerSquareMetre,originalClimate.MonthlyDailyTemperatureAmplitudeKelvin,
                originalClimate.MonthlyTemperatureAmplitudeKelvin,declaredNat,originalClimate.NormalSummerOutdoorTemperatureCelsius,
                originalClimate.ClimateRegionCode,originalClimate.Location,originalClimate.SurfaceIrradiation,originalClimate.Provenance);
            var exactNatPeriods=new H5056HeatingPeriodCalculator().Calculate(run.EffectiveProject,run.H5056DhwPreBalance!,run.MonthlyDemand!,exactNatClimate);
            var exactNatHeating=new H5056HeatingDhwCalculator().CompleteSystemCalculation(run.EffectiveProject,new[]{definition},run.H5056DhwPreBalance!,run.MonthlyDemand!,exactNatClimate,profiles,
                exactNatPeriods,run.Transmission,run.Ventilation);
            var natZone=exactNatHeating.Zones.Single();
            if(natZone.AnnexDAggregation?.UnitCount!=36) throw new InvalidOperationException("B10G Annex D unit count changed");
            var pipeRow=H5056HeatingDistributionCatalog.Resolve(preset);
            var dhwRow=H5056DhwLossCatalog.Resolve(preset);
            var b10g=new { SourceAdmission=false, OriginalNat=originalClimate.NormalOutdoorTemperatureCelsius, DeclaredNat=declaredNat,
                FixedMonthlyOutdoor=originalClimate.MonthlyOutdoorTemperatureCelsius.ToArray(),
                HeatingCatalog=pipeRow,DhwCatalog=dhwRow,DhwDiagnostics=hz.DhwLosses,
                ExactNatMonths=Enumerable.Range(0,12).Select(i=>new { Month=i+1, HEB=natZone.HeatingEnergyDemandKilowattHours[i],
                    Balance=natZone.FinalBalance!.ServiceBalanceMonths![i], Circuit=natZone.HeatingDistribution!.Months[i], Generation=natZone.HeatingGeneration!.Months[i],
                    HeatingEmission=natZone.Ledger.HeatingEmissionLosses[i], HeatingDistribution=natZone.Ledger.HeatingDistributionLosses[i], DhwDistribution=natZone.Ledger.DhwDistributionLosses[i],
                    HeatingAux=natZone.Ledger.AuxiliaryEnergyHeating[i], DhwAux=natZone.Ledger.AuxiliaryEnergyDhw[i],
                    GasHeating=natZone.Ledger.GenerationFinalEnergyGaseousHeating[i], GasDhw=natZone.Ledger.GenerationFinalEnergyGaseousDhw[i] }).ToArray() };
            // B10H: explicit topology-only comparator, grounded in historical OIB System 4.
            // Not the same reference configuration as Table 15:2025; no posting or admission.
            // Recompute the entire calculation for the declared topology, retain Eq114 basis,
            // Table19/35, climate and all other equipment inputs unchanged.
            var localVariants = new List<object>();
            foreach(var localMode in new[]{"heating-only","dhw-only","both"})
            {
                var localDef=definition;
                if(localMode is "heating-only" or "both")
                    localDef=localDef with { HeatingDistributionAuthoring=new H5056HeatingDistributionAuthoringDefinition(
                        DistributionLengthMetres:0,RiserLengthMetres:0,SourceId:"B10H conditional OIB 2011 System 4 local pipe topology; not Table 15 admission") };
                if(localMode is "dhw-only" or "both")
                    localDef=localDef with { DhwTopology=new H5056DhwPhysicalTopology(dhwRow with {
                        DistributionAndRiserApplicable=false, DistributionLengthMetres=0,RiserLengthMetres=0,
                        SourceTranscribed=false,ProjectDeclaredAndValidated=false,
                        Source="B10H explicit absence comparator; no Table 15 admission"}, H5056DhwGeneratorConnection.SharedHeatingGenerator,
                        "B10H-local-"+zone.Id.Value,"OIB 2011 System 4 topology comparator") };
                var lr=new At2025EawCalculationOrchestrator().Calculate(request with {HeatingDhwDefinitions=new[]{localDef}});
                var lh=lr.H5056HeatingDhw!.Zones.Single();
                if(lh.AnnexDAggregation?.UnitCount!=36) throw new InvalidOperationException("B10H Annex D count changed");
                localVariants.Add(new { Mode=localMode, SourceAdmission=false, AnnexD=lh.AnnexDAggregation, DhwDiagnostics=lh.DhwLosses,
                    Months=Enumerable.Range(0,12).Select(i=>new {Month=i+1,HEB=lh.HeatingEnergyDemandKilowattHours[i],
                        Balance=lh.FinalBalance!.ServiceBalanceMonths![i],Circuit=lh.HeatingDistribution!.Months[i],Generation=lh.HeatingGeneration!.Months[i],
                        HeatingDistribution=lh.Ledger.HeatingDistributionLosses[i],DhwDistribution=lh.Ledger.DhwDistributionLosses[i],
                        HeatingAux=lh.Ledger.AuxiliaryEnergyHeating[i],DhwAux=lh.Ledger.AuxiliaryEnergyDhw[i],
                        GasHeating=lh.Ledger.GenerationFinalEnergyGaseousHeating[i],GasDhw=lh.Ledger.GenerationFinalEnergyGaseousDhw[i]}).ToArray() });
            }
            var variants = new List<object>();
            var annualVariants = new List<object>();
            if (ventilation.Mode == VentilationMode.Mechanical)
            {
                // The B8110-6-2 Table 8 declares an exchanger >1000 m3/h. The central MFH
                // class is plausible, but neither a complete plant schedule nor the night
                // fan duty is established. Conditional heating-only alternatives are non-posting.
                foreach (var sfpClass in new[]{ H5057SfpUsageClass.CentralMultiFamily, H5057SfpUsageClass.SingleFamilyOrDecentralizedMultiFamily })
                {
                    var def = new H5057RltDefinition(ventilation.Id,H5057SystemKind.AirRenewal,H5057ConditioningKind.None,"B10D explicit conditional residential LE fan diagnostic",
                        MaximumVolumeFlowCubicMetresPerHour:referenceVolume*profile.HygienicAirChangePerHour,
                        SourceInputsClosed:true, SourceNote:"Conditional heating-side Eq.36-46 only; topology and night operation not admitted",
                        SfpUsageClass:sfpClass,UseNormativeDefaultSfp:true,DailyRltHoursOverride:dailyHours) { ResidentialMechanicalNightVentilation=false };
                    var rlt = new H5057RltCalculator();
                    var originalPre = rlt.CalculatePreBalance(project,new[]{def},profiles);
                    var pre=originalPre;
                    if(pre.Zones.Count!=1 || pre.AirChangeTransfers.Count!=0) throw new InvalidOperationException("B10E residential typed prebalance/thermal ownership failed");
                    var schedule = new H5057OperatingPeriodSchedule(zone.Id,calendar,usageDays,heatingDays,true,"B10D uses unchanged compiled H5056 dHeiz; upstream normative admission remains open");
                    var post = rlt.CompletePostBalance(project,new[]{def},pre,run.MonthlyDemand!,run.Climate!,profiles,new[]{schedule});
                    var transferred = H5056RltCoupling.Apply(baseHeating,post,new[]{def});
                    if(post.Zones.Single().ResidentialHeatingFanSourceClosed!=true) throw new InvalidOperationException("B10E heating fan source eligibility failed");
                    var duplicateRejected=false;
                    try { H5056RltCoupling.Apply(transferred,post,new[]{def}); } catch(InvalidOperationException ex) when(ex.Message.Contains("EAW-H5056-RLT-244")){duplicateRejected=true;}
                    if(!duplicateRejected) throw new InvalidOperationException("B10E duplicate transfer accepted");
                    foreach (var invalid in new[]{def with {ResidentialMechanicalNightVentilation=null},def with {ResidentialMechanicalNightVentilation=true},def with {MaximumVolumeFlowCubicMetresPerHour=1},def with {UseNormativeDefaultSfp=false},def with {SupplyPressureRisePascal=200}})
                    {
                        var blocked=rlt.CompletePostBalance(project,new[]{invalid},rlt.CalculatePreBalance(project,new[]{invalid},profiles),run.MonthlyDemand!,run.Climate!,profiles,new[]{schedule});
                        if(blocked.FanFinalEnergyHeating.AnnualSum!=0 || blocked.Zones.Single().ResidentialHeatingFanSourceClosed!=false) throw new InvalidOperationException("B10E unresolved residential input accepted");
                    }
                    var noHours=def with {DailyRltHoursOverride=null};
                    if(profile.DailyRltHours is null && rlt.CalculatePreBalance(project,new[]{noHours},profiles).Zones.Count!=0) throw new InvalidOperationException("B10E inferred residential runtime from heating/usage hours");
                    var typedRun=new At2025EawCalculationOrchestrator().Calculate(request with {RltDefinitions=new[]{def}});
                    var typedHz=typedRun.H5056HeatingDhw?.Zones.Single() ?? throw new InvalidOperationException("B10E typed orchestration failed: "+string.Join(";",typedRun.Diagnostics.Select(x=>x.Code+":"+x.Message)));
                    var typedScenario=(typedRun.H5050FinalEnergy ?? throw new InvalidOperationException("B10E H5050 orchestration missing: "+typedRun.Exception+"; "+string.Join(";",typedRun.Diagnostics.Select(x=>x.Code+":"+x.Message)))).Scenarios.Single(x=>x.Scenario==(basis==ClimateBasis.Site?H5050ScenarioKind.RealSiteClimate:H5050ScenarioKind.RealReferenceClimate));
                    if(typedScenario.IsComplete || !typedScenario.CompletenessNote.Contains("H5057_RLT",StringComparison.Ordinal)) throw new InvalidOperationException("B10E partial residential RLT wrongly admitted");
                    var typedFanFlows=typedScenario.Ledger.Flows.Where(x=>x.Use==H5050EnergyUse.Ventilation).ToArray();
                    for(var m=0;m<12;m++)
                    {
                        if(Math.Abs(typedFanFlows.Sum(x=>x.EnergyKilowattHours[m])-post.FanFinalEnergyHeating[m])>1e-8) throw new InvalidOperationException("B10E actual H5050 fan ownership mismatch");
                        if(Math.Abs(typedHz.Ledger.VentilationFanAuxiliaryElectricity[m]-post.FanFinalEnergyHeating[m])>1e-8 || Math.Abs(typedHz.HeatingEnergyDemandKilowattHours[m]-transferred.Zones.Single().HeatingEnergyDemandKilowattHours[m])>1e-8 || Math.Abs(typedRun.MonthlyDemand!.Zones.Single().HeatingDemand[m]-run.MonthlyDemand!.Zones.Single().HeatingDemand[m])>1e-8) throw new InvalidOperationException("B10E integrated fan or thermal boundary mismatch");
                    }
                    var z = transferred.Zones.Single();
                    variants.Add(new { SfpClass=sfpClass.ToString(), SupplySfp=H5057NormativeDefaults.DefaultSpecificFanPower(sfpClass,false,false), ExtractSfp=H5057NormativeDefaults.DefaultSpecificFanPower(sfpClass,false,true),
                        OriginalTypedPreBalanceZoneCount=originalPre.Zones.Count, NoResidentialAchTransfer=pre.AirChangeTransfers.Count==0, DuplicateRejected=duplicateRejected, InvalidInputProbes=5,RuntimeAbsenceProbe=profile.DailyRltHours is null, IntegratedOrchestrationVerified=true, IntegratedH5050FanLedgerVerified=true, IntegratedH5050AdmissionHeld=true, PostBalanceSourceClosed=post.SourceSurfaceClosed, PostBalanceDiagnostics=post.Diagnostics.Select(d=>d.Code).ToArray(),
                        HeatingFan=post.FanFinalEnergyHeating.ToArray(), HeatingFanLedger=z.Ledger.VentilationFanAuxiliaryElectricity.ToArray(), HeatingAux=z.Ledger.AuxiliaryEnergyHeating.ToArray(),
                        HEB=z.HeatingEnergyDemandKilowattHours.ToArray(), GasHeating=z.Ledger.GenerationFinalEnergyGaseousHeating.ToArray(), GasDhw=z.Ledger.GenerationFinalEnergyGaseousDhw.ToArray(), Ledger=Ledger(transferred) });
                }
                foreach(var night in new[]{false,true})
                {
                    var def=new H5057RltDefinition(ventilation.Id,H5057SystemKind.AirRenewal,H5057ConditioningKind.None,"B10F conditional annual LE",
                        MaximumVolumeFlowCubicMetresPerHour:referenceVolume*(night?1.5:profile.HygienicAirChangePerHour),
                        SourceInputsClosed:true, SourceNote:"Explicit conditional operating time and capacity, not inferred fixture specification",
                        SfpUsageClass:H5057SfpUsageClass.CentralMultiFamily,UseNormativeDefaultSfp:true,DailyRltHoursOverride:night?16:24)
                        {ResidentialMechanicalNightVentilation=night,ResidentialAnnualFanBoundaryConfirmed=true};
                    var rlt=new H5057RltCalculator();
                    var schedule=new H5057OperatingPeriodSchedule(zone.Id,calendar,usageDays,heatingDays,true,"B10F conditional inherited H5056 days");
                    H5057RltResult Post(H5057RltDefinition definition)=>rlt.CompletePostBalance(project,new[]{definition},rlt.CalculatePreBalance(project,new[]{definition},profiles),run.MonthlyDemand!,run.Climate!,profiles,new[]{schedule});
                    var post=Post(def);
                    if(!post.Zones.Single().ResidentialAnnualFanCalculated) throw new InvalidOperationException("B10F annual conditional case blocked: "+string.Join(";",post.Diagnostics.Select(x=>x.Message)));
                    var transfer=H5056RltCoupling.Apply(baseHeating,post,new[]{def});
                    var cool=new H5058CoolingCalculator().Calculate(project,Array.Empty<H5058CoolingDefinition>(),run.MonthlyDemand!,post,transfer);
                    var ext=new H5058CoolingCalculator().ToH5050Transfer(cool);
                    var led=H5050EnergyFlowFactory.Build(run.EffectiveProject,transfer,null,ext,Enumerable.Repeat(1d,12).ToArray(),new List<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>());
                    if(cool.ResidentialFanOnly.Count!=1 || cool.Zones.Count!=0 || led.Flows.Count(x=>x.ResidentialCoolingFanOutsideNormativeScope)!=1) throw new InvalidOperationException("B10F fan-only typed transfer missing or fake cooling plant");
                    var input=new H5050ScenarioInput(H5050ScenarioKind.RealReferenceClimate,led,transfer.Zones.Single().HeatingEnergyDemandKilowattHours,cool.TotalFinalEnergy,MonthlyValues<EnergyKWh>.Zero,MonthlyValues<EnergyKWh>.Zero,project.Building.ConditionedGrossFloorAreaSquareMetres,false,"B10F conditional");
                    var fanReport=new H5050ScenarioCalculator().Calculate(input);
                    var without=new H5050ScenarioCalculator().Calculate(input with {Ledger=led with {Flows=led.Flows.Where(x=>!x.ResidentialCoolingFanOutsideNormativeScope).ToArray()}});
                    var typed=new At2025EawCalculationOrchestrator().Calculate(request with {RltDefinitions=new[]{def}});
                    var sc=(typed.H5050FinalEnergy??throw new InvalidOperationException("B10F integrated H5050: "+typed.Exception+"; "+string.Join(";",typed.Diagnostics.Select(x=>x.Message)))).Scenarios.Single(x=>x.Scenario==(basis==ClimateBasis.Site?H5050ScenarioKind.RealSiteClimate:H5050ScenarioKind.RealReferenceClimate));
                    if(sc.IsComplete) throw new InvalidOperationException("B10F conditional route admitted");
                    for(int m=0;m<12;m++)
                    {
                        var h=post.FanFinalEnergyHeating[m];var cc=post.FanFinalEnergyCooling[m];
                        if(Math.Abs(cool.TotalFinalEnergy[m]-cc)>1e-8 || Math.Abs(led.Flows.Where(x=>x.Use==H5050EnergyUse.Ventilation).Sum(x=>x.EnergyKilowattHours[m])-h-cc)>1e-8 ||
                           Math.Abs(fanReport.FinalEnergyDemand[m]-without.FinalEnergyDemand[m])>1e-8 || Math.Abs(fanReport.PrimaryEnergyDemand[m]-without.PrimaryEnergyDemand[m])>1e-8 || Math.Abs(fanReport.CarbonDioxideEquivalentKilograms[m]-without.CarbonDioxideEquivalentKilograms[m])>1e-8 ||
                           Math.Abs(fanReport.TechnicalGridElectricityImport[m]-without.TechnicalGridElectricityImport[m]-cc)>1e-8 ||
                           Math.Abs(sc.Ledger.Flows.Where(x=>x.Use==H5050EnergyUse.Ventilation).Sum(x=>x.EnergyKilowattHours[m])-h-cc)>1e-8 || Math.Abs(sc.CoolingEnergyDemand[m]-cc)>1e-8 || Math.Abs(sc.SystemFlowMetrics["SYS.COOLING.AIR_TRANSPORT"][m]-cc)>1e-8 || Math.Abs(sc.SystemFlowMetrics["SYS.COOLING.FINAL"][m]-cc)>1e-8 ||
                           Math.Abs(typed.MonthlyDemand!.Zones.Single().HeatingDemand[m]-run.MonthlyDemand!.Zones.Single().HeatingDemand[m])>1e-8)
                            throw new InvalidOperationException("B10F ownership or thermal mismatch month "+(m+1));
                    }
                    var duplicate=false;try{new H5058CoolingCalculator().ToH5050Transfer(cool,ext);}catch(InvalidOperationException){duplicate=true;}
                    if(!duplicate)throw new InvalidOperationException("B10F duplicate cooling fan accepted");
                    var bad=new[]{def with {ResidentialMechanicalNightVentilation=null},def with {MaximumVolumeFlowCubicMetresPerHour=1},def with {DailyNightVentilationHoursOverride=9}}.ToList();
                    if(night)bad.Add(def with {DailyRltHoursOverride=24});
                    foreach(var b in bad)if(Post(b).Zones.Single().ResidentialAnnualFanCalculated)throw new InvalidOperationException("B10F invalid annual inputs accepted");
                    annualVariants.Add(new {Night=night,DailyHours=night?16:24,Volume=referenceVolume,SupplySfp=1250,ExtractSfp=1250,Heating=post.FanFinalEnergyHeating.ToArray(),Cooling=post.FanFinalEnergyCooling.ToArray(),Periods=post.OperatingPeriods.Single().Months,Receipts=post.Zones.Single().MonthlyFanReceipts,
                        Integrated=true,Rejected=bad.Count,DuplicateRejected=duplicate,NormativeEeb=fanReport.FinalEnergyDemand.ToArray(),TechnicalElectricity=fanReport.TechnicalGridElectricityImport.ToArray(),TechnicalElectricityWithoutCooling=without.TechnicalGridElectricityImport.ToArray()});
                }
            }
            b5 = new { B10H=new { SourceAdmission=false, LocalVariants=localVariants }, B10G=b10g, B10D = new { SourceAdmission=false, BaselineRltDefinitions=request.RltDefinitions.Count, BaselineRltZones=run.H5057Rlt?.Zones.Count,
                Mode=ventilation.Mode.ToString(), NightVentilationAvailable=ventilation.NightVentilationAvailable, FixtureFlow=ventilation.MechanicalAirFlowCubicMetresPerHour,
                ReferenceVolume=referenceVolume, MechanicalVolume=v.MechanicallyVentilatedVolumeCubicMetres, ACH=profile.HygienicAirChangePerHour, DailyHours=dailyHours,
                Calendar=calendar, HeatingDays=heatingDays, UsageDays=usageDays, BaselineFan=hz.Ledger.VentilationFanAuxiliaryElectricity.ToArray(),
                BaselineGasHeating=hz.Ledger.GenerationFinalEnergyGaseousHeating.ToArray(), BaselineGasDhw=hz.Ledger.GenerationFinalEnergyGaseousDhw.ToArray(),
                BaselineLedger=Ledger(baseHeating), Variants=variants, AnnualVariants=annualVariants } };
        }
        if (hz.AuxiliaryEnergy?.Source.Contains("B7H validation-only shared-pump",StringComparison.Ordinal)==true)
        {
            // Exercise the existing H5050 carrier factory and conversion kernel on the guarded result.
            // Do not post this diagnostic ledger to a statutory or physical calculation.
            var diagnostics=new List<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>();
            var heatingResult=new H5056HeatingDhwResult(run.H5056DhwPreBalance!,new[]{hz},Array.Empty<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>());
            var carrierLedger=H5050EnergyFlowFactory.Build(run.EffectiveProject,heatingResult,null,null,Enumerable.Repeat(1d,12).ToArray(),diagnostics);
            var flows=carrierLedger.Flows.Where(f=>f.Use is H5050EnergyUse.SpaceHeating or H5050EnergyUse.DomesticHotWater or H5050EnergyUse.HeatingAuxiliary || (b7iMode!="off" && f.Use==H5050EnergyUse.Ventilation)).ToArray();
            var heatCarrier=H5050EnergyFlowFactory.MapCarrier(H5056EnergyCarrier.DistrictHeat,preset);
            IVANCALC.Eaw.Core.Primitives.MonthlyValues<IVANCALC.Eaw.Core.Primitives.EnergyKWh> ForUse(H5050EnergyUse use) =>
                H5050EquationKernel.Sum(flows.Where(f=>f.Use==use && f.Carrier==heatCarrier).Select(f=>f.EnergyKilowattHours).ToArray());
            var native=flows.Where(f=>f.Use==H5050EnergyUse.HeatingAuxiliary).SelectMany(f=>f.NativeAuxiliaryComponents).ToArray();
            if(native.Any(x=>!x.SourceComponentPath.EndsWith("/DHW_DISTRIBUTION",StringComparison.Ordinal) && !x.SourceComponentPath.EndsWith("/HEATING_HYDRONIC_DISTRIBUTION",StringComparison.Ordinal)))
                throw new InvalidOperationException("EAW-H5056-B7H: unexpected shared-pump auxiliary owner at H5050 boundary.");
            var dhwAux=H5050EquationKernel.Sum(native.Where(x=>x.SourceComponentPath.EndsWith("/DHW_DISTRIBUTION",StringComparison.Ordinal)).Select(x=>x.MonthlyKilowattHours).ToArray());
            var hydroAux=H5050EquationKernel.Sum(native.Where(x=>x.SourceComponentPath.EndsWith("/HEATING_HYDRONIC_DISTRIBUTION",StringComparison.Ordinal)).Select(x=>x.MonthlyKilowattHours).ToArray());
            var fanAux=H5050EquationKernel.Sum(flows.Where(x=>x.Use==H5050EnergyUse.Ventilation).Select(x=>x.EnergyKilowattHours).ToArray());
            var heatAux=b7iMode=="off"?hydroAux:H5050EquationKernel.Sum(new[]{hydroAux,fanAux});
            var split=new[]{(Name:"DHW_heat",Carrier:heatCarrier,Energy:ForUse(H5050EnergyUse.DomesticHotWater)),(Name:"DHW_electricity",Carrier:H5050EnergyCarrier.Electricity,Energy:dhwAux),(Name:"heating_heat",Carrier:heatCarrier,Energy:ForUse(H5050EnergyUse.SpaceHeating)),(Name:"heating_electricity",Carrier:H5050EnergyCarrier.Electricity,Energy:heatAux)};
            if(Enumerable.Range(0,12).Any(i=>Math.Abs(split.Sum(x=>x.Energy[i])-monthlyHeb[i])>1e-7 || Math.Abs(dhwAux[i]-hz.Ledger.AuxiliaryEnergyDhw[i])>1e-7 || Math.Abs(heatAux[i]-hz.Ledger.AuxiliaryEnergyHeating[i])>1e-7))
                throw new InvalidOperationException("EAW-H5056-B7H: H5050 carrier factory does not conserve guarded H5056 service split.");
            if(b7iMode!="off") b5=new {Prior=b5,B7IFan=b7iFanReceipt,Hydronic=hydroAux.ToArray(),Fan=fanAux.ToArray()};
            b5=new { InheritedDiagnostic=b5, H5050JointReference=new { StatutoryAdmission=false, GrossArea=area, Diagnostics=diagnostics.Select(d=>d.Code).ToArray(),
                Components=split.Select(x=> {var factors=H5050ConversionFactorCatalog.Resolve(x.Carrier); var converted=H5050EquationKernel.Convert(x.Energy,factors); return new {x.Name,Carrier=x.Carrier.ToString(),Energy=x.Energy.ToArray(),AnnualKWh=x.Energy.AnnualSum,Factors=factors,PEB=converted.PrimaryTotal.AnnualSum/area,PEBNonrenewable=converted.PrimaryNonRenewable.AnnualSum/area,PEBRenewable=converted.PrimaryRenewable.AnnualSum/area,CO2eq=converted.CarbonDioxideEquivalentKilograms.AnnualSum/area};}).ToArray() }};
        }
        if(b8aSelected)
        {
            var diagnostics=new List<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>();
            var result=new H5056HeatingDhwResult(run.H5056DhwPreBalance!,new[]{hz},Array.Empty<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>());
            var ledger=H5050EnergyFlowFactory.Build(run.EffectiveProject,result,null,null,Enumerable.Repeat(1d,12).ToArray(),diagnostics);
            var heatCarrier=H5050EnergyFlowFactory.MapCarrier(H5056HeatingDhwCatalog.Metadata(preset).EnergyCarrier,preset);
            var flows=ledger.Flows.Where(f=>f.Use is H5050EnergyUse.SpaceHeating or H5050EnergyUse.DomesticHotWater or H5050EnergyUse.HeatingAuxiliary or H5050EnergyUse.Ventilation).ToArray();
            MonthlyValues<EnergyKWh> ForUse(H5050EnergyUse use) => H5050EquationKernel.Sum(flows.Where(f=>f.Use==use && f.Carrier==heatCarrier).Select(f=>f.EnergyKilowattHours).ToArray());
            var native=flows.Where(f=>f.Use==H5050EnergyUse.HeatingAuxiliary).SelectMany(f=>f.NativeAuxiliaryComponents).ToArray();
            var dhwAux=H5050EquationKernel.Sum(native.Where(x=>x.SourceComponentPath.Split('/').Last().StartsWith("DHW_",StringComparison.Ordinal)).Select(x=>x.MonthlyKilowattHours).ToArray());
            var heatAux=H5050EquationKernel.Sum(native.Where(x=>x.SourceComponentPath.Split('/').Last().StartsWith("HEATING_",StringComparison.Ordinal)).Select(x=>x.MonthlyKilowattHours).Concat(flows.Where(x=>x.Use==H5050EnergyUse.Ventilation).Select(x=>x.EnergyKilowattHours)).ToArray());
            var split=new[]{(Name:"DHW_heat",Carrier:heatCarrier,Energy:ForUse(H5050EnergyUse.DomesticHotWater)),(Name:"DHW_electricity",Carrier:H5050EnergyCarrier.Electricity,Energy:dhwAux),(Name:"heating_heat",Carrier:heatCarrier,Energy:ForUse(H5050EnergyUse.SpaceHeating)),(Name:"heating_electricity",Carrier:H5050EnergyCarrier.Electricity,Energy:heatAux)};
            var conservation=Enumerable.Range(0,12).Select(i=>split.Sum(x=>x.Energy[i])-monthlyHeb[i]).ToArray();
            var auxOwnership=Enumerable.Range(0,12).Select(i=>new {Dhw=dhwAux[i]-hz.Ledger.AuxiliaryEnergyDhw[i],Heating=heatAux[i]-hz.Ledger.AuxiliaryEnergyHeating[i]}).ToArray();
            b5=new {Prior=b5, B8ABoiler=new {StatutoryAdmission=false,Mode=b8aMode,GrossArea=area, Fan=b8aFanReceipt, Conservation=conservation,AuxOwnership=auxOwnership,
                GeneratorUnits=hz.HeatingGeneration!.SystemUnitCount,Native=native.Select(x=>new {x.SourceComponentPath,Energy=x.MonthlyKilowattHours.ToArray()}).ToArray(),Diagnostics=diagnostics.Select(d=>d.Code).ToArray(),
                Components=split.Select(x=>{var factors=H5050ConversionFactorCatalog.Resolve(x.Carrier);var converted=H5050EquationKernel.Convert(x.Energy,factors);return new {x.Name,Carrier=x.Carrier.ToString(),Energy=x.Energy.ToArray(),AnnualKWh=x.Energy.AnnualSum,Factors=factors,PEB=converted.PrimaryTotal.AnnualSum/area,PEBNonrenewable=converted.PrimaryNonRenewable.AnnualSum/area,PEBRenewable=converted.PrimaryRenewable.AnnualSum/area,CO2eq=converted.CarbonDioxideEquivalentKilograms.AnnualSum/area};}).ToArray() }};
        }
        if(Environment.GetEnvironmentVariable("E5D5B12P_PV_RECEIPT")=="1") {
            var diagnostics=new List<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>();
            var household=new H5050HouseholdElectricityCalculator().Calculate(run.EffectiveProject,new At2025UsageProfileService(new At2025ClimateDataRepository()));
            var result=new H5056HeatingDhwResult(run.H5056DhwPreBalance!,new[]{hz},Array.Empty<IVANCALC.Eaw.Core.Diagnostics.Diagnostic>());
            var ledger=H5050EnergyFlowFactory.Build(run.EffectiveProject,result,null,new H5050ExternalSystemEnergy(HouseholdOrOperationalElectricity:household),Enumerable.Repeat(1d,12).ToArray(),diagnostics);
            var input=new H5050ScenarioInput(c.SemanticCase=="REAL_SITE"?H5050ScenarioKind.RealSiteClimate:H5050ScenarioKind.RealReferenceClimate,ledger,hz.HeatingEnergyDemandKilowattHours,MonthlyValues<EnergyKWh>.Zero,MonthlyValues<EnergyKWh>.Zero,household,area,false,"B12P conditional upstream HEB and PV partition");
            var scenario=new H5050ScenarioCalculator().Calculate(input,c.Table==57?H5050MonthlyConversionFactorCatalog.Resolve:null);
            var pv=scenario.PhotovoltaicAllocation??throw new InvalidOperationException("B12P PV partition absent");
            b5=new {Prior=b5,B12P=new {StatutoryAdmission=false,Area=area,MonthlyFactorsSourceClosed=c.Table!=57,Diagnostics=diagnostics.Select(d=>d.Code).ToArray(),pv.SourceClosed,pv.SourceNote,pv.MaximumCoverageFraction,pv.BatteryDispatchSourceClosed,HEB=monthlyHeb,HH=household.ToArray(),Gross=pv.GrossTotal.ToArray(),GrossKomp=pv.GrossCompensation.ToArray(),GrossSolG=pv.GrossSolargebot.ToArray(),GrossOpt=pv.GrossOptimization.ToArray(),Net=pv.NetPhotovoltaicTotal.ToArray(),NetKomp=pv.NetPhotovoltaicCompensation.ToArray(),Export=pv.Export.ToArray(),EEB=scenario.FinalEnergyDemand.ToArray(),PEB=scenario.PrimaryEnergyDemand.ToArray(),PEBnr=scenario.PrimaryEnergyNonRenewable.ToArray(),PEBr=scenario.PrimaryEnergyRenewable.ToArray(),CO2=scenario.CarbonDioxideEquivalentKilograms.ToArray(),Flows=ledger.Flows.Select(f=>new {Use=f.Use.ToString(),Carrier=f.Carrier.ToString(),f.IsExport,Energy=f.EnergyKilowattHours.ToArray()}).ToArray()}};
        }
        return new ExecutionResult(true,candidateMode=="default"?"EXECUTED_PRODUCTION":"EXECUTED_DIAGNOSTIC",annual,codes,hz.Readiness.OpenFindings.ToArray(),hz.AnnualHeatingTechnologyEnergyDemandKilowattHours/area,monthlyHeb,gas,ServiceTrace:service,B5Trace:b5);
    }
    catch(Exception ex)
    {
        var code=Environment.GetEnvironmentVariable("E5D5B11D_REFERENCE") is "1" or "capacity-control" or "cross-class" && ex.Message.Contains(H5056HeatPumpRuntimeCalculator.SharedCapacityError,StringComparison.Ordinal) ? H5056HeatPumpRuntimeCalculator.SharedCapacityError : ExtractCode(ex.Message);
        if (ref7Actual || (Environment.GetEnvironmentVariable("E5D5B12E_REFERENCE") ?? "off").StartsWith("gas-") || (Environment.GetEnvironmentVariable("E5D5B12F_MODE") ?? "off") != "off" || (Environment.GetEnvironmentVariable("E5D5B11G_MODE") ?? "off") != "off" || (Ref6iServiceOperators.Setting("E5D5B9_MODE") ?? "off") != "off" || Environment.GetEnvironmentVariable("E5D5B10D_ANNEX") == "1" || Environment.GetEnvironmentVariable("E5D5B11D_REFERENCE") is "1" or "capacity-control" or "cross-class") Console.Error.WriteLine(c.Id+": "+ex);
        return new ExecutionResult(false,"BLOCKED_OR_EXCEPTION",null,string.IsNullOrWhiteSpace(code)?Array.Empty<string>():new[]{code},Array.Empty<string>());
    }
}
static void Ref8dProjectTests(string root,CaseManifest manifest,bool national=false)
{
    int count=0;
    void Check(bool ok,string label){if(!ok)throw new InvalidOperationException("REF8D test: "+label); count++;}
    void Near(double a,double b,string label)=>Check(Math.Abs(a-b)<1e-5,label+" "+a+" != "+b);
    var c=manifest.Cases.Single(x=>x.Table==30 && x.SemanticCase=="REAL_REFERENCE");
    var project=ResolveLocation(EawJson.DeserializeProject(File.ReadAllText(Path.Combine(root,"validation","B8110_6_2_2025","execution","projects",c.Fixture,c.ProjectFile!)))) with {ExternalBalanceTransfers=ExternalBalanceTransfers.Empty};
    var zone=project.UseZones.Single();
    var days=Enumerable.Range(1,12).Select(m=>(double)DateTime.DaysInMonth(2025,m)).ToArray();
    var plant=new H5056AnnexCProjectPlant("EXCH",150,"DHW",90,
        new("HEATING-CIRC",.12,days.Select(d=>12*d).ToArray(),"Synthetic declared heating calendar"),
        new("CIRC-PUMP",.08,days.Select(d=>24*d).ToArray(),"Synthetic continuous circulation"),
        new("CHARGE-PUMP",.10,days.Select(d=>6*d).ToArray(),"Synthetic declared charging calendar"),"Synthetic REF8D project equipment; not measured");
    var row=new H5056DhwLossInput(H5056DhwFittingType.SingleLever,H5056DhwAccountingType.Individual,
        H5056PipeLocation.Unconditioned,H5056PipeInsulationRatio.ThreeThirds,true,
        H5056PipeLocation.Conditioned,H5056PipeInsulationRatio.ThreeThirds,true,
        true,H5056DhwBranchMaterial.Plastic,H5056DhwUsageCategory.ResidentialHospitalityHospitalCare,
        H5056DhwStorageType.IndirectPost1994,false,false,true,H5056PipeLocation.Conditioned,1,null,false,false,
        "REF8D synthetic independent project geometry") { ProjectDeclaredAndValidated=true, DistributionLengthMetres=40,
        RiserLengthMetres=30,CirculationDistributionLengthMetres=38,CirculationRiserLengthMetres=28,BranchLengthMetres=80,StorageVolumeLitres=500 };
    var heat=new H5056HeatingDistributionAuthoringDefinition(DistributionLengthMetres:0,RiserLengthMetres:0,BranchLengthMetres:90,
        BranchInsulation:H5056PipeInsulationRatio.ThreeThirds,BranchFittingsInsulated:true,SharedTwoPipeDistribution:true,
        SourceId:"REF8D synthetic heating drawing",DesignFlowTemperatureCelsius:70,DesignReturnTemperatureCelsius:55);
    H5056HeatingDhwDefinition Def(H5056DhwLossInput r,H5056AnnexCProjectPlant p)=>new(zone.Id,H5056HeatingDhwPreset.MfhDistrictHeating,"REF8D synthetic plant") {
        AnnexCProjectPlant=p, DhwTopology=new(r,H5056DhwGeneratorConnection.SharedHeatingGenerator,p.ExchangerId,r.Source),
        HeatingDistributionAuthoring=heat, HeatingEmissionAuthoring=new(H5056RoomControlType.ThermostaticValves,H5056EmitterType.RadiatorOrIndividualHeater,H5056HeatingCostAccountingType.Individual,"REF8D synthetic emitter"),
        StorageTopology=new[]{new H5056StorageTopologyDescriptor(H5056StorageServiceRole.DomesticHotWater,r.StorageType.ToString(),500,r.StorageLocation.ToString(),r.Source){PhysicalStorageId=p.StoreId}}};
    EawCalculationRequest Req(H5056HeatingDhwDefinition d,ClimateBasis basis)=>new(project,basis,Array.Empty<OpaqueSolarGainInput>(),
        EawPreBalanceTransfers.FromCurrentProjectContracts(project,null,null),Array.Empty<EawLightingSystemDefinition>(),new[]{d},
        EawCalculationPolicies.Production(ThermalBridgeCalculationMethod.TemporaryPercentageDefault));
    var physicalResults=new Dictionary<(bool,ClimateBasis),H5056ZoneHeatingDhwSystemResult>();
    foreach(var swap in new[]{false,true}) foreach(var basis in new[]{ClimateBasis.Reference,ClimateBasis.Site})
    {
        var r=swap?row with {DistributionLocation=H5056PipeLocation.Conditioned,RiserLocation=H5056PipeLocation.Unconditioned,StorageLocation=H5056PipeLocation.Unconditioned}:row;
        var run=new At2025EawCalculationOrchestrator().Calculate(Req(Def(r,plant),basis));
        if(run.Exception is not null)throw new InvalidOperationException("REF8D execution failed",run.Exception);
        var z=run.H5056HeatingDhw?.Zones.Single()??throw new InvalidOperationException(string.Join(";",run.Diagnostics.Select(x=>x.Message)));
        physicalResults.Add((swap,basis),z);
        var closure=run.AnnexCProjectClosure??throw new InvalidOperationException("REF8D missing closure");
        var l=z.DhwLosses!;var a=z.AuxiliaryEnergy!;var f=z.FinalBalance!;var tag=(swap?"B":"A")+"-"+basis;
        Check(!closure.StatutoryAdmission && !z.CompleteHeatingEnergyDemandCalculated && run.H5050FinalEnergy is null,"no false statutory admission");
        Check(z.ExecutionProfileId==H5056AnnexCProjectPlant.ProfileId,"profile");
        Check(closure.Iterations.Count>=2 && closure.Iterations.Last().RecoveryResidualKWh<=1e-6 && closure.Iterations.Last().HeatingResidualKWh<=1e-6,"convergence");
        foreach(var it in closure.Iterations)Console.WriteLine(FormattableString.Invariant($"REF8D_ITER,{tag},{it.Pass},{it.RecoveryResidualKWh:R},{it.HeatingResidualKWh:R}"));
        for(int m=0;m<12;m++){
            var h=z.UsefulSpaceHeatingDemandKilowattHours[m];var w=z.UsefulDhwHeatDemandKilowattHours[m];var ret=z.HeatingDistribution!.Months[m].ReturnTemperatureCelsius!.Value;var t=f.ServiceBalanceMonths![m];var ledger=z.Ledger;
            Near(l.MeanPipeTemperatureCelsius[m],(h*ret+w*60)/(h+w),"Annex C temperature");
            Near(l.RecoverableLosses[m],l.EmissionLosses[m]+l.ConditionedDistributionLosses[m]+l.BranchTemperatureChangeLosses[m]+l.ConditionedStorageLosses[m],"Eq21");
            Near(l.DistributionLosses[m],l.ConditionedDistributionLosses[m]+l.UnconditionedDistributionLosses[m]+l.BranchTemperatureChangeLosses[m],"Eq29");
            Near(a.HeatingHydronicDistributionAuxiliary[m],plant.HeatingPump.EnergyKWh(m),"heating circulation pump energy");
            Near(a.DhwDistributionAuxiliary[m],plant.CirculationPump.EnergyKWh(m),"circ energy");
            Near(a.DhwStorageAuxiliary[m],plant.StorageChargingPump.EnergyKWh(m),"charge energy");
            Near(a.DhwHeatExchangerAuxiliary[m],0,"no duplicate exchanger pump");
            Near(ledger.HeatingGenerationLosses[m]+ledger.DhwGenerationLosses[m],.02*(t.RequiredHeating+t.RequiredDhw),"Eq121");
            Near(t.RequiredDhw,w+l.EmissionLosses[m]+l.DistributionLosses[m]+l.StorageLosses[m]-.5*a.DhwDistributionAuxiliary[m],"Eq38");
            Near(z.HeatingEnergyDemandKilowattHours[m],f.HeatingComponentKilowattHours[m]+f.DhwComponentKilowattHours[m]+ledger.AuxiliaryEnergyHeating[m]+ledger.AuxiliaryEnergyDhw[m],"Eq14");
            Near(f.HeatingComponentKilowattHours[m],t.RequiredHeating+ledger.HeatingGenerationLosses[m],"heating purchased heat");
            Near(f.DhwComponentKilowattHours[m],t.RequiredDhw+ledger.DhwGenerationLosses[m],"DHW purchased heat");
            Near(ledger.AuxiliaryEnergyHeating[m]+ledger.AuxiliaryEnergyDhw[m],plant.HeatingPump.EnergyKWh(m)+plant.CirculationPump.EnergyKWh(m)+plant.StorageChargingPump.EnergyKWh(m),"only three declared pumps");
            Near(l.RecoverableLosses[m],run.H5056DhwPreBalance!.Zones.Single().RecoverableDhwLossesKilowattHours[m],"building coupling");
            Console.WriteLine(FormattableString.Invariant($"REF8D_MONTH,{tag},{m+1},{h:R},{w:R},{ret:R},{l.MeanPipeTemperatureCelsius[m]:R},{l.ConditionedDistributionLosses[m]:R},{l.UnconditionedDistributionLosses[m]:R},{l.BranchTemperatureChangeLosses[m]:R},{l.EmissionLosses[m]:R},{l.StorageLosses[m]:R},{l.ConditionedStorageLosses[m]:R},{l.RecoverableLosses[m]:R},{t.RequiredHeating:R},{t.RequiredDhw:R},{ledger.HeatingGenerationLosses[m]:R},{ledger.DhwGenerationLosses[m]:R},{a.HeatingHydronicDistributionAuxiliary[m]:R},{a.DhwDistributionAuxiliary[m]:R},{a.DhwStorageAuxiliary[m]:R},{f.HeatingComponentKilowattHours[m]:R},{f.DhwComponentKilowattHours[m]:R},{ledger.AuxiliaryEnergyHeating[m]:R},{ledger.AuxiliaryEnergyDhw[m]:R},{z.HeatingEnergyDemandKilowattHours[m]:R},{t.SignedHeatTransfer:R},{t.BaseGains:R},{t.HeatingFraction:R},{t.Utilization:R},{ledger.HeatingEmissionLosses[m]:R},{ledger.HeatingDistributionLosses[m]:R},{ledger.HeatingStorageLosses[m]:R},{f.RecoverableHeatingLossesKilowattHours[m]:R}"));
        }
        Console.WriteLine(FormattableString.Invariant($"REF8D_ANNUAL,{tag},{z.UsefulSpaceHeatingDemandKilowattHours.AnnualSum:R},{z.UsefulDhwHeatDemandKilowattHours.AnnualSum:R},{l.RecoverableLosses.AnnualSum:R},{f.HeatingComponentKilowattHours.AnnualSum:R},{f.DhwComponentKilowattHours.AnnualSum:R},{a.TotalSection13Auxiliary.AnnualSum:R},{z.AnnualHeatingEnergyDemandKilowattHours:R},{closure.Iterations.Count}"));
    }
    foreach(var bad in new[]{plant with {InstalledExchangerKw=1,InstalledDhwChargingKw=1},plant with {HeatingPump=plant.HeatingPump with {PhysicalId=plant.StoreId}},plant with {CirculationPump=plant.CirculationPump with {MonthlyHours=days}},plant with {StorageChargingPump=plant.StorageChargingPump with {MonthlyHours=new double[12]}}})
    {var run=new At2025EawCalculationOrchestrator().Calculate(Req(Def(row,bad),ClimateBasis.Reference));Check(run.Exception is not null && run.AnnexCProjectClosure is null && run.H5050FinalEnergy is null,"invalid plant rejected");}
    Console.WriteLine($"REF8D project checks {count}/{count}");
    if(!national)return;
    count=0;
    foreach(var swap in new[]{false,true})
    foreach(var supply in Enum.GetValues<H5056DistrictSupplyClass>())
    foreach(var start in new[]{ClimateBasis.Reference,ClimateBasis.Site})
    {
        var r=swap?row with {DistributionLocation=H5056PipeLocation.Conditioned,RiserLocation=H5056PipeLocation.Unconditioned,StorageLocation=H5056PipeLocation.Unconditioned}:row;
        var declared=plant with {NationalSupplyClass=supply,NationalSupplyEvidenceId="Synthetic REF8E supplier class declaration"};
        var run=new At2025EawCalculationOrchestrator().Calculate(Req(Def(r,declared),start));
        if(run.Exception is not null)throw new InvalidOperationException("REF8E execution failed",run.Exception);
        var h=run.H5050FinalEnergy??throw new InvalidOperationException("REF8E missing actual national pair");
        Check(h.Scenarios.Count==2 && h.Scenarios.Select(x=>x.Scenario).SequenceEqual(new[]{H5050ScenarioKind.RealReferenceClimate,H5050ScenarioKind.RealSiteClimate}),"two distinct actual states only");
        Check(!h.SourceSurfaceClosed && !h.H5050_2NumericallyAccepted && h.Requirements.Count==0 && h.Scenarios.All(x=>!x.IsComplete),"no false normative admission or fGEE");
        Check(run.AnnexCProjectClosure is {StatutoryAdmission:false} && !run.H5056HeatingDhw!.CompleteHeatingEnergyDemandCalculated,"no promotion of H5056");
        var carrier=supply switch {H5056DistrictSupplyClass.NonRenewable=>H5050EnergyCarrier.DistrictHeatNonRenewable,H5056DistrictSupplyClass.Renewable=>H5050EnergyCarrier.DistrictHeatRenewable,_=>H5050EnergyCarrier.DistrictHeatChp};
        // Independent expected constant factors for the three declared test classes;
        // no solver output or validation target determines the conversion parameters.
        var (pt,pn,pr,co)=supply switch {H5056DistrictSupplyClass.NonRenewable=>(1.19,.80,.39,.118),H5056DistrictSupplyClass.Renewable=>(1.27,.07,1.20,.025),_=>(.71,.05,.66,.022)};
        foreach(var state in h.Scenarios)
        {
            var basis=state.Scenario==H5050ScenarioKind.RealReferenceClimate?ClimateBasis.Reference:ClimateBasis.Site;
            var original=physicalResults[(swap,basis)];var f=original.FinalBalance!;
            var area=project.Building.ConditionedGrossFloorAreaSquareMetres;
            Check(state.Ledger.Flows.Count==4 && state.Ledger.Flows.All(x=>!x.IsExport),"exactly four exclusive carrier rows");
            Check(state.Ledger.Flows.Where(x=>x.Carrier==carrier).All(x=>x.SourceId.Contains(declared.NationalSupplyEvidenceId!,StringComparison.Ordinal)),"declared carrier provenance");
            var p=run.Request.Project.UseZones.Single().ResolveUsageProfile(new At2025UsageProfileService(new At2025ClimateDataRepository()));
            for(int m=0;m<12;m++)
            {
                double Get(H5050EnergyUse use,H5050EnergyCarrier c)=>state.Ledger.Flows.Single(x=>x.Use==use && x.Carrier==c).EnergyKilowattHours[m];
                var spaceHeat=Get(H5050EnergyUse.SpaceHeating,carrier);var dhw=Get(H5050EnergyUse.DomesticHotWater,carrier);
                var aux=Get(H5050EnergyUse.HeatingAuxiliary,H5050EnergyCarrier.Electricity);var hh=Get(H5050EnergyUse.HouseholdElectricity,H5050EnergyCarrier.Electricity);
                var expectedHousehold=p.InternalGainsHeatingWattsPerSquareMetre*p.EquipmentGainFraction*area*days[m]*24/1000;
                var fw=spaceHeat+dhw;var el=aux+hh;
                Near(spaceHeat,f.HeatingComponentKilowattHours[m],"unchanged space heat carrier");
                Near(dhw,f.DhwComponentKilowattHours[m],"unchanged DHW carrier");
                Near(aux,plant.HeatingPump.EnergyKWh(m)+plant.CirculationPump.EnergyKWh(m)+plant.StorageChargingPump.EnergyKWh(m),"exclusive pumps");
                Near(hh,expectedHousehold,"HHSB from profile");
                Near(state.HeatingEnergyDemand[m],original.HeatingEnergyDemandKilowattHours[m],"unchanged HEB");
                Near(state.BuildingDemandState!.RawHeatingDemand[m],original.UsefulSpaceHeatingDemandKilowattHours[m],"independent climate HWB");
                Near(state.FinalEnergyDemand[m],fw+el,"EEB");
                Near(state.PrimaryEnergyDemand[m],fw*pt+el*1.43,"PEB");
                Near(state.PrimaryEnergyNonRenewable[m],fw*pn+el*.43,"PEB nonrenewable");
                Near(state.PrimaryEnergyRenewable[m],fw*pr+el,"PEB renewable");
                Near(state.CarbonDioxideEquivalentKilograms[m],fw*co+el*.074,"CO2");
                Console.WriteLine(FormattableString.Invariant($"REF8E_MONTH,{(swap?"B":"A")},{supply},{start},{basis},{m+1},{spaceHeat:R},{dhw:R},{aux:R},{hh:R},{state.HeatingEnergyDemand[m]:R},{state.FinalEnergyDemand[m]:R},{state.PrimaryEnergyDemand[m]:R},{state.PrimaryEnergyNonRenewable[m]:R},{state.PrimaryEnergyRenewable[m]:R},{state.CarbonDioxideEquivalentKilograms[m]:R}"));
            }
            Console.WriteLine(FormattableString.Invariant($"REF8E_ANNUAL,{(swap?"B":"A")},{supply},{start},{basis},{state.BuildingDemandState!.RawHeatingDemand.AnnualSum:R},{state.HeatingEnergyDemand.AnnualSum:R},{state.HouseholdOrOperationalElectricity.AnnualSum:R},{state.FinalEnergyDemand.AnnualSum:R},{state.PrimaryEnergyDemand.AnnualSum:R},{state.CarbonDioxideEquivalentKilograms.AnnualSum:R}"));
        }
    }
    foreach(var bad in new[]{plant with {NationalSupplyClass=H5056DistrictSupplyClass.Chp},plant with {NationalSupplyEvidenceId="orphan declaration"},plant with {NationalSupplyClass=(H5056DistrictSupplyClass)999,NationalSupplyEvidenceId="invalid class"}})
    {
        var run=new At2025EawCalculationOrchestrator().Calculate(Req(Def(row,bad),ClimateBasis.Reference));
        Check(run.Exception is not null && run.H5050FinalEnergy is null,"invalid district source refused");
    }
    var valid=Req(Def(row,plant with {NationalSupplyClass=H5056DistrictSupplyClass.NonRenewable,NationalSupplyEvidenceId="Synthetic source"}),ClimateBasis.Reference);
    var competing=valid with {ExternalSystemEnergy=new H5050ExternalSystemEnergy(CoolingFinalEnergy:MonthlyValues<EnergyKWh>.Zero)};
    var rejected=new At2025EawCalculationOrchestrator().Calculate(competing);
    Check(rejected.Exception is not null && rejected.H5050FinalEnergy is null,"competing national transfer refused");
    Console.WriteLine($"REF8E national checks {count}/{count}");
}

static EawProject ResolveLocation(EawProject project)
{
    if (project.Location.CadastralCommunityNumber.HasValue) return project;
    var repo=new At2025ClimateDataRepository();
    var matches=repo.FindLocationsByName(project.Location.Municipality)
        .Where(x=>project.Location.ElevationMetres>=x.ElevationMinimumMetres && project.Location.ElevationMetres<=x.ElevationMaximumMetres).ToArray();
    if (matches.Length!=1) throw new InvalidOperationException($"EAW-PH510-KGNR: municipality/elevation resolution matches={matches.Length} for {project.Location.Municipality}/{project.Location.ElevationMetres}m.");
    return project with {Location=project.Location with {CadastralCommunityNumber=matches[0].CadastralCommunityNumber}};
}
static string ExtractCode(string s)
{
    var i=s.IndexOf("EAW-",StringComparison.Ordinal); if(i<0)return ""; var e=s.IndexOfAny(new[]{':',' ',';'},i); return e<0?s[i..]:s[i..e];
}
static void WriteCsv(string path,IReadOnlyList<CaseResult> rows)
{
    using var w=new StreamWriter(path); w.WriteLine("id,table,page,family,fall,semantic_case,preset,fixture,official_annual_specific,actual_annual_specific,annual_delta,classification,execution_state,production_execution_allowed,source_open_findings,runtime_open_findings,diagnostic_codes,reason,oracle_status,actual_annual_specific_hteb,monthly_oracle_id,monthly_max_delta_kwh,monthly_pass");
    foreach(var x in rows) w.WriteLine(string.Join(',',Csv(x.Id),x.Table,x.Page,Csv(x.Family),x.Fall,Csv(x.SemanticCase),Csv(x.Preset),Csv(x.Fixture),F(x.OfficialAnnualSpecificKWhM2a),F(x.ActualAnnualSpecificKWhM2a),F(x.AnnualDeltaKWhM2a),Csv(x.Classification),Csv(x.ExecutionState),x.ProductionExecutionAllowed.ToString().ToLowerInvariant(),Csv(string.Join(";",x.SourceOpenFindings)),Csv(string.Join(";",x.RuntimeOpenFindings)),Csv(string.Join(";",x.DiagnosticCodes)),Csv(x.Reason),Csv(x.OracleStatus),F(x.ActualAnnualSpecificHtebKWhM2a),Csv(x.MonthlyOracleId),F(x.MonthlyMaxDeltaKWh),x.MonthlyPass?.ToString()??""));
}
static string F(double? v)=>v.HasValue?v.Value.ToString("G17",System.Globalization.CultureInfo.InvariantCulture):"";
static string Csv(string? s)=>"\""+(s??"").Replace("\"","\"\"")+"\"";
static JsonSerializerOptions JsonOptions()=>new(){PropertyNamingPolicy=JsonNamingPolicy.CamelCase, TypeInfoResolver=global::IVANCALC.Eaw.Core.Serialization.LegacyWireNames.CamelCaseResolver(),WriteIndented=true};
// Diagnostic receipt from the existing C# climate operator, independent of the oracle.
static object BuildB11BClimateReceipt(ClimateResult climate, EawProject project)
{
    var site = new At2025ClimateService(new At2025ClimateDataRepository()).Resolve(new ClimateServiceRequest(ClimateBasis.Site,project.Location.CadastralCommunityNumber,project.Location.ElevationMetres,Array.Empty<SurfaceOrientation>()));
    var year = B8110_5SemiSyntheticTemperatureCalculator.Materialize(climate.MonthlyOutdoorTemperatureCelsius.ToArray(),site.MonthlyDailyTemperatureAmplitudeKelvin!.ToArray(),site.MonthlyTemperatureAmplitudeKelvin!.ToArray());
    return new { project.Location.ElevationMetres, site.ClimateRegionCode, Months=year.Months.Select(m=>new {
        m.MonthNumber, m.LinearSlopeKelvinPerDay, m.FirstDayLinearBaseTemperatureCelsius, m.ModifiedMonthlyAmplitudeKelvin,
        Daily=m.DailyMeanOutdoorTemperatureCelsius,
        Hourly=m.DailyMeanOutdoorTemperatureCelsius.SelectMany(t=>Enumerable.Range(1,24).Select(h=>B8110_5SemiSyntheticTemperatureCalculator.HourlyMeanOutdoorTemperatureCelsius(t,m.DailyAmplitudeKelvin,h))).ToArray()
    }).ToArray() };
}

static string FindRoot(){var d=new DirectoryInfo(AppContext.BaseDirectory);while(d is not null){if(File.Exists(Path.Combine(d.FullName,"Directory.Build.props"))&&Directory.Exists(Path.Combine(d.FullName,"validation")))return d.FullName;d=d.Parent;}throw new DirectoryNotFoundException();}
sealed record CaseManifest(string SchemaVersion,string Release,int Count,IReadOnlyList<CaseDefinition> Cases);
sealed record CaseDefinition(string Id,int Table,int Page,string Family,string Title,int Fall,string SemanticCase,double OfficialAnnualSpecificKWhM2a,string Fixture,string? ProjectFile,string Preset,int MonthlyCells,string OracleStatus);
sealed record SourceAssessment(bool HasGap,bool HasConflict,bool ExecutionAllowed,string[] OpenFindings,string Reason);
sealed record ExecutionResult(bool Success,string State,double? Actual,string[] DiagnosticCodes,string[] RuntimeOpenFindings,double? ActualHteb=null,double[]? MonthlyHeb=null,object? GasTrace=null,object? MaximumTrace=null,object? ServiceTrace=null,object? B5Trace=null);
sealed record CaseResult(string Id,int Table,int Page,string Family,int Fall,string SemanticCase,string Preset,string Fixture,double OfficialAnnualSpecificKWhM2a,double? ActualAnnualSpecificKWhM2a,double? AnnualDeltaKWhM2a,string Classification,string ExecutionState,bool ProductionExecutionAllowed,string[] SourceOpenFindings,string[] RuntimeOpenFindings,string[] DiagnosticCodes,string Reason,string OracleStatus,double? ActualAnnualSpecificHtebKWhM2a,string? MonthlyOracleId,double? MonthlyMaxDeltaKWh,bool? MonthlyPass);
sealed record FinalReport(string SchemaVersion,string Release,DateTimeOffset GeneratedUtc,int OfficialVectorCount,int ExecutedProductionVectors,int SourceExactPassCount,IReadOnlyDictionary<string,int> ClassificationCounts,IReadOnlyList<CaseResult> Cases,string ClaimBoundary);

sealed record MonthlyOracleCorpus(IReadOnlyList<MonthlyOracleTable> ResultTables);
sealed record MonthlyOracleTable(int TableNumber,int Page,double GrossFloorAreaM2,IReadOnlyList<MonthlyOracleCase> Vectors);
sealed record MonthlyCell(string Id,int Table,int Fall,string SemanticCase,int Month,double ExpectedHebKWh,double? ActualHebKWh,double? DeltaKWh,bool? NumericPass,string ExecutionState);
sealed record MonthlyOracleCase(int Fall,string SemanticCase,double AnnualSpecificHEBKWhM2a,double[] MonthlyHEBKWh);
