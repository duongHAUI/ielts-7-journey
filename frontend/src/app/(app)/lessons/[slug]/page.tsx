"use client";

import Link from "next/link";
import { useEffect, useMemo, useRef, useState } from "react";
import { useParams } from "next/navigation";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { ArrowLeft, ArrowRight, CheckCircle2, Clock, Loader2, Lock, RotateCcw, Trophy } from "lucide-react";
import { toast } from "sonner";
import { Button, buttonVariants } from "@/components/ui/button";
import { EmptyState, ErrorState, PageSkeleton } from "@/components/shared/feedback";
import { DataBadge } from "@/components/shared/page";
import { ContentBlock, QuizBlock, quizItems } from "@/components/lessons/lesson-blocks";
import { errorMessage } from "@/lib/api/client";
import { lessonsApi, type CompleteLessonResult } from "@/lib/api/learning";
import { SKILLS } from "@/lib/skills";
import { cn } from "@/lib/utils";

export default function LessonPage() {
  const { slug } = useParams<{ slug: string }>();
  return <LessonView key={slug} slug={slug} />;
}

function readDraft(key: string): Record<string, string | null> {
  if (typeof window === "undefined") return {};
  try { return JSON.parse(sessionStorage.getItem(key) ?? "{}"); } catch { return {}; }
}

function LessonView({ slug }: { slug: string }) {
  const qc = useQueryClient();
  const lesson = useQuery({ queryKey: ["lesson", slug], queryFn: () => lessonsApi.get(slug) });
  const draftKey = `lesson:${slug}:answers`;
  // Restores unsent quiz answers after a refresh.
  const [answers, setAnswers] = useState<Record<string, string | null>>(() => readDraft(draftKey));
  const [result, setResult] = useState<CompleteLessonResult | null>(null);
  const startedAt = useRef(0);
  const started = useRef(false);

  const data = lesson.data;
  useEffect(() => {
    if (!data || started.current || data.state === "Locked") return;
    started.current = true;
    startedAt.current = Date.now();
    if (data.state === "Available") lessonsApi.start(data.id).then(() => qc.invalidateQueries({ queryKey: ["dashboard"] })).catch(() => {});
  }, [data, qc]);

  const quizBlocks = useMemo(() => data?.blocks.filter((b) => b.kind === "Quiz") ?? [], [data]);
  const totalItems = quizBlocks.reduce((n, b) => n + quizItems(b).length, 0);
  const answeredCount = Object.values(answers).filter((v) => (v ?? "").trim()).length;

  const complete = useMutation({
    mutationFn: () => lessonsApi.complete({
      lessonId: data!.id,
      answers,
      timeSpentSeconds: startedAt.current ? Math.round((Date.now() - startedAt.current) / 1000) : 0,
    }),
    onSuccess: (r) => {
      setResult(r);
      sessionStorage.removeItem(draftKey);
      qc.invalidateQueries({ queryKey: ["roadmap"] });
      qc.invalidateQueries({ queryKey: ["dashboard"] });
      qc.invalidateQueries({ queryKey: ["lesson", slug] });
      setTimeout(() => document.getElementById("lesson-result")?.scrollIntoView({ behavior: "smooth", block: "center" }), 50);
    },
    onError: (e) => toast.error(errorMessage(e)),
  });

  function answer(key: string, v: string | null) {
    setAnswers((a) => {
      const next = { ...a, [key]: v };
      try { sessionStorage.setItem(draftKey, JSON.stringify(next)); } catch { /* */ }
      return next;
    });
  }

  function retry() {
    setResult(null);
    setAnswers({});
    startedAt.current = Date.now();
    window.scrollTo({ top: 0, behavior: "smooth" });
  }

  if (lesson.isPending) return <PageSkeleton />;
  if (lesson.isError) return <ErrorState error={lesson.error} onRetry={() => lesson.refetch()} />;
  const l = lesson.data;
  const meta = SKILLS[l.skill];

  if (l.state === "Locked")
    return (
      <EmptyState icon={Lock} title="Bài học chưa được mở khóa" className="mt-10"
        description="Hãy hoàn thành các bài trước trong lộ trình. Hệ thống mở bài theo thứ tự để bạn có đủ nền tảng."
        action={<Link href="/roadmap" className={buttonVariants({ variant: "outline" })}>Về lộ trình</Link>} />
    );

  const results = result ? Object.fromEntries(result.items.map((i) => [i.key, i])) : null;

  return (
    <div className="mx-auto max-w-3xl">
      <Link href="/roadmap" className="mb-4 inline-flex items-center gap-1.5 text-sm text-muted-foreground hover:text-foreground">
        <ArrowLeft className="size-4" /> {l.stageTitle} · {l.moduleTitle}
      </Link>

      <header className="mb-6 space-y-3">
        <div className="flex flex-wrap items-center gap-2 text-xs">
          <span className={cn("inline-flex items-center gap-1 rounded-full px-2.5 py-1 font-semibold", meta.soft, meta.text)}><meta.icon className="size-3.5" />{meta.label}</span>
          <span className="inline-flex items-center gap-1 rounded-full bg-muted px-2.5 py-1 font-medium"><Clock className="size-3.5" />{l.estimatedMinutes} phút</span>
          {l.progress?.status === "Completed" && <span className="inline-flex items-center gap-1 rounded-full bg-success/15 px-2.5 py-1 font-semibold text-success"><CheckCircle2 className="size-3.5" />Đã hoàn thành{l.progress.bestScore !== null && ` · ${l.progress.bestScore}%`}</span>}
          {l.progress?.status === "NeedsReview" && <span className="inline-flex items-center gap-1 rounded-full bg-warning/15 px-2.5 py-1 font-semibold text-[oklch(0.5_0.12_70)]"><RotateCcw className="size-3.5" />Cần ôn lại</span>}
          {l.isSeed && <DataBadge kind="seed" />}
        </div>
        <h1 className="text-2xl font-bold sm:text-3xl">{l.title}</h1>
        <p className="text-muted-foreground">{l.summary}</p>
      </header>

      <div className="space-y-6">
        {l.blocks.map((b) =>
          b.kind === "Quiz" ? (
            <section key={b.id} className="rounded-3xl border border-primary/15 bg-primary-soft/40 p-4 sm:p-6">
              <QuizBlock block={b} answers={answers} onAnswer={answer} results={results} />
            </section>
          ) : (
            <section key={b.id}><ContentBlock block={b} /></section>
          ),
        )}
      </div>

      {result ? (
        <div id="lesson-result" className={cn("mt-8 rounded-3xl border p-6 text-center", result.passed ? "border-success/30 bg-success/5" : "border-warning/40 bg-warning/5")}>
          {result.passed ? <Trophy className="mx-auto mb-2 size-10 text-success" /> : <RotateCcw className="mx-auto mb-2 size-10 text-[oklch(0.6_0.14_70)]" />}
          {totalItems > 0 && <p className="text-3xl font-bold tabular">{result.score}%</p>}
          <p className="mx-auto mt-1 max-w-md text-sm text-muted-foreground">{result.message}</p>
          <div className="mt-5 flex flex-col justify-center gap-2 sm:flex-row">
            {!result.passed && <Button variant="outline" onClick={retry}><RotateCcw /> Làm lại</Button>}
            {result.next && result.next.state !== "Locked" ? (
              <Link href={`/lessons/${result.next.slug}`} className={buttonVariants()}>Bài tiếp theo: {result.next.title} <ArrowRight data-icon="inline-end" /></Link>
            ) : (
              <Link href="/dashboard" className={buttonVariants()}>Về trang chủ <ArrowRight data-icon="inline-end" /></Link>
            )}
          </div>
        </div>
      ) : (
        <div className="sticky bottom-20 z-10 mt-8 md:bottom-4">
          <div className="flex items-center gap-3 rounded-2xl border border-border/70 bg-card/95 p-3 shadow-raised backdrop-blur sm:p-4">
            <p className="flex-1 text-sm text-muted-foreground">
              {totalItems > 0 ? <>Đã trả lời <b className="text-foreground tabular">{answeredCount}/{totalItems}</b> câu · cần {l.passScore}% để hoàn thành</> : "Đọc hết nội dung rồi bấm hoàn thành."}
            </p>
            <Button onClick={() => complete.mutate()} disabled={complete.isPending}>
              {complete.isPending && <Loader2 className="animate-spin" />}
              {totalItems > 0 ? "Nộp bài" : "Hoàn thành"}
            </Button>
          </div>
        </div>
      )}

      <nav className="mt-8 flex justify-between gap-3 border-t border-border pt-5 text-sm">
        {l.previous ? <Link href={`/lessons/${l.previous.slug}`} className="flex max-w-[45%] items-center gap-1.5 text-muted-foreground hover:text-foreground"><ArrowLeft className="size-4 shrink-0" /><span className="truncate">{l.previous.title}</span></Link> : <span />}
        {l.next && l.next.state !== "Locked" && <Link href={`/lessons/${l.next.slug}`} className="flex max-w-[45%] items-center gap-1.5 text-muted-foreground hover:text-foreground"><span className="truncate">{l.next.title}</span><ArrowRight className="size-4 shrink-0" /></Link>}
      </nav>
    </div>
  );
}
