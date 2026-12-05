import { useCallback, useEffect, useState } from "react";
import { ApiException, api } from "../api/client";
import type { CreateQuestionInput, Difficulty, QuestionOptionInput, QuestionRow, QuestionType, SubjectRow } from "../api/types";
import { useSession } from "../auth/SessionContext";
import { P } from "../auth/permissions";

const TYPE_LABEL: Record<number, string> = { 0: "True / False", 1: "Single choice", 2: "Multiple choice" };
const DIFF_LABEL: Record<number, string> = { 0: "Easy", 1: "Medium", 2: "Difficult", 3: "Expert" };

export function QuestionBankScreen() {
  const { can } = useSession();
  const [subjects, setSubjects] = useState<SubjectRow[]>([]);
  const [subjectFilter, setSubjectFilter] = useState("");
  const [questions, setQuestions] = useState<QuestionRow[] | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const [showCreate, setShowCreate] = useState(false);

  useEffect(() => {
    (async () => {
      try {
        setSubjects(await api.subjects());
      } catch {
        /* subjects.manage may be absent; filter stays empty and all questions show */
      }
    })();
  }, []);

  const loadQuestions = useCallback(async () => {
    setError(null);
    try {
      setQuestions(await api.questions(subjectFilter || undefined));
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Could not load questions.");
    }
  }, [subjectFilter]);

  useEffect(() => {
    void loadQuestions();
  }, [loadQuestions]);

  async function act(fn: () => Promise<void>, ok: string) {
    setError(null);
    setNotice(null);
    try {
      await fn();
      setNotice(ok);
      await loadQuestions();
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Action failed.");
    }
  }

  return (
    <div className="screen">
      <header className="screen-head">
        <h1>Question bank</h1>
        {can(P.QuestionsCreate) && (
          <button className="primary" onClick={() => setShowCreate(true)} disabled={subjects.length === 0}>New question</button>
        )}
      </header>

      <div className="filters">
        <select value={subjectFilter} onChange={(e) => setSubjectFilter(e.target.value)}>
          <option value="">All subjects</option>
          {subjects.map((s) => <option key={s.publicId} value={s.publicId}>{s.code} — {s.title}</option>)}
        </select>
      </div>
      {error && <p className="error">{error}</p>}
      {notice && <p className="notice">{notice}</p>}

      <section className="panel">
        {questions === null ? (
          <p className="muted">Loading…</p>
        ) : questions.length === 0 ? (
          <p className="muted">No questions{subjectFilter ? " for this subject" : ""} yet.</p>
        ) : (
          <div className="table-wrap">
            <table className="table">
              <thead>
                <tr><th>Code</th><th>Subject</th><th>Type</th><th>Difficulty</th><th className="num">Marks</th><th>Question</th><th>Status</th><th></th></tr>
              </thead>
              <tbody>
                {questions.map((q) => (
                  <tr key={q.publicId}>
                    <td className="strong nowrap">{q.code}</td>
                    <td>{q.subjectCode ?? "—"}</td>
                    <td className="nowrap">{q.type !== null ? TYPE_LABEL[q.type] : "—"}</td>
                    <td>{q.difficulty !== null ? DIFF_LABEL[q.difficulty] : "—"}</td>
                    <td className="num">{q.marks ?? "—"}</td>
                    <td className="truncate">{q.text ?? "—"}</td>
                    <td><StatusBadge status={q.status} /></td>
                    <td className="nowrap">
                      {q.status === "Draft" && can(P.QuestionsCreate) && (
                        <button className="sm" onClick={() => void act(() => api.submitQuestion(q.publicId), "Submitted for review.")}>Submit</button>
                      )}
                      {(q.status === "Submitted" || q.status === "Checked") && can(P.QuestionsApprove) && (
                        <>
                          <button className="sm" onClick={() => void act(() => api.reviewQuestion(q.publicId, true), "Question approved.")}>Approve</button>
                          <button className="sm danger" onClick={() => void act(() => api.reviewQuestion(q.publicId, false, "Rejected"), "Question rejected.")}>Reject</button>
                        </>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>

      {showCreate && (
        <CreateQuestion
          subjects={subjects}
          onClose={() => setShowCreate(false)}
          onCreated={() => { setShowCreate(false); setNotice("Question created (draft)."); void loadQuestions(); }}
        />
      )}
    </div>
  );
}

function StatusBadge({ status }: { status: string }) {
  const tone =
    status === "Approved" ? "ok" : status === "Rejected" ? "bad" : status === "Submitted" || status === "Checked" ? "warn" : "";
  return <span className={`badge ${tone ? `badge-${tone}` : ""}`}>{status}</span>;
}

function defaultOptions(type: QuestionType): QuestionOptionInput[] {
  if (type === 0) {
    return [
      { label: "T", text: "True", isCorrect: true },
      { label: "F", text: "False", isCorrect: false },
    ];
  }
  return ["A", "B", "C", "D"].map((label) => ({ label, text: "", isCorrect: false }));
}

function CreateQuestion({ subjects, onClose, onCreated }: { subjects: SubjectRow[]; onClose: () => void; onCreated: () => void }) {
  const [subjectId, setSubjectId] = useState(subjects[0]?.publicId ?? "");
  const [code, setCode] = useState("");
  const [type, setType] = useState<QuestionType>(1);
  const [difficulty, setDifficulty] = useState<Difficulty>(1);
  const [marks, setMarks] = useState(1);
  const [negativeMarks, setNegativeMarks] = useState(0);
  const [text, setText] = useState("");
  const [explanation, setExplanation] = useState("");
  const [options, setOptions] = useState<QuestionOptionInput[]>(defaultOptions(1));
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  function changeType(t: QuestionType) {
    setType(t);
    setOptions(defaultOptions(t));
  }

  function setOpt(i: number, patch: Partial<QuestionOptionInput>) {
    setOptions((prev) => prev.map((o, idx) => (idx === i ? { ...o, ...patch } : o)));
  }

  function toggleCorrect(i: number) {
    setOptions((prev) =>
      prev.map((o, idx) =>
        type === 2 ? (idx === i ? { ...o, isCorrect: !o.isCorrect } : o) : { ...o, isCorrect: idx === i }),
    );
  }

  async function submit() {
    setError(null);
    if (!subjectId || !code.trim() || !text.trim()) {
      setError("Subject, code and question text are required.");
      return;
    }
    if (!options.some((o) => o.isCorrect)) {
      setError("Mark at least one correct option.");
      return;
    }
    const body: CreateQuestionInput = {
      code: code.trim(), type, text: text.trim(), difficulty, marks, negativeMarks,
      explanation: explanation.trim() || undefined, options: options.filter((o) => o.text.trim() !== ""),
    };
    setBusy(true);
    try {
      await api.createQuestion(subjectId, body);
      onCreated();
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Could not create the question.");
      setBusy(false);
    }
  }

  return (
    <div className="modal-backdrop" role="dialog" aria-modal="true">
      <div className="modal card wide">
        <h2>New question</h2>
        {error && <p className="error">{error}</p>}
        <div className="grid-2">
          <label><span>Subject</span>
            <select value={subjectId} onChange={(e) => setSubjectId(e.target.value)}>
              {subjects.map((s) => <option key={s.publicId} value={s.publicId}>{s.code} — {s.title}</option>)}
            </select>
          </label>
          <label><span>Code</span><input value={code} onChange={(e) => setCode(e.target.value)} placeholder="e.g. ANAT-001" /></label>
          <label><span>Type</span>
            <select value={type} onChange={(e) => changeType(Number(e.target.value) as QuestionType)}>
              <option value={0}>True / False</option><option value={1}>Single choice</option><option value={2}>Multiple choice</option>
            </select>
          </label>
          <label><span>Difficulty</span>
            <select value={difficulty} onChange={(e) => setDifficulty(Number(e.target.value) as Difficulty)}>
              <option value={0}>Easy</option><option value={1}>Medium</option><option value={2}>Difficult</option><option value={3}>Expert</option>
            </select>
          </label>
          <label><span>Marks</span><input type="number" step="0.5" value={marks} onChange={(e) => setMarks(Number(e.target.value))} /></label>
          <label><span>Negative marks</span><input type="number" step="0.5" value={negativeMarks} onChange={(e) => setNegativeMarks(Number(e.target.value))} /></label>
        </div>
        <label className="block"><span>Question text</span><textarea rows={3} value={text} onChange={(e) => setText(e.target.value)} /></label>

        <div className="opts-edit">
          <div className="opts-head"><span>Options</span><span className="muted small">{type === 2 ? "tick all correct" : "tick the correct one"}</span></div>
          {options.map((o, i) => (
            <div key={i} className="opt-edit-row">
              <input className="opt-label" value={o.label} onChange={(e) => setOpt(i, { label: e.target.value })} disabled={type === 0} />
              <input className="opt-text" value={o.text} onChange={(e) => setOpt(i, { text: e.target.value })} placeholder={`Option ${o.label}`} disabled={type === 0} />
              <label className="opt-correct">
                <input type={type === 2 ? "checkbox" : "radio"} name="correct" checked={o.isCorrect} onChange={() => toggleCorrect(i)} />
                <span>Correct</span>
              </label>
            </div>
          ))}
        </div>

        <label className="block"><span>Explanation (optional)</span><textarea rows={2} value={explanation} onChange={(e) => setExplanation(e.target.value)} /></label>

        <div className="modal-actions">
          <button onClick={onClose}>Cancel</button>
          <button className="primary" disabled={busy} onClick={() => void submit()}>{busy ? "Creating…" : "Create draft"}</button>
        </div>
      </div>
    </div>
  );
}
