"use client";

import Link from "next/link";
import { useState } from "react";
import { useQuery } from "@tanstack/react-query";
import { CheckCircle2, ChevronDown, Circle, Clock, Lock, PlayCircle, RotateCcw, Sparkles, Star } from "lucide-react";
import { ErrorState, PageSkeleton } from "@/components/shared/feedback";
import { PageHeader } from "@/components/shared/page";
import { ProgressBar } from "@/components/shared/progress";
import { roadmapApi, type LessonState, type RoadmapLesson, type RoadmapStage } from "@/lib/api/learning";
import { SKILLS } from "@/lib/skills";
import { cn } from "@/lib/utils";

const STAGE_BADGE: Record<RoadmapStage["state"], { text: string; cls: string }> = {
  Completed: { text: "Đã hoàn thành", cls: "bg-success/15 text-success" },
  Skipped: { text: "Đã kiểm tra qua", cls: "bg-info/10 text-info" },
  Current: { text: "Đang học", cls: "bg-primary text-primary-foreground" },
  Locked: { text: "Chưa mở", cls: "bg-muted text-muted-foreground" },
};

export default function RoadmapPage() {
  const q = useQuery({ queryKey: ["roadmap"], queryFn: roadmapApi.get });
  const [open, setOpen] = useState<number | null>(null);

  if (q.isPending) return <PageSkeleton />;
  if (q.isError) return <ErrorState error={q.error} onRetry={() => q.refetch()} />;
  const r = q.data;
  const expanded = open ?? r.currentStageOrder;

  return (
    <div>
      <PageHeader
        title="Lộ trình học cá nhân hóa"
        description={r.roadmap?.rationale}
        actions={r.nextLesson && (
          <Link href={`/lessons/${r.nextLesson.slug}`} className="inline-flex h-10 items-center gap-2 rounded-xl bg-primary px-4 text-sm font-medium text-primary-foreground hover:bg-primary/90">
            <PlayCircle className="size-4" /> Học tiếp: {r.nextLesson.title}
          </Link>
        )}
      />

      <div className="mb-6 grid gap-4 sm:grid-cols-3">
        <Stat label="Tiến độ lộ trình" value={`${Math.round(r.overallProgressPercent)}%`}><ProgressBar value={r.overallProgressPercent} className="mt-2" label="Tiến độ lộ trình" /></Stat>
        <Stat label="Giai đoạn hiện tại" value={`${r.currentStageOrder}. ${r.stages.find((s) => s.order === r.currentStageOrder)?.title ?? ""}`} />
        <Stat label="Dự kiến" value={r.roadmap ? `~${r.roadmap.estimatedWeeks} tuần` : "—"} sub={r.roadmap ? `${r.roadmap.dailyMinutes} phút/ngày · ${r.roadmap.studyDaysPerWeek} ngày/tuần` : undefined} />
      </div>

      <div className="space-y-3">
        {r.stages.map((s) => (
          <StageCard key={s.id} stage={s} open={expanded === s.order} onToggle={() => setOpen(expanded === s.order ? -1 : s.order)} />
        ))}
      </div>

      <p className="mt-6 text-center text-xs text-muted-foreground">
        Các giai đoạn và band là khung định hướng, không phải cam kết đạt một band cụ thể sau số bài học cố định.
      </p>
    </div>
  );
}

function Stat({ label, value, sub, children }: { label: string; value: string; sub?: string; children?: React.ReactNode }) {
  return (
    <div className="rounded-2xl border border-border/70 bg-card p-4 shadow-card">
      <p className="text-sm text-muted-foreground">{label}</p>
      <p className="mt-1 truncate text-lg font-bold">{value}</p>
      {sub && <p className="text-xs text-muted-foreground">{sub}</p>}
      {children}
    </div>
  );
}

function StageCard({ stage: s, open, onToggle }: { stage: RoadmapStage; open: boolean; onToggle: () => void }) {
  const badge = STAGE_BADGE[s.state];
  const locked = s.state === "Locked";
  return (
    <section className={cn("overflow-hidden rounded-2xl border bg-card shadow-card", s.state === "Current" ? "border-primary/40" : "border-border/70")}>
      <button onClick={onToggle} aria-expanded={open} className="flex w-full items-center gap-4 p-4 text-left sm:p-5">
        <span className={cn("grid size-11 shrink-0 place-items-center rounded-2xl text-lg font-bold",
          s.state === "Current" ? "bg-primary text-primary-foreground" : s.state === "Locked" ? "bg-muted text-muted-foreground" : "bg-success/15 text-success")}>
          {locked ? <Lock className="size-5" /> : s.order}
        </span>
        <div className="min-w-0 flex-1">
          <div className="flex flex-wrap items-center gap-2">
            <h2 className="font-semibold">{s.title}</h2>
            <span className="text-sm text-muted-foreground">· {s.subtitle}</span>
            <span className={cn("rounded-full px-2 py-0.5 text-[11px] font-semibold", badge.cls)}>{badge.text}</span>
          </div>
          <div className="mt-2 flex items-center gap-3">
            <ProgressBar value={s.progressPercent} className="max-w-56" barClassName={s.state === "Current" ? "bg-primary" : "bg-success"} label={`Tiến độ ${s.title}`} />
            <span className="shrink-0 text-xs text-muted-foreground tabular">{s.completedLessons}/{s.totalLessons} bài</span>
            <span className="hidden shrink-0 text-xs text-muted-foreground sm:inline">{s.bandLabel}</span>
          </div>
        </div>
        <ChevronDown className={cn("size-5 shrink-0 text-muted-foreground transition-transform", open && "rotate-180")} />
      </button>

      {open && (
        <div className="border-t border-border/70 bg-muted/20 p-4 sm:p-5">
          <p className="text-sm text-muted-foreground">{s.description}</p>
          <div className="mt-3 flex flex-wrap gap-x-5 gap-y-1 text-xs text-muted-foreground">
            <span className="flex items-center gap-1"><Clock className="size-3.5" /> Còn ~{Math.round(s.remainingMinutes / 60 * 10) / 10} giờ bài học</span>
            {s.averageScore !== null && <span className="flex items-center gap-1"><Star className="size-3.5" /> Điểm TB giai đoạn: {s.averageScore}%</span>}
          </div>
          {s.goals.length > 0 && (
            <ul className="mt-3 grid gap-1 text-sm sm:grid-cols-2">
              {s.goals.map((g) => <li key={g} className="flex gap-2"><CheckCircle2 className="mt-0.5 size-4 shrink-0 text-primary/70" />{g}</li>)}
            </ul>
          )}
          {s.modules.length === 0 ? (
            <p className="mt-4 text-sm text-muted-foreground">Nội dung giai đoạn này đang được bổ sung.</p>
          ) : (
            <div className="mt-5 space-y-5">
              {s.modules.map((m) => (
                <div key={m.id}>
                  <p className="mb-2 text-sm font-semibold">{m.title}</p>
                  <ul className="grid gap-2 md:grid-cols-2">
                    {m.lessons.map((l) => <LessonRow key={l.id} lesson={l} />)}
                  </ul>
                </div>
              ))}
            </div>
          )}
        </div>
      )}
    </section>
  );
}

const LESSON_ICON: Record<LessonState, { icon: React.ComponentType<{ className?: string }>; cls: string; label: string }> = {
  Locked: { icon: Lock, cls: "text-muted-foreground", label: "Chưa mở" },
  Available: { icon: Circle, cls: "text-primary", label: "Sẵn sàng" },
  InProgress: { icon: PlayCircle, cls: "text-info", label: "Đang học" },
  Completed: { icon: CheckCircle2, cls: "text-success", label: "Hoàn thành" },
  NeedsReview: { icon: RotateCcw, cls: "text-warning", label: "Cần ôn lại" },
};

function LessonRow({ lesson: l }: { lesson: RoadmapLesson }) {
  const st = LESSON_ICON[l.state];
  const meta = SKILLS[l.skill];
  const content = (
    <>
      <st.icon className={cn("size-5 shrink-0", st.cls)} />
      <div className="min-w-0 flex-1">
        <p className="truncate text-sm font-medium">{l.title}</p>
        <p className="flex flex-wrap items-center gap-x-2 text-xs text-muted-foreground">
          <span className={meta.text}>{meta.label}</span>· {l.estimatedMinutes} phút · {st.label}
          {l.bestScore !== null && <> · {l.bestScore}%</>}
        </p>
      </div>
      {l.isRecommended && <span className="flex shrink-0 items-center gap-1 rounded-full bg-warning/15 px-2 py-0.5 text-[11px] font-semibold text-[oklch(0.5_0.12_70)]"><Sparkles className="size-3" />Nên ôn</span>}
    </>
  );
  if (l.state === "Locked")
    return <li className="flex items-center gap-3 rounded-xl border border-border/60 bg-card/60 p-3 opacity-70" title="Hoàn thành bài trước để mở khóa">{content}</li>;
  return (
    <li>
      <Link href={`/lessons/${l.slug}`} className="flex items-center gap-3 rounded-xl border border-border/60 bg-card p-3 transition-colors hover:border-primary/40 hover:shadow-card">
        {content}
      </Link>
    </li>
  );
}
