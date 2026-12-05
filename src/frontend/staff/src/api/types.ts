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

// ---- Question bank ----
export type QuestionType = 0 | 1 | 2; // TrueFalse, SingleChoice, MultipleChoice
export type Difficulty = 0 | 1 | 2 | 3; // Easy, Medium, Difficult, Expert

export interface SubjectRow {
  publicId: string;
  code: string;
  title: string;
  maxMarks: number;
  passingMarks: number;
}

export interface QuestionRow {
  publicId: string;
  code: string;
  status: string;
  type: QuestionType | null;
  text: string | null;
  difficulty: Difficulty | null;
  marks: number | null;
  subjectCode: string | null;
}

export interface QuestionOptionInput {
  label: string;
  text: string;
  isCorrect: boolean;
}

export interface CreateQuestionInput {
  code: string;
  type: QuestionType;
  text: string;
  difficulty: Difficulty;
  marks: number;
  negativeMarks: number;
  explanation?: string;
  options: QuestionOptionInput[];
}

// ---- Papers ----
export interface PaperVersionSummary {
  publicId: string;
  versionNo: number;
  status: string;
  mode: string;
  totalQuestions: number;
  totalMarks: number;
  durationMinutes: number;
  passingPercent: number;
}

export interface PaperRow {
  publicId: string;
  code: string;
  title: string;
  examType: string;
  version: PaperVersionSummary | null;
}

export interface SubjectDistribution {
  subjectId: number;
  expectedQuestions: number;
  ruleQuestions: number;
  ruleMarks: number;
}

export interface PaperValidation {
  isValid: boolean;
  problems: string[];
  distribution: SubjectDistribution[];
}

export type ReviewAction = "Approve" | "Reject" | "Return";

// ---- Scheduling ----
export interface VenueRow {
  publicId: string;
  code: string;
  name: string;
  capacity: number | null;
  status: string;
}

export interface SittingRow {
  publicId: string;
  venueCode: string | null;
  venueName: string | null;
  startsUtc: string;
  lastStartUtc: string;
  capacity: number | null;
}

export interface AddSittingInput {
  examVenuePublicId: string;
  startsUtc: string;
  lastStartUtc: string;
  capacity?: number;
}

// ---- Registrations ----
export interface StudentRow {
  publicId: string;
  studentNo: string;
  fullName: string;
  status: string;
}

export interface RegistrationRow {
  publicId: string;
  studentNo: string;
  fullName: string;
  status: string;
  attemptNo: number;
  rejectionReason: string | null;
}

// ---- Organization ----
export interface Paged<T> {
  items: T[];
  page: number;
  pageSize: number;
  total: number;
}

export interface InstitutionDto {
  publicId: string;
  code: string;
  name: string;
  status: string;
}

export interface CampusDto {
  publicId: string;
  code: string;
  name: string;
  status: string;
}

export interface CreateInstitutionInput {
  code: string;
  name: string;
  contactEmail?: string;
  contactPhone?: string;
  address?: string;
}

export interface CreateCampusInput {
  institutionPublicId: string;
  code: string;
  name: string;
  address?: string;
}

export interface CreateVenueInput {
  code: string;
  name: string;
  campusPublicId?: string;
  capacity?: number;
  address?: string;
}
