// TypeScript mirrors of the staff Api contracts (camelCase JSON).

export interface Session {
  userId: string;
  name: string;
  boardScope: boolean;
  institutions: string[];
  permissions: string[];
}

export interface ExaminationRow {
  publicId: string;
  code: string;
  title: string;
  kind: string;
  status: string;
  statusCode: number;
  registrationOpensUtc: string;
  registrationClosesUtc: string;
  windowOpensUtc: string;
  windowClosesUtc: string;
  resultReleasePolicy: string;
}

export interface ExamLiveRow {
  examPublicId: string;
  code: string;
  title: string;
  status: number;
  windowOpensUtc: string;
  windowClosesUtc: string;
  registered: number;
  notStarted: number;
  inProgress: number;
  submitted: number;
  autoSubmitted: number;
  disqualified: number;
  scored: number;
}

export interface GradeCount {
  grade: string;
  count: number;
}

export interface ResultsSummary {
  examPublicId: string;
  total: number;
  pass: number;
  fail: number;
  absent: number;
  disqualified: number;
  withheld: number;
  released: number;
  pending: number;
  averagePercent: number | null;
  highestPercent: number | null;
  lowestPercent: number | null;
  grades: GradeCount[];
}

export interface SystemHealth {
  outboxPending: number;
  outboxStuck: number;
  notificationsPending: number;
  notificationsFailed: number;
  scoringBacklog: number;
  unsweptExpired: number;
  asOfUtc: string;
}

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
  institutionId?: number;
  fromUtc?: string;
  toUtc?: string;
  skip?: number;
  take?: number;
}
