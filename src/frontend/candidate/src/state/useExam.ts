import { useCallback, useEffect, useRef, useState } from "react";
import { ApiException, api } from "../api/client";
import type { AnswerEntry, PaperItem, SubmitResponse } from "../api/types";

export type SaveState = "idle" | "saving" | "saved" | "error";
export type ExamPhase = "loading" | "active" | "submitting" | "done" | "error";

export interface AnswerState {
  selectedMask: number;
  markedForReview: boolean;
  clientSeq: number;
}

const AUTOSAVE_MS = 1500;
const HEARTBEAT_MS = 15000;
const TICK_MS = 250;

export function useExam(token: string, attemptId: number, initialDeadlineUtc: string, serverNowUtc: string) {
  const [phase, setPhase] = useState<ExamPhase>("loading");
  const [items, setItems] = useState<PaperItem[]>([]);
  const [answers, setAnswers] = useState<Record<number, AnswerState>>({});
  const [current, setCurrent] = useState(0);
  const [saveState, setSaveState] = useState<SaveState>("idle");
  const [remainingMs, setRemainingMs] = useState<number>(() => Date.parse(initialDeadlineUtc) - Date.parse(serverNowUtc));
  const [result, setResult] = useState<SubmitResponse | null>(null);
  const [error, setError] = useState<string | null>(null);

  const deadlineRef = useRef<number>(Date.parse(initialDeadlineUtc));
  const offsetRef = useRef<number>(Date.parse(serverNowUtc) - Date.now()); // serverNow - clientNow
  const answersRef = useRef<Record<number, AnswerState>>({});
  const dirtyRef = useRef<Set<number>>(new Set());
  const seqRef = useRef<number>(1);
  const savingRef = useRef(false);
  const finishingRef = useRef(false);
  const phaseRef = useRef<ExamPhase>("loading");

  answersRef.current = answers;
  phaseRef.current = phase;

  const serverNow = useCallback(() => Date.now() + offsetRef.current, []);

  // ---- Load the paper + any saved answers ----
  useEffect(() => {
    let cancelled = false;
    (async () => {
      try {
        const paper = await api.paper(token, attemptId);
        if (cancelled) return;
        const map: Record<number, AnswerState> = {};
        let maxSeq = 0;
        for (const a of paper.answers) {
          map[a.slotNo] = { selectedMask: a.selectedMask, markedForReview: a.markedForReview, clientSeq: a.clientSeq };
          maxSeq = Math.max(maxSeq, a.clientSeq);
        }
        seqRef.current = maxSeq + 1;
        deadlineRef.current = Date.parse(paper.deadlineUtc);
        offsetRef.current = Date.parse(paper.serverNowUtc) - Date.now();
        setItems(paper.items);
        setAnswers(map);
        setPhase("active");
      } catch (e) {
        if (cancelled) return;
        setError(e instanceof ApiException ? e.message : "Could not load your paper.");
        setPhase("error");
      }
    })();
    return () => {
      cancelled = true;
    };
  }, [token, attemptId]);

  // ---- Flush dirty answers to the server (idempotent, monotonic clientSeq) ----
  const flush = useCallback(async (): Promise<boolean> => {
    if (savingRef.current || dirtyRef.current.size === 0) return true;
    const slots = [...dirtyRef.current];
    dirtyRef.current.clear();
    const entries: AnswerEntry[] = slots.map((slotNo) => {
      const a = answersRef.current[slotNo];
      const seq = seqRef.current++;
      // Record the seq we sent so a later ACK comparison is meaningful.
      answersRef.current[slotNo] = { ...a, clientSeq: seq };
      return { slotNo, selectedMask: a.selectedMask, markedForReview: a.markedForReview, clientSeq: seq };
    });
    savingRef.current = true;
    setSaveState("saving");
    try {
      await api.saveAnswers(token, attemptId, { entries });
      setSaveState("saved");
      savingRef.current = false;
      return true;
    } catch {
      // Re-mark the slots dirty for the next attempt (unless the candidate has since cleared them).
      for (const s of slots) dirtyRef.current.add(s);
      setSaveState("error");
      savingRef.current = false;
      return false;
    }
  }, [token, attemptId]);

  useEffect(() => {
    const id = window.setInterval(() => {
      if (phaseRef.current === "active") void flush();
    }, AUTOSAVE_MS);
    return () => window.clearInterval(id);
  }, [flush]);

  // ---- Submit / finalize ----
  const finalize = useCallback(async () => {
    if (finishingRef.current) return;
    finishingRef.current = true;
    setPhase("submitting");
    await flush(); // best-effort: persist anything outstanding first
    try {
      const res = await api.submit(token, attemptId);
      setResult(res);
      setPhase("done");
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Could not submit your examination.");
      setPhase("error");
      finishingRef.current = false;
    }
  }, [flush, token, attemptId]);

  // ---- Server-authoritative heartbeat: refresh deadline, offset and attempt status ----
  useEffect(() => {
    const id = window.setInterval(async () => {
      if (phaseRef.current !== "active") return;
      try {
        const hb = await api.heartbeat(token, attemptId);
        deadlineRef.current = Date.parse(hb.deadlineUtc);
        offsetRef.current = Date.parse(hb.serverNowUtc) - Date.now();
        if (hb.status !== 0) {
          // The server finalized the attempt (e.g. auto-submit sweeper) — reconcile by submitting.
          void finalize();
        }
      } catch {
        /* transient; the next tick retries */
      }
    }, HEARTBEAT_MS);
    return () => window.clearInterval(id);
  }, [token, attemptId, finalize]);

  // ---- Clock tick: recompute remaining; auto-submit at zero ----
  useEffect(() => {
    const id = window.setInterval(() => {
      const left = deadlineRef.current - serverNow();
      setRemainingMs(left);
      if (left <= 0 && phaseRef.current === "active") void finalize();
    }, TICK_MS);
    return () => window.clearInterval(id);
  }, [serverNow, finalize]);

  // ---- Answer actions ----
  const setSelection = useCallback((slotNo: number, selectedMask: number) => {
    setAnswers((prev) => {
      const existing = prev[slotNo] ?? { selectedMask: 0, markedForReview: false, clientSeq: 0 };
      return { ...prev, [slotNo]: { ...existing, selectedMask } };
    });
    dirtyRef.current.add(slotNo);
    setSaveState("saving");
  }, []);

  const toggleReview = useCallback((slotNo: number) => {
    setAnswers((prev) => {
      const existing = prev[slotNo] ?? { selectedMask: 0, markedForReview: false, clientSeq: 0 };
      return { ...prev, [slotNo]: { ...existing, markedForReview: !existing.markedForReview } };
    });
    dirtyRef.current.add(slotNo);
    setSaveState("saving");
  }, []);

  const goTo = useCallback(
    (index: number) => {
      setCurrent((i) => {
        const next = Math.max(0, Math.min(items.length - 1, index));
        if (next !== i) void flush();
        return next;
      });
    },
    [items.length, flush],
  );

  return {
    phase,
    items,
    answers,
    current,
    saveState,
    remainingMs,
    result,
    error,
    setSelection,
    toggleReview,
    goTo,
    next: () => goTo(current + 1),
    prev: () => goTo(current - 1),
    submit: finalize,
  };
}
