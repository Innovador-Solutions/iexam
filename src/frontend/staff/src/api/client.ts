import type {
  AuditDetail,
  AuditQuery,
  AuditRow,
  AssignRoleInput,
  CampusDto,
  ConfigurePaperInput,
  CourseRow,
  CourseVersionDetailRow,
  CourseVersionRow,
  CreateCampusInput,
  CreateCourseInput,
  CreateCourseVersionInput,
  CreateInstitutionInput,
  CreatePaperInput,
  CreateQuestionInput,
  CreateSemesterInput,
  CreateSubjectInput,
  CreateStudentInput,
  CreateEnrollmentInput,
  CreateVenueInput,
  DocExtractionResult,
  EnrollmentRow,
  LoginResponse,
  MfaEnableResponse,
  MfaSetupResponse,
  MatricDocType,
  MapSubjectInput,
  UpdateCampusInput,
  UpdateInstitutionInput,
  UpdateVenueInput,
  RoleDto,
  StaffUserDto,
  CreateUserInput,
  AddSittingInput,
  AttemptControlResult,
  ExamLiveRow,
  ExaminationRow,
  IncidentRow,
  IssuedCredentialResult,
  LiveCandidateRow,
  OperationsRow,
  RaiseIncidentInput,
  InstitutionDto,
  Paged,
  PaperRow,
  PaperValidation,
  QuestionRow,
  RegistrationRow,
  ResultsSummary,
  ReviewAction,
  SemesterRow,
  SemesterSubjectRow,
  Session,
  SittingRow,
  StudentRow,
  SubjectRow,
  SystemHealth,
  VenueRow,
} from "./types";

const BASE = (import.meta.env.VITE_API_BASE as string | undefined) ?? "/api/v1";

export class ApiException extends Error {
  constructor(
    public readonly code: string,
    message: string,
    public readonly status: number,
  ) {
    super(message);
    this.name = "ApiException";
  }
}

async function request<T>(path: string, init: RequestInit = {}): Promise<T> {
  const headers = new Headers(init.headers);
  headers.set("Accept", "application/json");
  if (init.body !== undefined) headers.set("Content-Type", "application/json");

  let res: Response;
  try {
    res = await fetch(`${BASE}${path}`, { ...init, headers, credentials: "include" });
  } catch {
    throw new ApiException("network", "Could not reach the server. Check your connection.", 0);
  }

  if (res.status === 401) throw new ApiException("unauthorized", "Your session has expired. Please sign in again.", 401);
  if (res.status === 403) throw new ApiException("forbidden", "You do not have permission to do that.", 403);
  if (res.status === 429) throw new ApiException("rate_limited", "Too many attempts. Please wait and try again.", 429);

  if (!res.ok) {
    let code = "error";
    let message = res.statusText || "Request failed.";
    try {
      const b = (await res.json()) as { title?: string; detail?: string; code?: string; message?: string };
      message = b.detail ?? b.message ?? b.title ?? message;
      code = b.code ?? code;
    } catch {
      /* non-JSON */
    }
    throw new ApiException(code, message, res.status);
  }

  if (res.status === 204) return undefined as T;
  const ct = res.headers.get("content-type") ?? "";
  if (!ct.includes("application/json")) return (await res.blob()) as unknown as T;
  return (await res.json()) as T;
}

function qs(params: Record<string, string | number | undefined>): string {
  const sp = new URLSearchParams();
  for (const [k, v] of Object.entries(params)) {
    if (v !== undefined && v !== "") sp.set(k, String(v));
  }
  const s = sp.toString();
  return s ? `?${s}` : "";
}

export const api = {
  // --- Auth / session ---
  login: (userName: string, password: string) =>
    request<LoginResponse>("/auth/login", { method: "POST", body: JSON.stringify({ userName, password }) }),
  mfaVerify: (ticket: string, code: string) =>
    request<{ status: string }>("/auth/mfa/verify", { method: "POST", body: JSON.stringify({ ticket, code }) }),
  mfaSetup: (ticket: string) =>
    request<MfaSetupResponse>("/auth/mfa/setup", { method: "POST", body: JSON.stringify({ ticket }) }),
  mfaEnable: (ticket: string, code: string) =>
    request<MfaEnableResponse>("/auth/mfa/enable", { method: "POST", body: JSON.stringify({ ticket, code }) }),
  me: () => request<Session>("/auth/me"),
  logout: () => request<void>("/auth/logout", { method: "POST" }),

  // --- Examinations ---
  examinations: (status?: number) => request<ExaminationRow[]>(`/examinations${qs({ status })}`),

  // --- Monitoring ---
  live: () => request<ExamLiveRow[]>("/monitoring/live"),
  health: () => request<SystemHealth>("/monitoring/health"),
  resultsSummary: (examPublicId: string) =>
    request<ResultsSummary>(`/monitoring/examinations/${examPublicId}/results-summary`),

  // --- Results management ---
  releaseExamResults: (examPublicId: string) =>
    request<void>(`/examinations/${examPublicId}/results/release`, { method: "POST" }),
  withholdResult: (resultPublicId: string, reason: string) =>
    request<void>(`/results/${resultPublicId}/withhold`, { method: "POST", body: JSON.stringify({ reason }) }),
  releaseResult: (resultPublicId: string) =>
    request<void>(`/results/${resultPublicId}/release`, { method: "POST" }),
  exportResultsUrl: (examPublicId: string) => `${BASE}/examinations/${examPublicId}/results/export`,

  // --- Examination lifecycle + sittings ---
  scheduleExam: (publicId: string) => request<void>(`/examinations/${publicId}/schedule`, { method: "POST" }),
  publishExam: (publicId: string) => request<void>(`/examinations/${publicId}/publish`, { method: "POST" }),
  closeRegistration: (publicId: string) => request<void>(`/examinations/${publicId}/close-registration`, { method: "POST" }),
  lockExam: (publicId: string) => request<{ locked: boolean; papersGenerated: number }>(`/examinations/${publicId}/lock`, { method: "POST" }),
  goLiveExam: (publicId: string) => request<void>(`/examinations/${publicId}/go-live`, { method: "POST" }),
  venues: () => request<VenueRow[]>("/venues"),
  sittings: (examPublicId: string) => request<SittingRow[]>(`/examinations/${examPublicId}/sittings`),
  addSitting: (examPublicId: string, body: AddSittingInput) =>
    request<{ publicId: string }>(`/examinations/${examPublicId}/sittings`, { method: "POST", body: JSON.stringify(body) }),

  // --- Administration: users & roles (Board-only) ---
  roles: () => request<RoleDto[]>("/roles"),
  users: () => request<StaffUserDto[]>("/users"),
  createUser: (body: CreateUserInput) =>
    request<{ id: number; userName: string }>("/users", { method: "POST", body: JSON.stringify(body) }),
  assignRole: (userId: number, body: AssignRoleInput) =>
    request<{ publicId: string }>(`/users/${userId}/roles`, { method: "POST", body: JSON.stringify(body) }),
  revokeRole: (userId: number, assignmentPublicId: string) =>
    request<void>(`/users/${userId}/roles/${assignmentPublicId}`, { method: "DELETE" }),
  setUserStatus: (userId: number, status: string) =>
    request<void>(`/users/${userId}/status`, { method: "POST", body: JSON.stringify({ status }) }),

  // --- Administration: academic master data ---
  courses: () => request<CourseRow[]>("/courses"),
  createCourse: (body: CreateCourseInput) =>
    request<{ publicId: string }>("/courses", { method: "POST", body: JSON.stringify(body) }),
  courseVersionsFor: (coursePublicId: string) =>
    request<CourseVersionDetailRow[]>(`/courses/${coursePublicId}/versions`),
  createCourseVersion: (coursePublicId: string, body: CreateCourseVersionInput) =>
    request<{ publicId: string }>(`/courses/${coursePublicId}/versions`, { method: "POST", body: JSON.stringify(body) }),
  createSemester: (courseVersionPublicId: string, body: CreateSemesterInput) =>
    request<{ publicId: string }>(`/course-versions/${courseVersionPublicId}/semesters`, { method: "POST", body: JSON.stringify(body) }),
  createSubject: (body: CreateSubjectInput) =>
    request<{ publicId: string }>("/subjects", { method: "POST", body: JSON.stringify(body) }),
  mapSemesterSubject: (semesterPublicId: string, body: MapSubjectInput) =>
    request<void>(`/semesters/${semesterPublicId}/subjects`, { method: "POST", body: JSON.stringify(body) }),

  // --- Academic read models (for paper authoring) ---
  courseVersions: () => request<CourseVersionRow[]>("/course-versions"),
  courseVersionSemesters: (courseVersionPublicId: string) =>
    request<SemesterRow[]>(`/course-versions/${courseVersionPublicId}/semesters`),
  semesterSubjects: (semesterPublicId: string) =>
    request<SemesterSubjectRow[]>(`/semesters/${semesterPublicId}/subjects`),

  // --- Question bank ---
  subjects: () => request<SubjectRow[]>("/subjects"),
  questions: (subjectPublicId?: string) => request<QuestionRow[]>(`/questions${qs({ subjectPublicId })}`),
  createQuestion: (subjectPublicId: string, body: CreateQuestionInput) =>
    request<{ publicId: string }>(`/subjects/${subjectPublicId}/questions`, { method: "POST", body: JSON.stringify(body) }),
  submitQuestion: (publicId: string) => request<void>(`/questions/${publicId}/submit`, { method: "POST" }),
  reviewQuestion: (publicId: string, approve: boolean, comments?: string) =>
    request<void>(`/questions/${publicId}/review`, { method: "POST", body: JSON.stringify({ approve, comments }) }),

  // --- Papers ---
  papers: () => request<PaperRow[]>("/papers"),
  createPaper: (body: CreatePaperInput) =>
    request<{ publicId: string }>("/papers", { method: "POST", body: JSON.stringify(body) }),
  configurePaper: (versionPublicId: string, body: ConfigurePaperInput) =>
    request<void>(`/paper-versions/${versionPublicId}/configure`, { method: "PUT", body: JSON.stringify(body) }),
  validatePaper: (versionPublicId: string) => request<PaperValidation>(`/paper-versions/${versionPublicId}/validate`),
  submitPaper: (versionPublicId: string) => request<void>(`/paper-versions/${versionPublicId}/submit`, { method: "POST" }),
  reviewPaper: (versionPublicId: string, action: ReviewAction, comments?: string) =>
    request<void>(`/paper-versions/${versionPublicId}/review`, { method: "POST", body: JSON.stringify({ action, comments }) }),

  // --- Institution data entry: students, enrollments, documents ---
  createStudent: (body: CreateStudentInput) =>
    request<{ publicId: string }>("/students", { method: "POST", body: JSON.stringify(body) }),
  enrollments: () => request<EnrollmentRow[]>("/enrollments"),
  createEnrollment: (body: CreateEnrollmentInput) =>
    request<{ publicId: string }>("/enrollments", { method: "POST", body: JSON.stringify(body) }),
  uploadDocument: (enrollmentPublicId: string, docType: MatricDocType, contentBase64: string, contentType: string) =>
    request<DocExtractionResult>(`/enrollments/${enrollmentPublicId}/documents`, { method: "POST", body: JSON.stringify({ docType, contentBase64, contentType }) }),
  verifyEnrollment: (enrollmentPublicId: string, corrections: Record<string, string | null>, discrepancyNotes?: string) =>
    request<void>(`/enrollments/${enrollmentPublicId}/verify`, { method: "POST", body: JSON.stringify({ corrections, discrepancyNotes }) }),
  submitEnrollment: (enrollmentPublicId: string) =>
    request<void>(`/enrollments/${enrollmentPublicId}/submit`, { method: "POST" }),
  approveEnrollment: (enrollmentPublicId: string) =>
    request<void>(`/enrollments/${enrollmentPublicId}/approve`, { method: "POST" }),

  // --- Registrations ---
  students: () => request<StudentRow[]>("/students"),
  registrations: (examPublicId: string, status?: string) =>
    request<RegistrationRow[]>(`/examinations/${examPublicId}/registrations${qs({ status })}`),
  registerCandidate: (examPublicId: string, studentPublicId: string) =>
    request<{ publicId: string }>(`/examinations/${examPublicId}/register`, { method: "POST", body: JSON.stringify({ studentPublicId }) }),
  approveRegistration: (publicId: string) => request<void>(`/exam-registrations/${publicId}/approve`, { method: "POST" }),
  rejectRegistration: (publicId: string, reason: string) =>
    request<void>(`/exam-registrations/${publicId}/reject`, { method: "POST", body: JSON.stringify({ reason }) }),

  // --- Exam operations: credentials, admit cards, attendance ---
  operations: (examPublicId: string) =>
    request<OperationsRow[]>(`/monitoring/examinations/${examPublicId}/operations`),
  generateCredential: (registrationPublicId: string) =>
    request<IssuedCredentialResult>(`/exam-registrations/${registrationPublicId}/credential`, { method: "POST" }),
  revealCredential: (registrationPublicId: string, reason: string) =>
    request<{ password: string }>(`/exam-registrations/${registrationPublicId}/credential/reveal`, { method: "POST", body: JSON.stringify({ reason }) }),
  generateAdmitCard: (registrationPublicId: string) =>
    request<{ publicId: string; qrToken: string }>(`/exam-registrations/${registrationPublicId}/admit-card`, { method: "POST" }),
  admitCardPdfUrl: (admitCardPublicId: string) => `${BASE}/admit-cards/${admitCardPublicId}/pdf`,
  attendanceScan: (token: string, examVenuePublicId: string, deviceId?: string) =>
    request<{ present: boolean; alreadyPresent: boolean; registrationPublicId: string; candidate: { studentNo: string; studentName: string; institutionName: string; examinationTitle: string } }>(
      "/attendance/scan", { method: "POST", body: JSON.stringify({ token, examVenuePublicId, deviceId }) }),
  attendanceOverride: (registrationPublicId: string, status: number, examVenuePublicId: string, reason: string) =>
    request<void>(`/exam-registrations/${registrationPublicId}/attendance/override`, { method: "POST", body: JSON.stringify({ status, examVenuePublicId, reason }) }),

  // --- Live exam control (controller) ---
  liveCandidates: (examPublicId: string) =>
    request<LiveCandidateRow[]>(`/monitoring/examinations/${examPublicId}/candidates`),
  extendAttempt: (attemptPublicId: string, addMinutes: number, reason: string) =>
    request<AttemptControlResult>(`/attempts/${attemptPublicId}/extend`, { method: "POST", body: JSON.stringify({ addMinutes, reason }) }),
  reopenAttempt: (attemptPublicId: string, addMinutes: number, reason: string) =>
    request<AttemptControlResult>(`/attempts/${attemptPublicId}/reopen`, { method: "POST", body: JSON.stringify({ addMinutes, reason }) }),
  disqualifyAttempt: (attemptPublicId: string, reason: string) =>
    request<AttemptControlResult>(`/attempts/${attemptPublicId}/disqualify`, { method: "POST", body: JSON.stringify({ reason }) }),
  incidents: (examPublicId: string) =>
    request<IncidentRow[]>(`/examinations/${examPublicId}/incidents`),
  raiseIncident: (examPublicId: string, body: RaiseIncidentInput) =>
    request<{ raised: boolean }>(`/examinations/${examPublicId}/incidents`, { method: "POST", body: JSON.stringify(body) }),

  // --- Organization ---
  institutions: (page = 1, pageSize = 50) =>
    request<Paged<InstitutionDto>>(`/institutions${qs({ page, pageSize })}`),
  createInstitution: (body: CreateInstitutionInput) =>
    request<InstitutionDto>("/institutions", { method: "POST", body: JSON.stringify(body) }),
  campuses: () => request<CampusDto[]>("/campuses"),
  createCampus: (body: CreateCampusInput) =>
    request<CampusDto>("/campuses", { method: "POST", body: JSON.stringify(body) }),
  createVenue: (body: CreateVenueInput) =>
    request<VenueRow>("/venues", { method: "POST", body: JSON.stringify(body) }),
  updateInstitution: (publicId: string, body: UpdateInstitutionInput) =>
    request<InstitutionDto>(`/institutions/${publicId}`, { method: "PUT", body: JSON.stringify(body) }),
  setInstitutionStatus: (publicId: string, status: string) =>
    request<void>(`/institutions/${publicId}/status`, { method: "POST", body: JSON.stringify({ status }) }),
  updateCampus: (publicId: string, body: UpdateCampusInput) =>
    request<CampusDto>(`/campuses/${publicId}`, { method: "PUT", body: JSON.stringify(body) }),
  setCampusStatus: (publicId: string, status: string) =>
    request<void>(`/campuses/${publicId}/status`, { method: "POST", body: JSON.stringify({ status }) }),
  updateVenue: (publicId: string, body: UpdateVenueInput) =>
    request<VenueRow>(`/venues/${publicId}`, { method: "PUT", body: JSON.stringify(body) }),
  setVenueStatus: (publicId: string, status: string) =>
    request<void>(`/venues/${publicId}/status`, { method: "POST", body: JSON.stringify({ status }) }),

  // --- Audit ---
  audit: (q: AuditQuery) =>
    request<AuditRow[]>(
      `/audit${qs({
        entityType: q.entityType,
        action: q.action,
        institutionId: q.institutionId,
        fromUtc: q.fromUtc,
        toUtc: q.toUtc,
        skip: q.skip,
        take: q.take,
      })}`,
    ),
  auditDetail: (id: number) => request<AuditDetail>(`/audit/${id}`),
};
