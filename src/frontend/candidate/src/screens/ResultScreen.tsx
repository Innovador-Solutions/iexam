import type { ResultOutcome, SubmitResponse } from "../api/types";

const OUTCOME_LABEL: Record<ResultOutcome, string> = {
  0: "Pass",
  1: "Fail",
  2: "Absent",
  3: "Disqualified",
  4: "Withheld",
};

export function ResultScreen({ result }: { result: SubmitResponse }) {
  if (!result.released) {
    return (
      <section className="card center narrow">
        <div className="result-icon submitted">✓</div>
        <h1>Examination submitted</h1>
        <p className="muted">{result.message}</p>
      </section>
    );
  }

  const pass = result.outcome === 0;
  return (
    <section className="card center narrow">
      <div className={`result-icon ${pass ? "pass" : "fail"}`}>{pass ? "✓" : "•"}</div>
      <h1>{OUTCOME_LABEL[result.outcome]}</h1>
      <div className="score">
        <span className="score-pct">{result.percent.toFixed(1)}%</span>
        <span className="muted">{result.obtained} / {result.totalMarks} marks</span>
      </div>
      {result.grade && <p className="grade">Grade <strong>{result.grade}</strong></p>}
      <p className="muted small">An official result card will be issued by the Board.</p>
    </section>
  );
}
