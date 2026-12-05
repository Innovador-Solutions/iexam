import type { PaperItem, PaperOption } from "../api/types";

/** Options arranged in the candidate's per-paper display order (from item.optionOrder). */
export function orderedOptions(item: PaperItem): PaperOption[] {
  const byIndex = new Map(item.options.map((o) => [o.canonicalIndex, o]));
  const order = item.optionOrder
    .split(",")
    .map((s) => Number.parseInt(s.trim(), 10))
    .filter((n) => Number.isInteger(n));
  const seq = order.map((idx) => byIndex.get(idx)).filter((o): o is PaperOption => o !== undefined);
  // Fall back to canonical order if optionOrder is missing/partial.
  return seq.length === item.options.length ? seq : [...item.options].sort((a, b) => a.canonicalIndex - b.canonicalIndex);
}

export function isSelected(selectedMask: number, canonicalIndex: number): boolean {
  return (selectedMask & (1 << canonicalIndex)) !== 0;
}

/** True/False (0) and Single (1) are single-select; Multiple (2) is multi-select. */
export function isMultiSelect(item: PaperItem): boolean {
  return item.type === 2;
}

/** Toggle an option, returning the new canonical selection mask. */
export function toggleOption(item: PaperItem, selectedMask: number, canonicalIndex: number): number {
  const bit = 1 << canonicalIndex;
  if (isMultiSelect(item)) {
    return selectedMask ^ bit; // add/remove
  }
  // Single-select: picking an option replaces any previous choice.
  return selectedMask === bit ? 0 : bit;
}

export function isAnswered(selectedMask: number): boolean {
  return selectedMask !== 0;
}

export function formatClock(msRemaining: number): string {
  const total = Math.max(0, Math.floor(msRemaining / 1000));
  const h = Math.floor(total / 3600);
  const m = Math.floor((total % 3600) / 60);
  const s = total % 60;
  const pad = (n: number) => n.toString().padStart(2, "0");
  return h > 0 ? `${h}:${pad(m)}:${pad(s)}` : `${pad(m)}:${pad(s)}`;
}

export const QUESTION_TYPE_LABEL: Record<number, string> = {
  0: "True / False",
  1: "Single answer",
  2: "Select all that apply",
};
