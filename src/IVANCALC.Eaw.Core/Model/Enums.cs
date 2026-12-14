namespace IVANCALC.Eaw.Core.Model;

public enum BuildingCategory { SingleFamilyHouse, MultiFamilyHouse, NonResidentialBuilding }
public enum AssessmentType { NewBuilding, MajorRenovation, ExistingBuilding }
public enum ClimateRegion { West, NorthFoehn, North, AlpineCentral, SouthernBasins, SouthEastSouth, SouthEastNorth }
public enum BoundaryType { OutdoorAir, Ground, UnconditionedSpace, ConditionedAdjacentZone, ConditionedAdjacentBuilding }
public enum ConstructionMassClass { Light, Medium, Heavy, ExplicitHeatCapacity }
public enum VentilationMode { Natural, Mechanical, Mixed }
public enum EvidenceType { UserDeclared, DesignValue, Measured, AccreditedTestReport, NormativeDefault }
public enum ShadingControlMode { None, Fixed, NormativeAutomatic, NormativePrecautionaryManual, NormativeReactiveManual, UserDefinedSchedule }
public enum InputDocumentKind { Drawing, Calculation, ProductData, TestReport, MeasurementProtocol, Survey, Other }

/// <summary>Permitted B 8110-6-1 basis for the reference floor area BF.</summary>
public enum ReferenceFloorAreaBasis { GrossFloorAreaFactor, ConditionedNetFloorArea }
