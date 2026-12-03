"use client";

import { useEffect, useMemo, useRef, useState } from "react";
import { AlertTriangle, BookOpen, CheckCircle2, ChevronLeft, ChevronRight, Clock, CloudOff, Flag, Grid3x3, ListChecks, Loader2, Send } from "lucide-react";
import { toast } from "sonner";
import {
  AlertDialog, AlertDialogCancel, AlertDialogContent, AlertDialogDescription, AlertDialogFooter, AlertDialogHeader, AlertDialogTitle,
} from "@/components/ui/alert-dialog";
import { Button } from "@/components/ui/button";
import { Sheet, SheetContent, SheetTitle } from "@/components/ui/sheet";
import { SpeechPlayer } from "@/components/shared/speech-player";
import { ProgressBar } from "@/components/shared/progress";
import { errorMessage } from "@/lib/api/client";
import { testsApi, type Attempt, type QuestionDto, type TestDetail, type TestResult } from "@/lib/api/learning";
import { SKILLS } from "@/lib/skills";
import { cn } from "@/lib/utils";
import { PassagePanel } from "./passage-panel";
import { QuestionInput } from "./question-input";
import { useAttemptAutosave, type SaveState } from "./use-attempt-autosave";

export function TestRunner({
  test,
  attempt,
  onSubmitted,
  maxListeningPlays = 2,
  headerExtra,
  mode,
}: {
  test: TestDetail;
  attempt: Attempt;
  onSubmitted: (result: TestResult) => void;
  maxListeningPlays?: number;
  headerExtra?: React.ReactNode;
  /** Practice: replay/speed/no timer. Exam: official rules. Undefined (placement): limited replays. */
  mode?: "Practice" | "Exam";
}) {
  const { answers, update, flush, state, setCurrent, clearLocal } = useAttemptAutosave(attempt);
  const sections = test.sections;
  const allQuestions = useMemo(() => sections.flatMap((s) => s.questions.map((q) => ({ q, sectionIndex: sections.indexOf(s) }))), [sections]);

  const initialSection = useMemo(() => {
    const idx = allQuestions.findIndex((x) => x.q.id === attempt.currentQuestionId);
    return idx >= 0 ? allQuestions[idx].sectionIndex : 0;
  }, [allQuestions, attempt.currentQuestionId]);

  const [sectionIndex, setSectionIndex] = useState(initialSection);
  const [mobilePane, setMobilePane] = useState<"passage" | "questions">("questions");
  const [navOpen, setNavOpen] = useState(false);
  const [confirmOpen, setConfirmOpen] = useState(false);
  const [submitting, setSubmitting] = useState(false);
  const section = sections[sectionIndex];
  const topRef = useRef<HTMLDivElement>(null);
  const splitRef = useRef<HTMLDivElement>(null);
  const [leftPct, setLeftPct] = useState(50);

  function startDrag(e: React.PointerEvent) {
    const el = splitRef.current;
    if (!el) return;
    e.currentTarget.setPointerCapture(e.pointerId);
    const move = (ev: PointerEvent) => {
      const r = el.getBoundingClientRect();
      setLeftPct(Math.min(70, Math.max(30, ((ev.clientX - r.left) / r.width) * 100)));
    };
    const up = () => { window.removeEventListener("pointermove", move); window.removeEventListener("pointerup", up); };
    window.addEventListener("pointermove", move);
    window.addEventListener("pointerup", up);
  }

  const answered = allQuestions.filter(({ q }) => (answers[q.id]?.value ?? "").trim() !== "").length;
  const flagged = allQuestions.filter(({ q }) => answers[q.id]?.isFlagged).length;
  const total = allQuestions.length;

  async function submit() {
    setSubmitting(true);
    try {
      await flush().catch(() => {}); // best effort; server scores what it has
      const result = await testsApi.submit(attempt.id);
      clearLocal();
      onSubmitted(result);
    } catch (e) {
      toast.error(errorMessage(e));
      setSubmitting(false);
    }
  }

  // Countdown (server is authoritative; this only drives the UI and auto-submit).
  const [remaining, setRemaining] = useState<number | null>(attempt.remainingSeconds);
  useEffect(() => {
    if (remaining === null) return;
    const t = setTimeout(() => {
      const next = remaining - 1;
      setRemaining(next);
      if (next <= 0) { toast.info("Hết thời gian – bài làm đang được nộp."); submit(); }
    }, remaining <= 0 ? 0 : 1000);
    return () => clearTimeout(t);
  }, [remaining]); // eslint-disable-line react-hooks/exhaustive-deps

  function goSection(i: number) {
    setSectionIndex(i);
    setMobilePane("questions");
    const firstQ = sections[i].questions[0];
    if (firstQ) setCurrent(firstQ.id);
    topRef.current?.scrollIntoView({ behavior: "smooth", block: "start" });
  }

  function jumpTo(questionId: string) {
    const target = allQuestions.find((x) => x.q.id === questionId);
    if (!target) return;
    if (target.sectionIndex !== sectionIndex) setSectionIndex(target.sectionIndex);
    setNavOpen(false);
    setMobilePane("questions");
    setCurrent(questionId);
    setTimeout(() => document.getElementById(`q-${questionId}`)?.scrollIntoView({ behavior: "smooth", block: "center" }), 60);
  }

  const hasPassage = !!section.passage;
  const isListening = section.skill === "Listening" && (section.audioUrl || section.speechScript);

  return (
    <div ref={topRef} className="scroll-mt-20">
      {/* Sticky test bar */}
      <div className="sticky top-16 z-10 -mx-4 mb-4 border-b border-border/60 bg-background/90 px-4 py-3 backdrop-blur sm:-mx-6 sm:px-6 lg:-mx-8 lg:px-8">
        <div className="flex flex-wrap items-center gap-x-4 gap-y-2">
          <div className="min-w-0 flex-1">
            <p className="truncate font-semibold">{test.title}</p>
            <div className="mt-1 flex items-center gap-3">
              <ProgressBar value={(answered / Math.max(1, total)) * 100} className="h-1.5 max-w-48" label="Tiến độ làm bài" />
              <span className="text-xs text-muted-foreground tabular">{answered}/{total} câu</span>
              <SaveIndicator state={state} />
            </div>
          </div>
          {headerExtra}
          {remaining !== null && <Timer seconds={remaining} />}
          <Button variant="outline" size="sm" className="xl:hidden" onClick={() => setNavOpen(true)}>
            <Grid3x3 /> Câu hỏi
          </Button>
          <Button size="sm" onClick={() => setConfirmOpen(true)} disabled={submitting}>
            {submitting ? <Loader2 className="animate-spin" /> : <Send />} Nộp bài
          </Button>
        </div>
        {sections.length > 1 && (
          <div className="no-scrollbar mt-3 flex gap-2 overflow-x-auto">
            {sections.map((s, i) => {
              const meta = SKILLS[s.skill];
              const done = s.questions.filter((q) => (answers[q.id]?.value ?? "").trim() !== "").length;
              return (
                <button
                  key={s.id}
                  onClick={() => goSection(i)}
                  className={cn(
                    "flex h-9 shrink-0 items-center gap-2 rounded-full border px-3.5 text-sm font-medium transition-colors",
                    i === sectionIndex ? "border-primary bg-primary text-primary-foreground" : "border-border bg-card hover:border-primary/40",
                  )}
                >
                  <meta.icon className="size-4" />
                  {s.title}
                  <span className={cn("text-xs tabular", i === sectionIndex ? "text-primary-foreground/80" : "text-muted-foreground")}>{done}/{s.questions.length}</span>
                </button>
              );
            })}
          </div>
        )}
      </div>

      <div className="grid grid-cols-1 gap-6 xl:grid-cols-[1fr_260px]">
        <div className="min-w-0">
          <div className="mb-4">
            <h2 className="text-lg font-semibold">{section.title}</h2>
            {section.instructions && <p className="text-sm text-muted-foreground">{section.instructions}</p>}
          </div>

          {isListening && (
            <SpeechPlayer audioUrl={section.audioUrl} script={section.speechScript} title={section.title} className="mb-5"
              mode={mode === "Exam" ? "exam" : "practice"} maxPlays={mode === "Practice" ? undefined : maxListeningPlays} />
          )}

          {hasPassage && (
            <div className="mb-4 grid grid-cols-2 gap-1 rounded-xl bg-muted p-1 lg:hidden">
              {(["passage", "questions"] as const).map((p) => (
                <button key={p} onClick={() => setMobilePane(p)}
                  className={cn("flex h-10 items-center justify-center gap-2 rounded-lg text-sm font-medium", mobilePane === p ? "bg-card shadow-sm" : "text-muted-foreground")}>
                  {p === "passage" ? <><BookOpen className="size-4" /> Bài đọc</> : <><ListChecks className="size-4" /> Câu hỏi</>}
                </button>
              ))}
            </div>
          )}

          <div ref={splitRef} className={cn(hasPassage && "lg:grid lg:grid-cols-[minmax(0,var(--left))_20px_minmax(0,1fr)]")} style={hasPassage ? ({ "--left": `${leftPct}%` } as React.CSSProperties) : undefined}>
            {hasPassage && (
              <article className={cn("rounded-2xl border border-border/70 bg-card p-5 shadow-card lg:sticky lg:top-44 lg:max-h-[calc(100dvh-12rem)] lg:overflow-y-auto",
                mobilePane !== "passage" && "hidden lg:block")}>
                <PassagePanel key={section.id} markdown={section.passage!} storageKey={`hl:${attempt.id}:${section.id}`} />
              </article>
            )}
            {hasPassage && (
              <div role="separator" aria-orientation="vertical" aria-label="Kéo để đổi kích thước" onPointerDown={startDrag}
                onKeyDown={(e) => { if (e.key === "ArrowLeft") setLeftPct((p) => Math.max(30, p - 5)); if (e.key === "ArrowRight") setLeftPct((p) => Math.min(70, p + 5)); }}
                tabIndex={0} className="group sticky top-44 hidden h-[calc(100dvh-12rem)] cursor-col-resize items-center justify-center lg:flex">
                <span className="h-16 w-1.5 rounded-full bg-border transition-colors group-hover:bg-primary/50 group-focus-visible:bg-primary" />
              </div>
            )}
            <div className={cn("space-y-4", hasPassage && mobilePane !== "questions" && "hidden lg:block")}>
              {section.questions.map((q, i) => (
                <QuestionCard
                  key={q.id}
                  question={q}
                  showGroup={!!q.groupInstruction && q.groupInstruction !== section.questions[i - 1]?.groupInstruction}
                  value={answers[q.id]?.value ?? null}
                  flagged={answers[q.id]?.isFlagged ?? false}
                  onChange={(v) => { setCurrent(q.id); update(q.id, { value: v }); }}
                  onFlag={() => update(q.id, { isFlagged: !(answers[q.id]?.isFlagged ?? false), value: answers[q.id]?.value ?? null })}
                />
              ))}
            </div>
          </div>

          <div className="mt-6 flex items-center justify-between gap-3">
            <Button variant="outline" onClick={() => goSection(sectionIndex - 1)} disabled={sectionIndex === 0}>
              <ChevronLeft /> Phần trước
            </Button>
            {sectionIndex < sections.length - 1 ? (
              <Button onClick={() => goSection(sectionIndex + 1)}>Phần tiếp theo <ChevronRight /></Button>
            ) : (
              <Button onClick={() => setConfirmOpen(true)} disabled={submitting}><Send /> Nộp bài</Button>
            )}
          </div>
        </div>

        <aside className="hidden xl:block">
          <div className="sticky top-44 rounded-2xl border border-border/70 bg-card p-4 shadow-card">
            <Navigator sections={test.sections} answers={answers} onJump={jumpTo} />
          </div>
        </aside>
      </div>

      <Sheet open={navOpen} onOpenChange={setNavOpen}>
        <SheetContent side="bottom" className="max-h-[75dvh] overflow-y-auto rounded-t-3xl p-5">
          <SheetTitle>Danh sách câu hỏi</SheetTitle>
          <Navigator sections={test.sections} answers={answers} onJump={jumpTo} />
        </SheetContent>
      </Sheet>

      <AlertDialog open={confirmOpen} onOpenChange={setConfirmOpen}>
        <AlertDialogContent>
          <AlertDialogHeader>
            <AlertDialogTitle>Nộp bài?</AlertDialogTitle>
            <AlertDialogDescription>
              Bạn đã trả lời {answered}/{total} câu.
              {total - answered > 0 && <> Còn <b>{total - answered} câu chưa trả lời</b>.</>}
              {flagged > 0 && <> Có {flagged} câu đang được đánh dấu xem lại.</>} Sau khi nộp, bạn không thể sửa câu trả lời.
            </AlertDialogDescription>
          </AlertDialogHeader>
          <AlertDialogFooter>
            <AlertDialogCancel>Làm tiếp</AlertDialogCancel>
            <Button onClick={() => { setConfirmOpen(false); submit(); }} disabled={submitting}>
              {submitting && <Loader2 className="animate-spin" />} Nộp bài
            </Button>
          </AlertDialogFooter>
        </AlertDialogContent>
      </AlertDialog>
    </div>
  );
}

function QuestionCard({ question, showGroup, value, flagged, onChange, onFlag }: {
  question: QuestionDto; showGroup: boolean; value: string | null; flagged: boolean; onChange: (v: string | null) => void; onFlag: () => void;
}) {
  return (
    <div className="space-y-3">
      {showGroup && <p className="rounded-xl bg-primary-soft px-3.5 py-2 text-sm font-medium text-secondary-foreground">{question.groupInstruction}</p>}
      <div id={`q-${question.id}`} className={cn("scroll-mt-48 rounded-2xl border bg-card p-4 shadow-card transition-colors sm:p-5", flagged ? "border-warning/60" : "border-border/70")}>
        <div className="mb-3 flex items-start gap-3">
          <span className="grid size-8 shrink-0 place-items-center rounded-lg bg-muted text-sm font-bold tabular">{question.number}</span>
          <p className="flex-1 pt-1 text-[15px] leading-relaxed whitespace-pre-line">{question.prompt}</p>
          <button
            type="button"
            onClick={onFlag}
            aria-pressed={flagged}
            aria-label={flagged ? "Bỏ đánh dấu" : "Đánh dấu xem lại"}
            className={cn("grid size-9 shrink-0 place-items-center rounded-lg transition-colors", flagged ? "bg-warning/20 text-[oklch(0.5_0.12_70)]" : "text-muted-foreground hover:bg-muted")}
          >
            <Flag className="size-4" fill={flagged ? "currentColor" : "none"} />
          </button>
        </div>
        <QuestionInput question={question} value={value} onChange={onChange} />
      </div>
    </div>
  );
}

function Navigator({ sections, answers, onJump }: { sections: TestDetail["sections"]; answers: Record<string, { value: string | null; isFlagged: boolean }>; onJump: (id: string) => void }) {
  return (
    <div className="space-y-4">
      {sections.map((s) => (
        <div key={s.id}>
          <p className="mb-2 text-xs font-semibold tracking-wide text-muted-foreground uppercase">{s.title}</p>
          <div className="grid grid-cols-6 gap-1.5 sm:grid-cols-8 xl:grid-cols-5">
            {s.questions.map((q) => {
              const a = answers[q.id];
              const done = (a?.value ?? "").trim() !== "";
              return (
                <button key={q.id} onClick={() => onJump(q.id)}
                  className={cn("relative grid h-10 place-items-center rounded-lg border text-sm font-semibold tabular transition-colors",
                    done ? "border-primary bg-primary text-primary-foreground" : "border-border bg-card hover:border-primary/40")}>
                  {q.number}
                  {a?.isFlagged && <span className="absolute -top-1 -right-1 size-2.5 rounded-full bg-warning ring-2 ring-card" />}
                </button>
              );
            })}
          </div>
        </div>
      ))}
      <div className="flex flex-wrap gap-3 border-t border-border pt-3 text-xs text-muted-foreground">
        <span className="flex items-center gap-1.5"><span className="size-3 rounded bg-primary" /> Đã trả lời</span>
        <span className="flex items-center gap-1.5"><span className="size-3 rounded border border-border" /> Chưa trả lời</span>
        <span className="flex items-center gap-1.5"><span className="size-2.5 rounded-full bg-warning" /> Xem lại</span>
      </div>
    </div>
  );
}

function SaveIndicator({ state }: { state: SaveState }) {
  if (state === "idle") return null;
  const map = {
    saving: { icon: Loader2, text: "Đang lưu…", cls: "text-muted-foreground", spin: true },
    saved: { icon: CheckCircle2, text: "Đã lưu", cls: "text-success", spin: false },
    offline: { icon: CloudOff, text: "Mất kết nối – sẽ tự lưu lại", cls: "text-warning", spin: false },
    error: { icon: AlertTriangle, text: "Chưa lưu được – đang thử lại", cls: "text-destructive", spin: false },
  }[state];
  const Icon = map.icon;
  return (
    <span className={cn("flex items-center gap-1 text-xs", map.cls)} role="status" aria-live="polite">
      <Icon className={cn("size-3.5", map.spin && "animate-spin")} /> {map.text}
    </span>
  );
}

function Timer({ seconds }: { seconds: number }) {
  const m = Math.floor(Math.max(0, seconds) / 60);
  const s = Math.max(0, seconds) % 60;
  const low = seconds <= 300;
  return (
    <span className={cn("flex h-9 items-center gap-1.5 rounded-xl border px-3 text-sm font-semibold tabular",
      low ? "border-destructive/30 bg-destructive/10 text-destructive" : "border-border bg-card")} role="timer" aria-live={low ? "polite" : "off"}>
      <Clock className="size-4" /> {String(m).padStart(2, "0")}:{String(s).padStart(2, "0")}
    </span>
  );
}
