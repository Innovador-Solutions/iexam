// TypeScript mirrors of the staff Api contracts (camelCase JSON).

export interface Session {
  userId: string;
  name: string;
  boardScope: boolean;
  institutions: string[];
  permissions: string[];
}

// ---- Auth / MFA ----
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
export interface MfaEnableResponse {
  status: string;
  recoveryCodes: string[];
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
  courseVersionPublicId: string | null;
  courseLabel: string | null;
  version: PaperVersionSummary | null;
}

// ---- Paper authoring ----
export type ExamType = 0 | 1 | 2; // Modular, SemesterEnd, Comprehensive
export type PaperMode = 0 | 1; // Fixed, Pool
export type OrderingMode = 0 | 1 | 2; // FullShuffle, SectionedShuffle, Fixed
export type MultiAnswerPolicy = 0 | 1 | 2; // AllOrNothing, PartialNoWrong, PartialWithPenalty

export interface CourseVersionRow {
  publicId: string;
  courseCode: string;
  courseTitle: string;
  versionNo: number;
  status: string;
  semesterCount: number;
}

export interface SemesterRow {
  publicId: string;
  number: number;
  title: string;
  passingPercent: number;
}

export interface SemesterSubjectRow {
  publicId: string;
  code: string;
  title: string;
  maxMarks: number;
  passingMarks: number;
  weightage: number;
  displayOrder: number;
}

export interface CreatePaperInput {
  code: string;
  title: string;
  examType: ExamType;
  courseVersionPublicId: string;
}

export interface PaperSubjectInput {
  subjectPublicId: string;
  questionPercent: number;
  marksPercent: number;
  minPassPercent?: number;
  displayOrder: number;
}

export interface PaperRuleInput {
  subjectPublicId: string;
  difficulty: Difficulty;
  questionCount: number;
  marksPerQuestion: number;
  negativeMarksPerQuestion: number;
}

export interface ConfigurePaperInput {
  paperMode: PaperMode;
  totalQuestions: number;
  totalMarks: number;
  passingPercent: number;
  comprehensivePassPercent?: number;
  durationMinutes: number;
  multiAnswerPolicy: MultiAnswerPolicy;
  negativeMarking: boolean;
  orderingMode: OrderingMode;
  shuffleOptions: boolean;
  allowBackNavigation: boolean;
  semesterPublicIds: string[];
  subjects: PaperSubjectInput[];
  rules: PaperRuleInput[];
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

// ---- Exam operations (credentials / admit cards / attendance) ----
export interface OperationsRow {
  registrationPublicId: string;
  studentNo: string;
  fullName: string;
  registrationStatus: string;
  attemptNo: number;
  credentialIssued: boolean;
  credentialRetrievable: boolean;
  credentialExpiresUtc: string | null;
  admitCardIssued: boolean;
  admitCardPublicId: string | null;
  attendanceStatus: string; // NotMarked | Present | Absent | Disqualified
}

export interface IssuedCredentialResult {
  registrationPublicId: string;
  password: string;
  expiresUtc: string;
}

// ---- Live exam control ----
export interface LiveCandidateRow {
  registrationPublicId: string;
  attemptPublicId: string | null;
  studentNo: string;
  fullName: string;
  institutionName: string;
  attemptStatus: string; // NotStarted | InProgress | Submitted | AutoSubmitted | Terminated | Scored | Reopened
  startedAtUtc: string | null;
  deadlineUtc: string | null;
  submittedAtUtc: string | null;
  attendanceStatus: string;
}

export interface AttemptControlResult {
  attemptPublicId: string;
  status: string;
  deadlineUtc: string | null;
}

export interface IncidentRow {
  id: number;
  occurredAtUtc: string;
  actorId: number | null;
  actorRole: string | null;
  type: string | null;
  description: string | null;
  attemptPublicId: string | null;
  registrationPublicId: string | null;
}

export interface RaiseIncidentInput {
  attemptPublicId?: string;
  registrationPublicId?: string;
  type: string;
  description: string;
}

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

// ---- Administration: users & roles ----
export interface RoleDto {
  publicId: string;
  code: string;
  name: string;
  level: string;
  isSystem: boolean;
  permissionCount: number;
}

export interface UserRoleDto {
  publicId: string;
  roleCode: string;
  roleName: string;
  scopeType: string;
  institutionPublicId: string | null;
  institutionName: string | null;
}

export interface StaffUserDto {
  id: number;
  userName: string;
  fullName: string;
  email: string | null;
  status: string;
  institutionPublicId: string | null;
  institutionName: string | null;
  roles: UserRoleDto[];
}

export interface CreateUserInput {
  userName: string;
  fullName: string;
  email?: string;
  password: string;
  institutionPublicId?: string;
  designation?: string;
}

export interface AssignRoleInput {
  rolePublicId: string;
  scopeType: "Board" | "Institution";
  institutionPublicId?: string;
}

// ---- Administration: academic master data ----
export type QualificationType = 0 | 1 | 2 | 3; // Certificate, Diploma, AdvancedDiploma, Other

export interface CourseRow {
  publicId: string;
  code: string;
  title: string;
  status: string;
}

export interface CourseVersionDetailRow {
  publicId: string;
  versionNo: number;
  status: string;
  effectiveFrom: string;
  semesterCount: number;
}

export interface CreateCourseInput {
  code: string;
  title: string;
  description?: string;
  qualificationType: QualificationType;
}

export interface CreateCourseVersionInput {
  versionNo: number;
  effectiveFrom: string; // yyyy-mm-dd
  semesterCount: number;
}

export interface CreateSemesterInput {
  number: number;
  title: string;
  passingPercent: number;
}

export interface CreateSubjectInput {
  code: string;
  title: string;
  maxMarks: number;
  passingMarks: number;
}

export interface MapSubjectInput {
  subjectPublicId: string;
  weightage: number;
  isExamEligible: boolean;
  displayOrder: number;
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
  institutionPublicId: string | null;
}

// ---- Institution-side data entry: students, enrollments, documents ----
export type Gender = 0 | 1 | 2; // Male, Female, Other
export type MatricDocType = 0 | 1; // Marksheet, PassCertificate

export interface CreateStudentInput {
  institutionPublicId: string;
  campusPublicId: string;
  fullName: string;
  fatherName?: string;
  dateOfBirth?: string; // yyyy-mm-dd
  cnic?: string;
  email?: string;
  mobile?: string;
}

export interface EnrollmentRow {
  publicId: string;
  enrollmentNo: string;
  status: string;
  studentNo: string | null;
  fullName: string | null;
  courseLabel: string | null;
}

export interface CreateEnrollmentInput {
  studentPublicId: string;
  courseVersionPublicId: string;
}

export interface ExtractedField {
  name: string;
  value: string | null;
  confidence: number;
}

export interface DocExtractionResult {
  provider: string;
  modelVersion: string | null;
  minConfidence: number;
  fields: ExtractedField[];
}

// ---- Organization edits ----
export interface UpdateInstitutionInput {
  name: string;
  contactEmail?: string;
  contactPhone?: string;
  address?: string;
}

export interface UpdateCampusInput {
  name: string;
  address?: string;
}

export interface UpdateVenueInput {
  name: string;
  capacity?: number;
  address?: string;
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
