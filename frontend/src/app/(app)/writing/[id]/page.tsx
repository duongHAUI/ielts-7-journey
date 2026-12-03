"use client";

import Link from "next/link";
import { useCallback, useEffect, useRef, useState } from "react";
import { useParams } from "next/navigation";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { AlertTriangle, ArrowLeft, CheckCircle2, ChevronDown, Clock, CloudOff, Loader2, Save, Sparkles } from "lucide-react";
import { toast } from "sonner";
import {
  AlertDialog, AlertDialogCancel, AlertDialogContent, AlertDialogDescription, AlertDialogFooter, AlertDialogHeader, AlertDialogTitle,
} from "@/components/ui/alert-dialog";
import { Button } from "@/components/ui/button";
import { Dialog, DialogContent, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { Input } from "@/components/ui/input";
import { Textarea } from "@/components/ui/textarea";
import { EmptyState, ErrorState, PageSkeleton } from "@/components/shared/feedback";
import { AiStatusBanner } from "@/components/writing/ai-status";
import { EvaluationPanel } from "@/components/writing/evaluation-panel";
import { Task1Visual, TutorPanel, VersionsPanel } from "@/components/writing/side-panels";
import { ApiError, errorMessage } from "@/lib/api/client";
import { TASK_LABEL, countWords, writingApi, type Submission } from "@/lib/api/writing";
import { cn } from "@/lib/utils";

type SaveState = "idle" | "saving" | "saved" | "offline" | "error";

export default function WritingWorkspacePage() {
  const { id } = useParams<{ id: string }>();
  const q = useQuery({ queryKey: ["writing", "submission", id], queryFn: () => writingApi.get(id) });
  if (q.isPending) return <PageSkeleton />;
  if (q.isError) return <ErrorState error={q.error} onRetry={() => q.refetch()} />;
  return <Workspace key={id} initial={q.data} />;
}

function backupKey(id: string) { return `writing:${id}:draft`; }

function Workspace({ initial }: { initial: Submission }) {
  const qc = useQueryClient();
  const live = useQuery({ queryKey: ["writing", "submission", initial.id], queryFn: () => writingApi.get(initial.id), initialData: initial });
  const s = live.data ?? initial;
  // Restore an unsynced local draft (e.g. lost connection then refresh) if it is newer than the server copy.
  const [text, setText] = useState(() => {
    if (typeof window === "undefined") return initial.currentText;
    try {
      const b = JSON.parse(localStorage.getItem(backupKey(initial.id)) ?? "null") as { text: string; at: string } | null;
      return b && new Date(b.at) > new Date(initial.updatedAt) && b.text !== initial.currentText ? b.text : initial.currentText;
    } catch { return initial.currentText; }
  });
  const [state, setState] = useState<SaveState>("idle");
  const [mobileTab, setMobileTab] = useState<"prompt" | "write" | "feedback" | "versions" | "tutor">("write");
  const [sideTab, setSideTab] = useState<"feedback" | "versions" | "tutor">(initial.latestEvaluation ? "feedback" : "tutor");
  const [askSentence, setAskSentence] = useState<string | null>(null);
  const [confirmOpen, setConfirmOpen] = useState(false);
  const [noteOpen, setNoteOpen] = useState(false);
  const [note, setNote] = useState("");
  const [elapsed, setElapsed] = useState(initial.timeSpentSeconds);
  const lastSent = useRef(initial.currentText);
  const textRef = useRef(text);
  const [savedText, setSavedText] = useState(initial.currentText);
  const unsentSeconds = useRef(0);
  const timer = useRef<ReturnType<typeof setTimeout> | null>(null);

  // Active writing time (only counts while the tab is visible).
  useEffect(() => {
    const t = setInterval(() => { if (document.visibilityState === "visible") { setElapsed((e) => e + 1); unsentSeconds.current += 1; } }, 1000);
    return () => clearInterval(t);
  }, []);

  const save = useCallback(async (mode: "autosave" | "manual", noteText?: string) => {
    const current = textRef.current;
    if (mode === "autosave" && current === lastSent.current && unsentSeconds.current < 60) return;
    setState("saving");
    try {
      const secs = Math.min(600, unsentSeconds.current);
      unsentSeconds.current -= secs;
      const res = await writingApi.save(initial.id, { text: current, mode, note: noteText, elapsedSeconds: secs });
      lastSent.current = current;
      setSavedText(current);
      qc.setQueryData(["writing", "submission", initial.id], res);
      localStorage.removeItem(backupKey(initial.id));
      setState("saved");
      if (mode === "manual") toast.success(`Đã lưu phiên bản v${res.revisions[0]?.versionNumber ?? ""}`);
    } catch (e) {
      setState(e instanceof ApiError && e.isNetwork ? "offline" : "error");
      if (mode === "manual") toast.error(errorMessage(e));
    }
  }, [initial.id, qc]);

  useEffect(() => {
    textRef.current = text;
    if (text !== lastSent.current) {
      try { localStorage.setItem(backupKey(initial.id), JSON.stringify({ text, at: new Date().toISOString() })); } catch { /* */ }
      if (timer.current) clearTimeout(timer.current);
      timer.current = setTimeout(() => save("autosave"), 2000);
    }
  }, [text, initial.id, save]);

  useEffect(() => {
    const flush = () => { if (document.visibilityState === "hidden") save("autosave"); };
    const online = () => save("autosave");
    document.addEventListener("visibilitychange", flush);
    window.addEventListener("online", online);
    return () => { document.removeEventListener("visibilitychange", flush); window.removeEventListener("online", online); };
  }, [save]);

  const evaluate = useMutation({
    mutationFn: async () => { await save("autosave"); return writingApi.evaluate(initial.id); },
    onSuccess: (res) => {
      qc.setQueryData(["writing", "submission", initial.id], res);
      qc.invalidateQueries({ queryKey: ["writing", "dashboard"] });
      qc.invalidateQueries({ queryKey: ["dashboard"] });
      setSideTab("feedback"); setMobileTab("feedback");
      toast.success(res.latestEvaluation?.isDemo ? "Đã chấm (chế độ DEMO)" : "AI đã chấm xong bài viết của bạn");
    },
    onError: (e) => { toast.error(errorMessage(e)); live.refetch(); },
  });

  const words = countWords(text);
  const enough = words >= s.minWords;
  const canEvaluate = s.aiConfigured || s.demoAllowed;
  const ev = s.latestEvaluation;
  const evalIsStale = ev && s.revisions.length > 0 && (s.revisions[0].versionNumber !== ev.revisionVersion || text !== savedText);
  const ask = (sentence: string) => { setAskSentence(sentence); setSideTab("tutor"); setMobileTab("tutor"); };
  // Rewrites change the server text: flush local edits first, then sync the editor with the new version.
  const rewrite = async (correctionId: string, newText: string) => {
    await save("autosave");
    await writingApi.rewrite(initial.id, correctionId, newText);
    const fresh = await writingApi.get(initial.id);
    qc.setQueryData(["writing", "submission", initial.id], fresh);
    lastSent.current = fresh.currentText;
    textRef.current = fresh.currentText;
    setSavedText(fresh.currentText);
    setText(fresh.currentText);
  };

  const promptBlock = (
    <section className="space-y-3 rounded-2xl border border-border/70 bg-card p-4 shadow-card">
      <p className="text-sm leading-relaxed whitespace-pre-line">{s.promptText}</p>
      {s.visualJson && <Task1Visual json={s.visualJson} />}
      {(s.guidance.length > 0 || s.usefulPhrases.length > 0) && (
        <details className="group rounded-xl bg-muted/50 p-3 text-sm" open={s.taskType === "Sentences" || s.taskType === "Paragraph"}>
          <summary className="flex cursor-pointer items-center justify-between font-medium">Gợi ý cách viết <ChevronDown className="size-4 transition-transform group-open:rotate-180" /></summary>
          {s.guidance.length > 0 && <ul className="mt-2 list-disc space-y-1 pl-5">{s.guidance.map((g) => <li key={g}>{g}</li>)}</ul>}
          {s.usefulPhrases.length > 0 && (
            <div className="mt-3 flex flex-wrap gap-1.5">
              {s.usefulPhrases.map((p) => <button key={p} type="button" onClick={() => setText((t) => (t.trimEnd() + (t.trim() ? " " : "") + p.replace(/…$/, "")).trimStart())}
                className="rounded-lg bg-card px-2 py-1 text-xs shadow-sm hover:text-primary" title="Chèn vào bài">{p}</button>)}
            </div>
          )}
        </details>
      )}
    </section>
  );

  const editor = (
    <section className="flex flex-col gap-2">
      <Textarea
        value={text} onChange={(e) => setText(e.target.value)} disabled={s.status === "Evaluating" || evaluate.isPending}
        spellCheck={false} aria-label="Bài viết" placeholder="Bắt đầu viết ở đây…"
        className="min-h-[50dvh] rounded-2xl bg-card p-4 text-base leading-7 shadow-card md:min-h-[460px]"
      />
      <div className="flex flex-wrap items-center gap-x-4 gap-y-1 text-xs text-muted-foreground">
        <span className={cn("font-semibold tabular", enough ? "text-success" : "text-foreground")}>{words}/{s.minWords} từ</span>
        <span className="tabular">{text.length} ký tự</span>
        <SaveIndicator state={state} />
        {evalIsStale && <span className="text-[oklch(0.5_0.12_70)]">Nhận xét hiện tại dành cho phiên bản v{ev?.revisionVersion} – nộp lại để chấm bản mới</span>}
      </div>
    </section>
  );

  const side = (tab: "feedback" | "versions" | "tutor") =>
    tab === "feedback" ? (ev ? <EvaluationPanel ev={ev} onAsk={ask} onRewrite={rewrite} /> : (
      <EmptyState icon={Sparkles} title="Chưa có nhận xét" description={canEvaluate ? "Viết xong rồi bấm “Nộp chấm” để nhận đánh giá theo 4 tiêu chí và sửa lỗi từng câu." : "AI chưa được cấu hình nên chưa thể chấm bài."} className="py-8" />
    )) : tab === "versions" ? <VersionsPanel s={s} /> : <TutorPanel s={s} sentence={askSentence} onClearSentence={() => setAskSentence(null)} />;

  return (
    <div className="space-y-4">
      <div className="flex flex-col gap-3 lg:flex-row lg:items-center lg:justify-between">
        <div className="min-w-0">
          <Link href="/writing" className="mb-1 inline-flex items-center gap-1.5 text-sm text-muted-foreground hover:text-foreground"><ArrowLeft className="size-4" /> AI Writing Coach</Link>
          <h1 className="truncate text-xl font-bold sm:text-2xl">{s.title}</h1>
          <p className="text-sm text-muted-foreground">{TASK_LABEL[s.taskType]} · tối thiểu {s.minWords} từ · gợi ý {s.suggestedMinutes} phút</p>
        </div>
        <div className="flex flex-wrap items-center gap-2">
          <span className={cn("flex h-9 items-center gap-1.5 rounded-xl border px-3 text-sm tabular", elapsed > s.suggestedMinutes * 60 ? "border-warning/40 text-[oklch(0.5_0.12_70)]" : "border-border")} title="Thời gian viết">
            <Clock className="size-4" />{Math.floor(elapsed / 60)}:{String(elapsed % 60).padStart(2, "0")}
          </span>
          <Button variant="outline" onClick={() => setNoteOpen(true)} disabled={!text.trim()}><Save /> Lưu phiên bản</Button>
          <Button onClick={() => (enough ? evaluate.mutate() : setConfirmOpen(true))} disabled={!canEvaluate || evaluate.isPending || s.status === "Evaluating" || words < 15}>
            {evaluate.isPending ? <Loader2 className="animate-spin" /> : <Sparkles />} {evaluate.isPending ? "Đang chấm…" : ev ? "Chấm lại" : "Nộp chấm"}
          </Button>
        </div>
      </div>

      <AiStatusBanner aiConfigured={s.aiConfigured} demoAllowed={s.demoAllowed} />
      {evaluate.isPending && (
        <div role="status" className="flex items-center gap-3 rounded-2xl border border-primary/20 bg-primary-soft p-4 text-sm">
          <Loader2 className="size-5 animate-spin text-primary" /> {s.aiConfigured ? "AI đang đọc và chấm bài theo 4 tiêu chí IELTS. Việc này có thể mất 30–90 giây…" : "Đang chấm bằng quy tắc DEMO…"}
        </div>
      )}
      {s.status === "Failed" && !evaluate.isPending && (
        <p className="flex items-center gap-2 rounded-2xl border border-destructive/20 bg-destructive/5 p-3 text-sm"><AlertTriangle className="size-4 text-destructive" />Lần chấm trước bị lỗi. Bài viết vẫn được lưu – bạn có thể chấm lại.</p>
      )}

      {/* mobile tabs */}
      <div className="no-scrollbar -mx-4 flex gap-1 overflow-x-auto px-4 xl:hidden">
        {([["prompt", "Đề bài"], ["write", "Viết"], ["feedback", "Nhận xét"], ["versions", "Phiên bản"], ["tutor", "Hỏi AI"]] as const).map(([k, l]) => (
          <button key={k} onClick={() => setMobileTab(k)} aria-pressed={mobileTab === k}
            className={cn("h-9 shrink-0 rounded-full px-3.5 text-sm font-medium", mobileTab === k ? "bg-primary text-primary-foreground" : "bg-muted text-muted-foreground")}>{l}</button>
        ))}
      </div>

      <div className="grid grid-cols-1 gap-6 xl:grid-cols-[minmax(0,1fr)_440px]">
        <div className="min-w-0 space-y-4">
          <div className={cn(mobileTab !== "prompt" && "hidden xl:block")}>{promptBlock}</div>
          <div className={cn(mobileTab !== "write" && "hidden xl:block")}>{editor}</div>
          <div className={cn("xl:hidden", !["feedback", "versions", "tutor"].includes(mobileTab) && "hidden")}>
            <div className="rounded-2xl border border-border/70 bg-card p-4 shadow-card">{side(mobileTab as "feedback" | "versions" | "tutor")}</div>
          </div>
        </div>
        <aside className="hidden xl:block">
          <div className="sticky top-20 flex max-h-[calc(100dvh-6rem)] flex-col rounded-2xl border border-border/70 bg-card p-4 shadow-card">
            <div className="mb-3 grid grid-cols-3 gap-1 rounded-xl bg-muted p-1 text-sm">
              {([["feedback", "Nhận xét"], ["versions", "Phiên bản"], ["tutor", "Hỏi AI"]] as const).map(([k, l]) => (
                <button key={k} onClick={() => setSideTab(k)} className={cn("h-8 rounded-lg font-medium", sideTab === k ? "bg-card shadow-sm" : "text-muted-foreground")}>{l}</button>
              ))}
            </div>
            <div className="min-h-0 flex-1 overflow-y-auto pr-1">{side(sideTab)}</div>
          </div>
        </aside>
      </div>

      <AlertDialog open={confirmOpen} onOpenChange={setConfirmOpen}>
        <AlertDialogContent>
          <AlertDialogHeader>
            <AlertDialogTitle>Bài viết chưa đủ số từ</AlertDialogTitle>
            <AlertDialogDescription>Bài có {words}/{s.minWords} từ. Trong bài thi thật, bài thiếu từ sẽ bị trừ điểm Task Achievement/Response. Bạn vẫn muốn nộp chấm?</AlertDialogDescription>
          </AlertDialogHeader>
          <AlertDialogFooter>
            <AlertDialogCancel>Viết tiếp</AlertDialogCancel>
            <Button onClick={() => { setConfirmOpen(false); evaluate.mutate(); }}>Vẫn nộp chấm</Button>
          </AlertDialogFooter>
        </AlertDialogContent>
      </AlertDialog>

      <Dialog open={noteOpen} onOpenChange={setNoteOpen}>
        <DialogContent>
          <DialogHeader><DialogTitle>Lưu phiên bản mới</DialogTitle></DialogHeader>
          <Input value={note} onChange={(e) => setNote(e.target.value)} placeholder="Ghi chú (vd: Sửa mở bài)" maxLength={200} />
          <DialogFooter><Button onClick={async () => { await save("manual", note.trim() || undefined); setNote(""); setNoteOpen(false); }}><Save /> Lưu</Button></DialogFooter>
        </DialogContent>
      </Dialog>
    </div>
  );
}

function SaveIndicator({ state }: { state: SaveState }) {
  if (state === "idle") return null;
  const m = {
    saving: [Loader2, "Đang lưu…", "", true], saved: [CheckCircle2, "Đã lưu", "text-success", false],
    offline: [CloudOff, "Mất kết nối – đã lưu tạm trên máy, sẽ đồng bộ lại", "text-[oklch(0.5_0.12_70)]", false],
    error: [AlertTriangle, "Chưa lưu được – thử lại sau", "text-destructive", false],
  } as const;
  const [Icon, label, cls, spin] = m[state];
  return <span className={cn("flex items-center gap-1", cls)} role="status"><Icon className={cn("size-3.5", spin && "animate-spin")} />{label}</span>;
}
