import { useState } from "react";
import type { StartResponse } from "../api/types";
import { useExam } from "../state/useExam";
import {
  QUESTION_TYPE_LABEL,
  formatClock,
  isAnswered,
  isMultiSelect,
  isSelected,
  orderedOptions,
  toggleOption,
} from "../lib/exam";
import { ResultScreen } from "./ResultScreen";

export function ExamScreen({ token, attempt }: { token: string; attempt: StartResponse }) {
  const exam = useExam(token, attempt.id, attempt.deadlineUtc, attempt.serverNowUtc);
  const [confirmSubmit, setConfirmSubmit] = useState(false);

  if (exam.phase === "loading") {
    return <div className="card center"><p>Loading your paper…</p></div>;
  }
  if (exam.phase === "error") {
    return <div className="card center"><p className="error">{exam.error}</p></div>;
  }
  if (exam.phase === "done" && exam.result) {
    return <ResultScreen result={exam.result} />;
  }
  if (exam.phase === "submitting") {
    return <div className="card center"><p>Submitting your examination…</p></div>;
  }

  const item = exam.items[exam.current];
  if (!item) {
    return <div className="card center"><p>No questions available.</p></div>;
  }
  const ans = exam.answers[item.slotNo] ?? { selectedMask: 0, markedForReview: false, clientSeq: 0 };
  const options = orderedOptions(item);
  const lowTime = exam.remainingMs <= 60_000;
  const answeredCount = exam.items.filter((it) => isAnswered((exam.answers[it.slotNo]?.selectedMask) ?? 0)).length;

  const saveLabel =
    exam.saveState === "saved" ? "All answers saved"
    : exam.saveState === "saving" ? "Saving…"
    : exam.saveState === "error" ? "Save failed — retrying"
    : "";

  return (
    <div className="exam">
      <div className="exam-top">
        <div className={`timer ${lowTime ? "timer-low" : ""}`} aria-live="polite">
          <span className="timer-label">Time left</span>
          <span className="timer-value">{formatClock(exam.remainingMs)}</span>
        </div>
        <div className={`save-state save-${exam.saveState}`} aria-live="polite">{saveLabel}</div>
        <button type="button" className="danger" onClick={() => setConfirmSubmit(true)}>End Exam</button>
      </div>

      <div className="exam-body">
        <section className="question card">
          <div className="q-head">
            <span className="q-no">Question {exam.current + 1} <span className="muted">of {exam.items.length}</span></span>
            <span className="q-type">{QUESTION_TYPE_LABEL[item.type]}</span>
          </div>
          <p className="q-stem">{item.stem}</p>
          <ul className="options">
            {options.map((o) => {
              const selected = isSelected(ans.selectedMask, o.canonicalIndex);
              return (
                <li key={o.canonicalIndex}>
                  <button
                    type="button"
                    className={`option ${selected ? "option-selected" : ""}`}
                    aria-pressed={selected}
                    onClick={() => exam.setSelection(item.slotNo, toggleOption(item, ans.selectedMask, o.canonicalIndex))}
                  >
                    <span className={`marker ${isMultiSelect(item) ? "box" : "dot"} ${selected ? "on" : ""}`} />
                    <span className="option-text">{o.text}</span>
                  </button>
                </li>
              );
            })}
          </ul>
          <div className="q-actions">
            <label className="checkline">
              <input type="checkbox" checked={ans.markedForReview} onChange={() => exam.toggleReview(item.slotNo)} />
              <span>Mark for review</span>
            </label>
            {isAnswered(ans.selectedMask) && (
              <button type="button" className="link" onClick={() => exam.setSelection(item.slotNo, 0)}>Clear answer</button>
            )}
          </div>
          <div className="nav">
            <button type="button" onClick={exam.prev} disabled={exam.current === 0}>Previous</button>
            <button type="button" className="primary" onClick={exam.next} disabled={exam.current === exam.items.length - 1}>Next</button>
          </div>
        </section>

        <aside className="palette card">
          <div className="palette-head">
            <span>{answeredCount}/{exam.items.length} answered</span>
          </div>
          <div className="palette-grid">
            {exam.items.map((it, idx) => {
              const a = exam.answers[it.slotNo];
              const state = a?.markedForReview ? "review" : isAnswered(a?.selectedMask ?? 0) ? "answered" : "empty";
              return (
                <button
                  key={it.slotNo}
                  type="button"
                  className={`palette-cell ${state} ${idx === exam.current ? "current" : ""}`}
                  onClick={() => exam.goTo(idx)}
                  aria-label={`Question ${idx + 1}, ${state}`}
                >
                  {idx + 1}
                </button>
              );
            })}
          </div>
          <ul className="legend">
            <li><span className="swatch answered" /> Answered</li>
            <li><span className="swatch review" /> Marked for review</li>
            <li><span className="swatch empty" /> Not answered</li>
          </ul>
        </aside>
      </div>

      {confirmSubmit && (
        <div className="modal-backdrop" role="dialog" aria-modal="true">
          <div className="modal card">
            <h2>End examination?</h2>
            <p>You have answered <strong>{answeredCount}</strong> of {exam.items.length} questions. Once submitted you cannot make further changes.</p>
            <div className="modal-actions">
              <button type="button" onClick={() => setConfirmSubmit(false)}>Keep working</button>
              <button type="button" className="danger" onClick={() => { setConfirmSubmit(false); void exam.submit(); }}>End Exam</button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
