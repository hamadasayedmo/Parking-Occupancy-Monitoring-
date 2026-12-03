// TypeScript mirror of the backend DTOs
// (ParksolOccupancy.Application/Contracts/*.cs and Domain/Models/OccupancyMetrics.cs).
// JSON is camelCase; enums are serialized as strings; DateTimeOffset as ISO-8601 strings.

export type DataSourceMode = 'Mock' | 'Real';
export type ReservedSpacePolicy = 'ExcludeAndReportSeparately' | 'CountAsOccupiedCapacity';
export type SpaceGroupType = 'SENSORS' | 'COUNTERS' | 'CIRCULATION' | 'CAMERAS';
export type MappingStatus = 'PendingConfirmation' | 'Confirmed' | 'Excluded';
export type SpaceGroupValidationMode = 'RequireConcentratorValidation' | 'Legacy';
export type SpaceGroupValidationStatus =
  | 'Valid'
  | 'CrossFloor'
  | 'ConcentratorNotConfirmed'
  | 'MissingSensorMembership'
  | 'NotApplicable'
  | 'NotMapped';
export type ControllerHealth = 'Available' | 'Inactive' | 'ServiceMode' | 'Unknown';
export type CalculationSource =
  | 'None'
  | 'SensorDetectorsStatus'
  | 'SpaceGroupStatusCounters'
  | 'SpaceGroupStatusCirculation';

export interface SpecialSpaceBreakdown {
  failedCount: number;
  potentiallyFailedCount: number;
  reservedCount: number;
  closedCount: number;
  sleepingCount: number;
  disabledDetectorCount: number;
  inactiveDetectorCount: number;
  totalBufferSpaces: number;
  freeBufferSpaces: number;
  reportedGroupTotalSpaces: number;
  totalDetectorCount: number | null;
}

export interface OccupancyMetrics {
  occupiedSpaces: number;
  availableSpaces: number;
  totalSpaces: number;
  occupancyPercentage: number;
  isOperational: boolean;
  calculationSource: CalculationSource;
  specialSpaces: SpecialSpaceBreakdown;
  diagnosticNotes: string[];
}

export interface SyncStatusSummary {
  dataSourceMode: DataSourceMode;
  isMockData: boolean;
  isConnected: boolean;
  connectionStatus: string;
  syncIntervalSeconds: number;
  isSyncRunning: boolean;
  lastSyncAttemptAtUtc: string | null;
  lastSuccessfulSyncAtUtc: string | null;
  lastSyncError: string | null;
}

export interface ProjectOccupancyCard {
  projectId: string;
  code: string;
  name: string;
  description: string | null;
  location: string | null;
  isActive: boolean;
  floorCount: number;
  confirmedSpaceGroupCount: number;
  occupancy: OccupancyMetrics;
}

export interface OverallDashboard {
  dataSourceMode: DataSourceMode;
  isMockData: boolean;
  reservedSpacePolicy: ReservedSpacePolicy;
  syncStatus: SyncStatusSummary;
  overallOccupancy: OccupancyMetrics;
  projects: ProjectOccupancyCard[];
  totalDiscoveredSpaceGroups: number;
  unmappedSpaceGroupsCount: number;
  pendingConfirmationMappingsCount: number;
  validationMode?: SpaceGroupValidationMode;
  totalDiscoveredConcentrators?: number;
  unmappedConcentratorsCount?: number;
  pendingConcentratorMappingsCount?: number;
}

export interface SpaceGroupValidation {
  status: SpaceGroupValidationStatus;
  concentratorIds: number[];
  reasons: string[];
}

export interface ControllerHealthItem {
  parksolConcentratorId: number;
  description: string | null;
  ipAddress: string | null;
  health: ControllerHealth;
  sensorCount: number;
  mappingStatus: MappingStatus;
}

export interface FloorControllerSummary {
  confirmedControllerCount: number;
  pendingControllerCount: number;
  availableControllerCount: number;
  unavailableControllerCount: number;
  unknownControllerCount: number;
  inventorySensorCount: number;
  sensorsOfflineOrUnknown: number;
  inactiveSensorCount: number;
  uncoveredSensorCount: number;
  isDegraded: boolean;
  controllers: ControllerHealthItem[];
}

export interface MappedSpaceGroupSummary {
  spaceGroupEntityId: string;
  parksolSpaceGroupId: number;
  description: string | null;
  logicalAddress: string | null;
  spaceGroupType: SpaceGroupType;
  activeInParksol: boolean;
  forDeletion: boolean;
  mappingStatus: MappingStatus;
  lastSyncedAtUtc: string;
  occupancy: OccupancyMetrics;
  validation?: SpaceGroupValidation | null;
  includedInTotals?: boolean;
}

export interface FloorOccupancy {
  floorId: string;
  code: string;
  name: string;
  description: string | null;
  displayOrder: number;
  isActive: boolean;
  confirmedSpaceGroupCount: number;
  occupancy: OccupancyMetrics;
  spaceGroups: MappedSpaceGroupSummary[];
  excludedSpaceGroupCount?: number;
  controllers?: FloorControllerSummary | null;
}

export interface ProjectDetailOccupancy {
  projectId: string;
  code: string;
  name: string;
  description: string | null;
  location: string | null;
  isActive: boolean;
  dataSourceMode: DataSourceMode;
  isMockData: boolean;
  reservedSpacePolicy: ReservedSpacePolicy;
  syncStatus: SyncStatusSummary;
  occupancy: OccupancyMetrics;
  floors: FloorOccupancy[];
  validationMode?: SpaceGroupValidationMode;
  controllers?: FloorControllerSummary | null;
}

// ---- Admin / mapping ----

export interface FloorItem {
  id: string;
  parkingProjectId: string;
  code: string;
  name: string;
  description: string | null;
  displayOrder: number;
  isActive: boolean;
}

export interface ProjectWithFloors {
  id: string;
  code: string;
  name: string;
  description: string | null;
  location: string | null;
  isActive: boolean;
  floors: FloorItem[];
}

export interface SaveProjectRequest {
  code: string;
  name: string;
  description?: string | null;
  location?: string | null;
  isActive: boolean;
}

export interface SaveFloorRequest {
  code: string;
  name: string;
  description?: string | null;
  displayOrder: number;
  isActive: boolean;
}

export interface AssignSpaceGroupMappingRequest {
  parkingFloorId: string;
  status: MappingStatus;
  notes?: string | null;
  actorName?: string | null;
}

export interface UpdateMappingStatusRequest {
  status: MappingStatus;
  notes?: string | null;
  actorName?: string | null;
}

export interface SpaceGroupMappingAdminInfo {
  mappingId: string;
  parkingProjectId: string;
  projectCode: string;
  projectName: string;
  parkingFloorId: string;
  floorCode: string;
  floorName: string;
  status: MappingStatus;
  notes: string | null;
  configuredBy: string | null;
  configuredAtUtc: string;
  confirmedBy: string | null;
  confirmedAtUtc: string | null;
}

export interface SensorOverlapConflict {
  firstParksolSpaceGroupId: number;
  firstDescription: string | null;
  secondParksolSpaceGroupId: number;
  secondDescription: string | null;
  overlappingSensorDetectorIds: number[];
}

export interface DiscoveredSpaceGroupAdmin {
  spaceGroupEntityId: string;
  parksolSourceKey: string;
  parksolSpaceGroupId: number;
  description: string | null;
  logicalAddress: string | null;
  spaceGroupType: SpaceGroupType;
  active: boolean;
  configured: boolean | null;
  forDeletion: boolean | null;
  reportedTotalSpaces: number;
  discoveredSensorCount: number;
  dataSourceMode: DataSourceMode;
  lastSyncedAtUtc: string;
  mapping: SpaceGroupMappingAdminInfo | null;
  previewOccupancy: OccupancyMetrics;
  sensorOverlaps: SensorOverlapConflict[];
}

export interface SyncTriggerResult {
  syncLogId: string | null;
  executed: boolean;
  wasAlreadyRunning: boolean;
  succeeded: boolean;
  dataSourceMode: DataSourceMode;
  spaceGroupsProcessed: number;
  startedAtUtc: string | null;
  completedAtUtc: string | null;
  errorMessage: string | null;
}

/** RFC 7807 problem details as returned by the backend's global exception handler. */
export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
}
