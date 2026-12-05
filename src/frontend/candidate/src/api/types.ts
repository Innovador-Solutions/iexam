// TypeScript mirrors of the ExamApi delivery contracts (src/backend/.../DeliveryContracts.cs).
// JSON is camelCase (ASP.NET default).

export type QuestionType = 0 | 1 | 2; // 0 = True/False, 1 = Single choice, 2 = Multiple choice

export type ResultOutcome = 0 | 1 | 2 | 3 | 4; // Pass, Fail, Absent, Disqualified, Withheld

export interface RealLoginRequest {
  examCode: string;
  enrollmentNo: string;
  cnic: string;
  password: string;
}

export interface LoginResponse {
  token: string;
  expiresUtc: string;
}

export interface StartResponse {
  id: number;
  publicId: string;
  startedAtUtc: string;
  deadlineUtc: string;
  serverNowUtc: string;
  resumed: boolean;
}

export interface PaperOption {
  canonicalIndex: number;
  text: string;
}

export interface PaperItem {
  slotNo: number;
  type: QuestionType;
  optionCount: number;
  /** Comma-separated canonical indices giving the per-candidate display order, e.g. "2,0,3,1". */
  optionOrder: string;
  subjectId: number;
  stem: string;
  options: PaperOption[];
}

export interface SavedAnswer {
  slotNo: number;
  selectedMask: number;
  markedForReview: boolean;
  clientSeq: number;
}

export interface PaperResponse {
  attemptId: number;
  deadlineUtc: string;
  serverNowUtc: string;
  items: PaperItem[];
  answers: SavedAnswer[];
}

export interface AnswerEntry {
  slotNo: number;
  selectedMask: number;
  markedForReview: boolean;
  clientSeq: number;
}

export interface SaveAnswersRequest {
  entries: AnswerEntry[];
}

export interface SaveResponse {
  ackedSeq: number;
  serverNowUtc: string;
}

export interface HeartbeatResponse {
  serverNowUtc: string;
  deadlineUtc: string;
  status: number; // dlv.Attempts.Status: 0 InProgress, 1 Submitted, 2 AutoSubmitted, 3 Disqualified, 4 Scored
}

/** The real submit endpoint returns either a released result or an acknowledgement that it is held. */
export type SubmitResponse =
  | {
      released: true;
      outcome: ResultOutcome;
      totalMarks: number;
      obtained: number;
      percent: number;
      grade: string | null;
    }
  | { released: false; message: string };

export interface ApiError {
  code: string;
  message: string;
  status: number;
}
