import { useEffect, useMemo, useState } from "react";
import { ApiException, api } from "../api/client";
import type {
  ConfigurePaperInput,
  CourseVersionRow,
  Difficulty,
  ExamType,
  PaperRow,
  PaperValidation,
  SemesterRow,
  SemesterSubjectRow,
} from "../api/types";

const EXAM_TYPES: { value: ExamType; label: string }[] = [
  { value: 0, label: "Modular" },
  { value: 1, label: "Semester-End" },
  { value: 2, label: "Comprehensive" },
];
const PAPER_MODES = [
  { value: 0, label: "Fixed (same paper for all)" },
  { value: 1, label: "Pool (per-candidate draw)" },
] as const;
const ORDERING = [
  { value: 0, label: "Full shuffle" },
  { value: 1, label: "Sectioned shuffle" },
  { value: 2, label: "Fixed order" },
] as const;
const MULTI = [
  { value: 0, label: "All or nothing" },
  { value: 1, label: "Partial, no wrong" },
  { value: 2, label: "Partial with penalty" },
] as const;
const DIFFICULTIES: { value: Difficulty; label: string }[] = [
  { value: 0, label: "Easy" },
  { value: 1, label: "Medium" },
  { value: 2, label: "Difficult" },
  { value: 3, label: "Expert" },
];

// ---------------- Create paper ----------------
export function CreatePaperModal({ onClose, onDone }: { onClose: () => void; onDone: (code: string) => void }) {
  const [versions, setVersions] = useState<CourseVersionRow[]>([]);
  const [code, setCode] = useState("");
  const [title, setTitle] = useState("");
  const [examType, setExamType] = useState<ExamType>(1);
  const [courseVersionPublicId, setCourseVersionPublicId] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    api.courseVersions().then(setVersions).catch((e) =>
      setError(e instanceof ApiException ? e.message : "Could not load course versions."));
  }, []);

  async function submit() {
    if (!code.trim() || !title.trim()) { setError("Code and title are required."); return; }
    if (!courseVersionPublicId) { setError("Select a course version."); return; }
    setBusy(true); setError(null);
    try {
      await api.createPaper({ code: code.trim(), title: title.trim(), examType, courseVersionPublicId });
      onDone(code.trim());
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Create failed.");
      setBusy(false);
    }
  }

  return (
    <div className="modal-backdrop" role="dialog" aria-modal="true">
      <div className="modal card">
        <h2>New paper</h2>
        <p className="muted small">A draft version (v1) is created automatically; configure its structure next.</p>
        {error && <p className="error">{error}</p>}
        <label className="block"><span>Code</span>
          <input value={code} onChange={(e) => setCode(e.target.value)} placeholder="e.g. SE-NUR-S3" /></label>
        <label className="block"><span>Title</span>
          <input value={title} onChange={(e) => setTitle(e.target.value)} /></label>
        <label className="block"><span>Exam type</span>
          <select value={examType} onChange={(e) => setExamType(Number(e.target.value) as ExamType)}>
            {EXAM_TYPES.map((t) => <option key={t.value} value={t.value}>{t.label}</option>)}
          </select>
        </label>
        <label className="block"><span>Course version</span>
          <select value={courseVersionPublicId} onChange={(e) => setCourseVersionPublicId(e.target.value)}>
            <option value="">Select…</option>
            {versions.map((v) => (
              <option key={v.publicId} value={v.publicId}>{v.courseCode} v{v.versionNo} — {v.courseTitle} ({v.status})</option>
            ))}
          </select>
        </label>
        <div className="modal-actions">
          <button onClick={onClose}>Cancel</button>
          <button className="primary" disabled={busy} onClick={() => void submit()}>{busy ? "Creating…" : "Create"}</button>
        </div>
      </div>
    </div>
  );
}

// ---------------- Configure paper version ----------------
interface SubjState {
  subject: SemesterSubjectRow;
  included: boolean;
  questionPercent: number;
  marksPercent: number;
  minPassPercent: string;
}
interface RuleState {
  key: number;
  subjectPublicId: string;
  difficulty: Difficulty;
  questionCount: number;
  marksPerQuestion: number;
  negativeMarksPerQuestion: number;
}

const num = (s: string) => (s.trim() === "" ? 0 : Number(s));
const round2 = (n: number) => Math.round(n * 100) / 100;

export function ConfigurePaperModal({ paper, onClose, onSaved }: {
  paper: PaperRow;
  onClose: () => void;
  onSaved: () => Promise<unknown>;
}) {
  const v = paper.version!;
  const isComprehensive = paper.examType === "Comprehensive";
  const singleSemester = paper.examType === "Modular" || paper.examType === "Semester-End" || paper.examType === "SemesterEnd";

  const [semesters, setSemesters] = useState<SemesterRow[] | null>(null);
  const [selectedSemesters, setSelectedSemesters] = useState<string[]>([]);
  const [subjects, setSubjects] = useState<Record<string, SubjState>>({});
  const [loadingSubjects, setLoadingSubjects] = useState(false);

  // Structure
  const [paperMode, setPaperMode] = useState<number>(v.mode === "Pool" ? 1 : 0);
  const [totalQuestions, setTotalQuestions] = useState(v.totalQuestions || 0);
  const [totalMarks, setTotalMarks] = useState(v.totalMarks || 0);
  const [passingPercent, setPassingPercent] = useState(v.passingPercent || 50);
  const [comprehensivePassPercent, setComprehensivePassPercent] = useState("");
  const [durationMinutes, setDurationMinutes] = useState(v.durationMinutes || 60);
  const [multiAnswerPolicy, setMultiAnswerPolicy] = useState(0);
  const [orderingMode, setOrderingMode] = useState(0);
  const [negativeMarking, setNegativeMarking] = useState(false);
  const [shuffleOptions, setShuffleOptions] = useState(true);
  const [allowBackNavigation, setAllowBackNavigation] = useState(true);

  const [rules, setRules] = useState<RuleState[]>([]);
  const [ruleKey, setRuleKey] = useState(1);

  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [validation, setValidation] = useState<PaperValidation | null>(null);

  // Load semesters for this paper's course version.
  useEffect(() => {
    if (!paper.courseVersionPublicId) { setSemesters([]); return; }
    api.courseVersionSemesters(paper.courseVersionPublicId)
      .then(setSemesters)
      .catch((e) => setError(e instanceof ApiException ? e.message : "Could not load semesters."));
  }, [paper.courseVersionPublicId]);

  // Load subjects whenever the selected semesters change (union, de-duped by publicId).
  useEffect(() => {
    let cancelled = false;
    if (selectedSemesters.length === 0) { setSubjects({}); return; }
    setLoadingSubjects(true);
    Promise.all(selectedSemesters.map((s) => api.semesterSubjects(s)))
      .then((lists) => {
        if (cancelled) return;
        const merged = new Map<string, SemesterSubjectRow>();
        for (const list of lists) for (const s of list) if (!merged.has(s.publicId)) merged.set(s.publicId, s);
        setSubjects((prev) => {
          const next: Record<string, SubjState> = {};
          let order = 0;
          for (const s of merged.values()) {
            next[s.publicId] = prev[s.publicId] ?? {
              subject: s,
              included: true,
              questionPercent: round2(s.weightage),
              marksPercent: round2(s.weightage),
              minPassPercent: "",
            };
            order++;
          }
          return next;
        });
      })
      .catch((e) => !cancelled && setError(e instanceof ApiException ? e.message : "Could not load subjects."))
      .finally(() => !cancelled && setLoadingSubjects(false));
    return () => { cancelled = true; };
  }, [selectedSemesters]);

  const included = useMemo(
    () => Object.values(subjects).filter((s) => s.included).sort((a, b) => a.subject.displayOrder - b.subject.displayOrder),
    [subjects],
  );
  const qPctSum = round2(included.reduce((a, s) => a + s.questionPercent, 0));
  const mPctSum = round2(included.reduce((a, s) => a + s.marksPercent, 0));
  const ruleQ = rules.reduce((a, r) => a + r.questionCount, 0);
  const ruleMarks = round2(rules.reduce((a, r) => a + r.questionCount * r.marksPerQuestion, 0));

  function toggleSemester(id: string) {
    setSelectedSemesters((cur) => {
      if (singleSemester) return cur.includes(id) ? [] : [id];
      return cur.includes(id) ? cur.filter((x) => x !== id) : [...cur, id];
    });
  }
  function patchSubject(id: string, patch: Partial<SubjState>) {
    setSubjects((cur) => ({ ...cur, [id]: { ...cur[id], ...patch } }));
  }
  function addRule() {
    const first = included[0]?.subject.publicId ?? "";
    setRules((cur) => [...cur, { key: ruleKey, subjectPublicId: first, difficulty: 1, questionCount: 0, marksPerQuestion: 1, negativeMarksPerQuestion: 0 }]);
    setRuleKey((k) => k + 1);
  }
  function patchRule(key: number, patch: Partial<RuleState>) {
    setRules((cur) => cur.map((r) => (r.key === key ? { ...r, ...patch } : r)));
  }
  function removeRule(key: number) {
    setRules((cur) => cur.filter((r) => r.key !== key));
  }

  function buildInput(): ConfigurePaperInput {
    return {
      paperMode: paperMode as 0 | 1,
      totalQuestions,
      totalMarks,
      passingPercent,
      comprehensivePassPercent: isComprehensive && comprehensivePassPercent.trim() !== "" ? num(comprehensivePassPercent) : undefined,
      durationMinutes,
      multiAnswerPolicy: multiAnswerPolicy as 0 | 1 | 2,
      negativeMarking,
      orderingMode: orderingMode as 0 | 1 | 2,
      shuffleOptions,
      allowBackNavigation,
      semesterPublicIds: selectedSemesters,
      subjects: included.map((s, i) => ({
        subjectPublicId: s.subject.publicId,
        questionPercent: s.questionPercent,
        marksPercent: s.marksPercent,
        minPassPercent: s.minPassPercent.trim() === "" ? undefined : num(s.minPassPercent),
        displayOrder: i,
      })),
      rules: rules.map((r) => ({
        subjectPublicId: r.subjectPublicId,
        difficulty: r.difficulty,
        questionCount: r.questionCount,
        marksPerQuestion: r.marksPerQuestion,
        negativeMarksPerQuestion: r.negativeMarksPerQuestion,
      })),
    };
  }

  async function save(thenValidate: boolean) {
    setError(null); setValidation(null); setBusy(true);
    try {
      await api.configurePaper(v.publicId, buildInput());
      if (thenValidate) setValidation(await api.validatePaper(v.publicId));
      await onSaved();
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Save failed.");
    } finally {
      setBusy(false);
    }
  }

  const subjectLabel = (id: string) => {
    const s = subjects[id]?.subject;
    return s ? `${s.code} — ${s.title}` : id;
  };

  return (
    <div className="modal-backdrop" role="dialog" aria-modal="true">
      <div className="modal card" style={{ maxWidth: 920, width: "95vw", maxHeight: "92vh", overflow: "auto" }}>
        <div className="detail-head">
          <h2>Configure paper</h2>
          <span className="muted small">{paper.code} · {paper.examType} · v{v.versionNo} · {paper.courseLabel ?? ""}</span>
        </div>
        {error && <p className="error">{error}</p>}

        {/* Structure */}
        <h3>Structure</h3>
        <div className="grid2">
          <label className="block"><span>Mode</span>
            <select value={paperMode} onChange={(e) => setPaperMode(Number(e.target.value))}>
              {PAPER_MODES.map((m) => <option key={m.value} value={m.value}>{m.label}</option>)}
            </select></label>
          <label className="block"><span>Duration (minutes)</span>
            <input type="number" min={1} value={durationMinutes} onChange={(e) => setDurationMinutes(num(e.target.value))} /></label>
          <label className="block"><span>Total questions</span>
            <input type="number" min={0} value={totalQuestions} onChange={(e) => setTotalQuestions(num(e.target.value))} /></label>
          <label className="block"><span>Total marks</span>
            <input type="number" min={0} value={totalMarks} onChange={(e) => setTotalMarks(num(e.target.value))} /></label>
          <label className="block"><span>Passing %</span>
            <input type="number" min={0} max={100} value={passingPercent} onChange={(e) => setPassingPercent(num(e.target.value))} /></label>
          {isComprehensive && (
            <label className="block"><span>Comprehensive pass % (optional)</span>
              <input type="number" min={0} max={100} value={comprehensivePassPercent} onChange={(e) => setComprehensivePassPercent(e.target.value)} /></label>
          )}
          <label className="block"><span>Multi-answer scoring</span>
            <select value={multiAnswerPolicy} onChange={(e) => setMultiAnswerPolicy(Number(e.target.value))}>
              {MULTI.map((m) => <option key={m.value} value={m.value}>{m.label}</option>)}
            </select></label>
          <label className="block"><span>Question ordering</span>
            <select value={orderingMode} onChange={(e) => setOrderingMode(Number(e.target.value))}>
              {ORDERING.map((m) => <option key={m.value} value={m.value}>{m.label}</option>)}
            </select></label>
        </div>
        <div className="checks">
          <label className="check"><input type="checkbox" checked={negativeMarking} onChange={(e) => setNegativeMarking(e.target.checked)} /> Negative marking</label>
          <label className="check"><input type="checkbox" checked={shuffleOptions} onChange={(e) => setShuffleOptions(e.target.checked)} /> Shuffle options</label>
          <label className="check"><input type="checkbox" checked={allowBackNavigation} onChange={(e) => setAllowBackNavigation(e.target.checked)} /> Allow back navigation</label>
        </div>

        {/* Semesters */}
        <h3>Semesters <span className="muted small">{singleSemester ? "(choose exactly one)" : "(choose one or more)"}</span></h3>
        {semesters === null ? (
          <p className="muted">Loading…</p>
        ) : semesters.length === 0 ? (
          <p className="muted">No semesters defined for this course version.</p>
        ) : (
          <div className="checks">
            {semesters.map((s) => (
              <label key={s.publicId} className="check">
                <input type={singleSemester ? "radio" : "checkbox"} name="sem"
                  checked={selectedSemesters.includes(s.publicId)} onChange={() => toggleSemester(s.publicId)} />
                S{s.number} — {s.title}
              </label>
            ))}
          </div>
        )}

        {/* Subjects distribution */}
        <h3>Subject distribution
          <span className={`pill ${qPctSum === 100 ? "ok" : "bad"}`}>Q {qPctSum}%</span>
          <span className={`pill ${mPctSum === 100 ? "ok" : "bad"}`}>Marks {mPctSum}%</span>
        </h3>
        {loadingSubjects ? (
          <p className="muted">Loading subjects…</p>
        ) : Object.keys(subjects).length === 0 ? (
          <p className="muted">Select a semester to load its subjects.</p>
        ) : (
          <div className="table-wrap">
            <table className="table compact">
              <thead><tr><th>Include</th><th>Subject</th><th className="num">Question %</th><th className="num">Marks %</th><th className="num">Min pass %</th></tr></thead>
              <tbody>
                {Object.values(subjects).sort((a, b) => a.subject.displayOrder - b.subject.displayOrder).map((s) => (
                  <tr key={s.subject.publicId} className={s.included ? "" : "muted"}>
                    <td><input type="checkbox" checked={s.included} onChange={(e) => patchSubject(s.subject.publicId, { included: e.target.checked })} /></td>
                    <td className="strong">{s.subject.code} <span className="muted small">{s.subject.title}</span></td>
                    <td className="num"><input className="mini" type="number" min={0} max={100} disabled={!s.included}
                      value={s.questionPercent} onChange={(e) => patchSubject(s.subject.publicId, { questionPercent: num(e.target.value) })} /></td>
                    <td className="num"><input className="mini" type="number" min={0} max={100} disabled={!s.included}
                      value={s.marksPercent} onChange={(e) => patchSubject(s.subject.publicId, { marksPercent: num(e.target.value) })} /></td>
                    <td className="num"><input className="mini" type="number" min={0} max={100} disabled={!s.included}
                      value={s.minPassPercent} placeholder="—" onChange={(e) => patchSubject(s.subject.publicId, { minPassPercent: e.target.value })} /></td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}

        {/* Difficulty rules */}
        <h3>Difficulty rules
          <span className={`pill ${ruleQ === totalQuestions ? "ok" : "bad"}`}>Q {ruleQ}/{totalQuestions}</span>
          <span className={`pill ${ruleMarks === totalMarks ? "ok" : "bad"}`}>Marks {ruleMarks}/{totalMarks}</span>
        </h3>
        {rules.length > 0 && (
          <div className="table-wrap">
            <table className="table compact">
              <thead><tr><th>Subject</th><th>Difficulty</th><th className="num">Count</th><th className="num">Marks/Q</th><th className="num">Neg/Q</th><th></th></tr></thead>
              <tbody>
                {rules.map((r) => (
                  <tr key={r.key}>
                    <td>
                      <select value={r.subjectPublicId} onChange={(e) => patchRule(r.key, { subjectPublicId: e.target.value })}>
                        {included.map((s) => <option key={s.subject.publicId} value={s.subject.publicId}>{subjectLabel(s.subject.publicId)}</option>)}
                      </select>
                    </td>
                    <td>
                      <select value={r.difficulty} onChange={(e) => patchRule(r.key, { difficulty: Number(e.target.value) as Difficulty })}>
                        {DIFFICULTIES.map((d) => <option key={d.value} value={d.value}>{d.label}</option>)}
                      </select>
                    </td>
                    <td className="num"><input className="mini" type="number" min={0} value={r.questionCount} onChange={(e) => patchRule(r.key, { questionCount: num(e.target.value) })} /></td>
                    <td className="num"><input className="mini" type="number" min={0} value={r.marksPerQuestion} onChange={(e) => patchRule(r.key, { marksPerQuestion: num(e.target.value) })} /></td>
                    <td className="num"><input className="mini" type="number" min={0} value={r.negativeMarksPerQuestion} onChange={(e) => patchRule(r.key, { negativeMarksPerQuestion: num(e.target.value) })} /></td>
                    <td><button className="sm danger" onClick={() => removeRule(r.key)}>✕</button></td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
        <button className="sm" disabled={included.length === 0} onClick={addRule}>+ Add rule</button>

        {validation && (
          <div className={`validation ${validation.isValid ? "ok" : "bad"}`} style={{ marginTop: 14 }}>
            <h3>{validation.isValid ? "✓ Valid — ready to submit" : "✗ Not valid"}</h3>
            {validation.problems.length > 0 && <ul className="problems">{validation.problems.map((p, i) => <li key={i}>{p}</li>)}</ul>}
          </div>
        )}

        <div className="modal-actions" style={{ position: "sticky", bottom: 0 }}>
          <button onClick={onClose}>Close</button>
          <button disabled={busy} onClick={() => void save(false)}>{busy ? "Saving…" : "Save draft"}</button>
          <button className="primary" disabled={busy} onClick={() => void save(true)}>{busy ? "Saving…" : "Save & validate"}</button>
        </div>
      </div>
    </div>
  );
}
