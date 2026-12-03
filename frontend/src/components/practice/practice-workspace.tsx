"use client";

import Link from "next/link";
import { useState } from "react";
import { useRouter } from "next/navigation";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { ArrowLeft, Clock, GraduationCap, Loader2, Timer } from "lucide-react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { ErrorState, PageSkeleton } from "@/components/shared/feedback";
import { TestRunner } from "@/components/tests/test-runner";
import { errorMessage } from "@/lib/api/client";
import { testsApi, type Attempt, type AttemptMode } from "@/lib/api/learning";
import { cn } from "@/lib/utils";

/** Mode selection + test runner for Listening/Reading practice. Results open at /results/[attemptId]. */
export function PracticeWorkspace({ testId, backHref }: { testId: string; backHref: string }) {
  const router = useRouter();
  const qc = useQueryClient();
  const test = useQuery({ queryKey: ["test", testId], queryFn: () => testsApi.get(testId), staleTime: Infinity });
  const summary = useQuery({ queryKey: ["tests", "summary-one", testId], queryFn: async () => (await testsApi.list()).find((t) => t.id === testId) ?? null });
  const [attempt, setAttempt] = useState<Attempt | null>(null);
  const [mode, setMode] = useState<AttemptMode>("Practice");

  const start = useMutation({ mutationFn: (m: AttemptMode) => testsApi.start(testId, m), onSuccess: setAttempt, onError: (e) => toast.error(errorMessage(e)) });
  const resume = useMutation({ mutationFn: (id: string) => testsApi.attempt(id), onSuccess: (a) => (a.status === "InProgress" ? setAttempt(a) : router.push(`/results/${a.id}`)), onError: (e) => toast.error(errorMessage(e)) });
  const abandon = useMutation({ mutationFn: (id: string) => testsApi.abandon(id), onSuccess: () => summary.refetch() });

  if (test.isPending) return <PageSkeleton />;
  if (test.isError) return <ErrorState error={test.error} onRetry={() => test.refetch()} />;
  const t = test.data;

  if (attempt)
    return (
      <TestRunner
        test={t} attempt={attempt} mode={attempt.mode}
        headerExtra={<span className={cn("hidden rounded-full px-2.5 py-1 text-xs font-semibold sm:inline", attempt.mode === "Exam" ? "bg-destructive/10 text-destructive" : "bg-primary-soft text-primary")}>{attempt.mode === "Exam" ? "Thi thật" : "Luyện tập"}</span>}
        onSubmitted={(r) => {
          qc.invalidateQueries({ queryKey: ["practice"] });
          qc.invalidateQueries({ queryKey: ["tests"] });
          qc.invalidateQueries({ queryKey: ["dashboard"] });
          qc.setQueryData(["result", r.attemptId], r);
          router.push(`/results/${r.attemptId}`);
        }}
      />
    );

  const inProgress = summary.data?.inProgressAttemptId;
  const qCount = t.sections.reduce((n, s) => n + s.questions.length, 0);
  const isListening = t.category === "Listening";

  return (
    <div className="mx-auto max-w-3xl space-y-6">
      <Link href={backHref} className="inline-flex items-center gap-1.5 text-sm text-muted-foreground hover:text-foreground"><ArrowLeft className="size-4" /> Quay lại</Link>
      <div>
        <p className="text-sm text-muted-foreground">{t.level} · {qCount} câu · {t.durationMinutes} phút</p>
        <h1 className="text-2xl font-bold">{t.title}</h1>
        <p className="mt-1 text-muted-foreground">{t.description}</p>
      </div>

      {inProgress && (
        <div className="flex flex-col gap-3 rounded-2xl border border-info/30 bg-info/5 p-4 sm:flex-row sm:items-center sm:justify-between">
          <p className="text-sm">Bạn có một lượt làm bài chưa hoàn thành. Câu trả lời đã được lưu.</p>
          <div className="flex gap-2">
            <Button variant="ghost" size="sm" onClick={() => abandon.mutate(inProgress)} disabled={abandon.isPending}>Hủy lượt này</Button>
            <Button size="sm" onClick={() => resume.mutate(inProgress)} disabled={resume.isPending}>{resume.isPending && <Loader2 className="animate-spin" />} Làm tiếp</Button>
          </div>
        </div>
      )}

      <div className="grid gap-3 sm:grid-cols-2">
        {([
          { m: "Practice" as const, icon: GraduationCap, title: "Luyện tập", points: isListening ? ["Nghe lại không giới hạn", "Tạm dừng, tua, đổi tốc độ", "Không giới hạn thời gian"] : ["Không giới hạn thời gian", "Tô sáng & tra từ", "Phù hợp khi mới làm quen"] },
          { m: "Exam" as const, icon: Timer, title: "Thi thật", points: isListening ? ["Chỉ nghe một lần, không tạm dừng", `Giới hạn ${t.durationMinutes} phút`, "Tự nộp khi hết giờ"] : [`Giới hạn ${t.durationMinutes} phút`, "Tự nộp khi hết giờ", "Đo tốc độ đọc thực tế"] },
        ]).map((o) => (
          <button key={o.m} onClick={() => setMode(o.m)} aria-pressed={mode === o.m}
            className={cn("rounded-2xl border p-4 text-left transition-colors", mode === o.m ? "border-primary bg-primary-soft ring-1 ring-primary" : "border-border/70 bg-card hover:border-primary/40")}>
            <p className="mb-2 flex items-center gap-2 font-semibold"><o.icon className="size-5 text-primary" />{o.title}</p>
            <ul className="space-y-1 text-sm text-muted-foreground">{o.points.map((p) => <li key={p}>• {p}</li>)}</ul>
          </button>
        ))}
      </div>

      <div className="rounded-2xl bg-muted/50 p-4 text-sm text-muted-foreground">
        <p className="flex items-center gap-2 font-medium text-foreground"><Clock className="size-4" /> Lưu ý</p>
        <p className="mt-1">Câu trả lời được tự động lưu. Đáp án và {isListening ? "transcript" : "giải thích"} chỉ hiển thị sau khi bạn nộp bài.</p>
      </div>

      <Button size="lg" className="w-full sm:w-auto" onClick={() => start.mutate(mode)} disabled={start.isPending || !!inProgress}>
        {start.isPending && <Loader2 className="animate-spin" />} Bắt đầu ({mode === "Exam" ? "thi thật" : "luyện tập"})
      </Button>
    </div>
  );
}
