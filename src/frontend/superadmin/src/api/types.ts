// --- Auth / session ---
export type LoginStatus = "ok" | "mfa_required" | "mfa_setup_required";

export interface LoginResponse {
  status: LoginStatus;
  ticket?: string;
}

export interface MfaSetupResponse {
  sharedKey: string;
  authenticatorUri: string;
  ticket: string;
}

export interface AdminSession {
  publicId: string;
  userName: string;
  email: string;
  fullName: string;
  isBreakGlass: boolean;
  mfaEnabled: boolean;
  lastLoginAtUtc: string | null;
}

// --- Overview ---
export interface Overview {
  institutions: { total: number; active: number; suspended: number };
  examinations: number;
  students: number;
  administrators: number;
}

// --- Administrators ---
export type AdminStatus = "Active" | "Disabled";

export interface AdminRow {
  publicId: string;
  userName: string;
  email: string;
  fullName: string;
  status: AdminStatus;
  mfaEnabled: boolean;
  isBreakGlass: boolean;
  lastLoginAtUtc: string | null;
  createdAtUtc: string;
}

export interface CreateAdminInput {
  userName: string;
  email: string;
  fullName: string;
  password: string;
  stepUpCode: string;
}

// --- Institutions ---
export type InstitutionStatus = "Active" | "Suspended" | "Closed";

export interface InstitutionRow {
  publicId: string;
  code: string;
  name: string;
  status: InstitutionStatus;
  contactEmail: string | null;
  contactPhone: string | null;
  campusCount: number;
  createdAtUtc: string;
}

// --- Audit ---
export interface AuditRow {
  id: number;
  occurredAtUtc: string;
  actorType: string;
  actorId: number | null;
  actorRole: string | null;
  institutionId: number | null;
  action: string;
  entityType: string;
  entityPublicId: string | null;
  reason: string | null;
  hasDetail: boolean;
}

export interface AuditDetail extends AuditRow {
  beforeJson: string | null;
  afterJson: string | null;
  ipAddress: string | null;
  userAgent: string | null;
  correlationId: string | null;
  prevHash: string | null;
  hash: string | null;
}

export interface AuditQuery {
  entityType?: string;
  action?: string;
  fromUtc?: string;
  toUtc?: string;
  skip?: number;
  take?: number;
}

export interface AuditVerifyResult {
  intact: boolean;
  checked: number;
  brokenAtId: number | null;
  kind: string | null;
  detail: string | null;
  truncated: boolean;
}
