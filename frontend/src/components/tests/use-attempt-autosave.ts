"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import { ApiError } from "@/lib/api/client";
import { testsApi, type Attempt } from "@/lib/api/learning";

export type SaveState = "idle" | "saving" | "saved" | "offline" | "error";

interface Local { value: string | null; isFlagged: boolean }

/**
 * Keeps answers locally (state + localStorage backup) and syncs them to the server in
 * debounced batches. Unsynced changes survive refreshes and connection loss.
 */
export function useAttemptAutosave(attempt: Attempt) {
  const storageKey = `attempt:${attempt.id}:pending`;
  const [answers, setAnswers] = useState<Record<string, Local>>(() => {
    const base: Record<string, Local> = {};
    for (const a of attempt.answers) base[a.questionId] = { value: a.value, isFlagged: a.isFlagged };
    // Merge unsynced local changes from a previous session (e.g. lost connection then refresh).
    if (typeof window !== "undefined") {
      try {
        const pending = JSON.parse(localStorage.getItem(storageKey) ?? "{}") as Record<string, Local>;
        Object.assign(base, pending);
      } catch { /* ignore corrupted backup */ }
    }
    return base;
  });
  const [state, setState] = useState<SaveState>("idle");
  const [lastSavedAt, setLastSavedAt] = useState<Date | null>(null);
  const pending = useRef<Record<string, Local>>({});
  const current = useRef<string | undefined>(undefined);
  const timer = useRef<ReturnType<typeof setTimeout> | null>(null);
  const inflight = useRef<Promise<void> | null>(null);

  // Restore pending set from storage so it gets flushed.
  useEffect(() => {
    try {
      pending.current = JSON.parse(localStorage.getItem(storageKey) ?? "{}");
      if (Object.keys(pending.current).length) schedule(0);
    } catch { /* ignore */ }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  const persistLocal = useCallback(() => {
    try {
      if (Object.keys(pending.current).length) localStorage.setItem(storageKey, JSON.stringify(pending.current));
      else localStorage.removeItem(storageKey);
    } catch { /* storage full or disabled */ }
  }, [storageKey]);

  const flush = useCallback(async (): Promise<void> => {
    if (inflight.current) await inflight.current;
    const batch = pending.current;
    if (Object.keys(batch).length === 0) return;
    pending.current = {};
    setState("saving");
    const run = (async () => {
      try {
        await testsApi.save(attempt.id, {
          answers: Object.entries(batch).map(([questionId, v]) => ({ questionId, value: v.value, isFlagged: v.isFlagged })),
          currentQuestionId: current.current,
        });
        setState("saved");
        setLastSavedAt(new Date());
        persistLocal();
      } catch (e) {
        // Put the batch back (newer edits win) and retry later.
        pending.current = { ...batch, ...pending.current };
        persistLocal();
        if (e instanceof ApiError && e.status === 409) { setState("error"); throw e; }
        setState(e instanceof ApiError && e.isNetwork ? "offline" : "error");
        schedule(5000);
      }
    })();
    inflight.current = run;
    try { await run; } finally { inflight.current = null; }
  }, [attempt.id, persistLocal]); // eslint-disable-line react-hooks/exhaustive-deps

  function schedule(ms: number) {
    if (timer.current) clearTimeout(timer.current);
    timer.current = setTimeout(() => { flush().catch(() => {}); }, ms);
  }

  const update = useCallback((questionId: string, patch: Partial<Local>) => {
    setAnswers((prev) => {
      const next = { ...(prev[questionId] ?? { value: null, isFlagged: false }), ...patch };
      pending.current[questionId] = next;
      persistLocal();
      return { ...prev, [questionId]: next };
    });
    schedule(1200);
  }, [persistLocal]); // eslint-disable-line react-hooks/exhaustive-deps

  const setCurrent = useCallback((id: string) => { current.current = id; }, []);

  // Flush when the tab is hidden / page unloads, and when connectivity returns.
  useEffect(() => {
    const onHide = () => { if (document.visibilityState === "hidden") flush().catch(() => {}); };
    const onOnline = () => flush().catch(() => {});
    document.addEventListener("visibilitychange", onHide);
    window.addEventListener("online", onOnline);
    return () => {
      document.removeEventListener("visibilitychange", onHide);
      window.removeEventListener("online", onOnline);
      if (timer.current) clearTimeout(timer.current);
    };
  }, [flush]);

  const clearLocal = useCallback(() => { try { localStorage.removeItem(storageKey); } catch { /* */ } }, [storageKey]);

  return { answers, update, flush, state, lastSavedAt, setCurrent, clearLocal };
}
