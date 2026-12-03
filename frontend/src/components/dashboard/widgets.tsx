"use client";

import Link from "next/link";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { ArrowRight, Check, CheckCircle2, Circle, Clock, Flame, Lock, PlayCircle, RotateCcw, TrendingDown, TrendingUp, Minus } from "lucide-react";
import { toast } from "sonner";
import { Button, buttonVariants } from "@/components/ui/button";
import { EmptyState } from "@/components/shared/feedback";
import { ProgressBar } from "@/components/shared/progress";
import { errorMessage } from "@/lib/api/client";
import { planApi, type DailyPlan, type DailyTask, type RoadmapStage, type SkillOverview, type Streak, type Weakness } from "@/lib/api/learning";
import type { ProgressStatus } from "@/lib/api/types";
import { SKILLS, formatBand } from "@/lib/skills";
import { cn } from "@/lib/utils";

export function Card({ title, action, children, className }: { title?: React.ReactNode; action?: React.ReactNode; children: React.ReactNode; className?: string }) {
  return (
    <section className={cn("rounded-2xl border border-border/70 bg-card p-5 shadow-card", className)}>
      {(title || action) && (
        <div className="mb-4 flex items-center justify-between gap-2">
          {title && <h2 className="font-semibold">{title}</h2>}
          {action}
        </div>
      )}
      {children}
    </section>
  );
}

// ---------------- Roadmap stepper ----------------
export function RoadmapStepper({ stages, current }: { stages: RoadmapStage[]; current: number }) {
  return (
    <div className="no-scrollbar -mx-1 overflow-x-auto px-1">
      <ol className="flex min-w-[560px] items-start">
        {stages.map((s, i) => {
          const done = s.state === "Completed" || s.state === "Skipped";
          const isCurrent = s.order === current;
          return (
            <li key={s.id} className="relative flex flex-1 flex-col items-center text-center">
              {i > 0 && <span className={cn("absolute top-[18px] right-1/2 h-0.5 w-full", done || isCurrent ? "bg-primary" : "bg-border")} />}
              <span className={cn("relative z-10 grid size-9 place-items-center rounded-full border-2 bg-card",
                done ? "border-primary bg-primary text-primary-foreground" : isCurrent ? "border-primary text-primary ring-4 ring-primary/15" : "border-border text-muted-foreground")}>
                {done ? <Check className="size-4" /> : s.state === "Locked" ? <Lock className="size-3.5" /> : <span className="text-sm font-bold">{s.order}</span>}
              </span>
              <span className={cn("mt-2 text-xs font-semibold", isCurrent ? "text-primary" : "text-foreground")}>{s.bandLabel}</span>
              <span className="text-[11px] text-muted-foreground">{s.title}</span>
              {isCurrent && <span className="mt-1 text-[11px] font-medium text-primary tabular">{Math.round(s.progressPercent)}%</span>}
            </li>
          );
        })}
      </ol>
    </div>
  );
}

// ---------------- Today's plan ----------------
const STATUS: Record<ProgressStatus, { label: string; icon: React.ComponentType<{ className?: string }>; cls: string }> = {
  NotStarted: { label: "Chưa bắt đầu", icon: Circle, cls: "text-muted-foreground" },
  InProgress: { label: "Đang học", icon: PlayCircle, cls: "text-info" },
  Completed: { label: "Hoàn thành", icon: CheckCircle2, cls: "text-success" },
  NeedsReview: { label: "Cần ôn lại", icon: RotateCcw, cls: "text-warning" },
};

export function TodayPlan({ plan, compact }: { plan: DailyPlan; compact?: boolean }) {
  const qc = useQueryClient();
  const mark = useMutation({
    mutationFn: ({ id, status }: { id: string; status: ProgressStatus }) => planApi.updateTask(id, status),
    onSuccess: () => qc.invalidateQueries({ queryKey: ["dashboard"] }),
    onError: (e) => toast.error(errorMessage(e)),
  });

  if (plan.tasks.length === 0)
    return <EmptyState title="Hôm nay chưa có nhiệm vụ" description="Bạn đã hoàn thành các bài hiện có trong giai đoạn này. Hãy xem lộ trình để chọn bài ôn tập." action={<Link href="/roadmap" className={buttonVariants({ variant: "outline", size: "sm" })}>Xem lộ trình</Link>} />;

  const pct = plan.totalMinutes ? (plan.completedMinutes / plan.totalMinutes) * 100 : 0;
  return (
    <div className="space-y-3">
      <div className="flex items-center gap-3">
        <ProgressBar value={pct} className="flex-1" label="Tiến độ hôm nay" />
        <span className="text-xs text-muted-foreground tabular">{plan.completedTasks}/{plan.tasks.length} · {plan.completedMinutes}/{plan.totalMinutes} phút</span>
      </div>
      <ul className="space-y-2">
        {plan.tasks.slice(0, compact ? 4 : undefined).map((t) => <TaskRow key={t.id} task={t} onMark={(status) => mark.mutate({ id: t.id, status })} />)}
      </ul>
    </div>
  );
}

function TaskRow({ task, onMark }: { task: DailyTask; onMark: (s: ProgressStatus) => void }) {
  const meta = SKILLS[task.skill];
  const st = STATUS[task.status];
  const done = task.status === "Completed";
  return (
    <li className={cn("flex items-center gap-3 rounded-xl border border-border/60 p-3 transition-colors", done ? "bg-muted/40" : "bg-card hover:border-primary/30")}>
      <div className={cn("grid size-10 shrink-0 place-items-center rounded-xl", meta.soft, meta.text)}><meta.icon className="size-5" /></div>
      <div className="min-w-0 flex-1">
        <p className={cn("truncate text-sm font-semibold", done && "text-muted-foreground line-through")}>{task.title}</p>
        <p className="truncate text-xs text-muted-foreground" title={task.reason}>{task.reason}</p>
        <div className="mt-1 flex flex-wrap items-center gap-x-3 gap-y-0.5 text-xs">
          <span className="flex items-center gap-1 whitespace-nowrap text-muted-foreground"><Clock className="size-3" /> {task.minutes} phút</span>
          <span className={cn("flex items-center gap-1 whitespace-nowrap", st.cls)}><st.icon className="size-3.5" /> {st.label}</span>
        </div>
      </div>
      {!done && task.targetUrl && (
        <Link href={task.targetUrl} className={buttonVariants({ size: "sm", variant: task.status === "NotStarted" ? "default" : "outline" })}>
          {task.status === "NotStarted" ? "Bắt đầu" : "Tiếp tục"}
        </Link>
      )}
      {!done && task.targetType !== "lesson" && (
        <Button variant="ghost" size="icon-sm" aria-label="Đánh dấu hoàn thành" onClick={() => onMark("Completed")}><Check /></Button>
      )}
    </li>
  );
}

// ---------------- Skills ----------------
export function SkillCard({ s }: { s: SkillOverview }) {
  const meta = SKILLS[s.skill];
  const value = s.latestBand !== null ? formatBand(s.latestBand) : s.latestPercent !== null ? `${Math.round(s.latestPercent)}%` : "—";
  const toTarget = s.latestBand !== null ? Math.min(100, (s.latestBand / s.targetBand) * 100) : s.latestPercent ?? 0;
  const TrendIcon = s.trend === null ? null : s.trend > 0 ? TrendingUp : s.trend < 0 ? TrendingDown : Minus;
  return (
    <div className="flex flex-col rounded-2xl border border-border/70 bg-card p-4 shadow-card">
      <div className="mb-3 flex items-center gap-3">
        <div className={cn("grid size-11 place-items-center rounded-2xl", meta.soft, meta.text)}><meta.icon className="size-6" /></div>
        <div className="min-w-0">
          <p className="font-semibold">{meta.label}</p>
          <p className="text-xs text-muted-foreground">Mục tiêu {formatBand(s.targetBand)}</p>
        </div>
      </div>
      {s.assessed ? (
        <>
          <div className="flex items-baseline gap-2">
            <span className="text-2xl font-bold tabular">{value}</span>
            {s.latestBand === null && <span className="text-xs text-muted-foreground">câu đúng</span>}
            {TrendIcon && s.trend !== null && (
              <span className={cn("flex items-center gap-0.5 text-xs font-medium", s.trend > 0 ? "text-success" : s.trend < 0 ? "text-destructive" : "text-muted-foreground")}>
                <TrendIcon className="size-3.5" />{s.trend > 0 ? "+" : ""}{s.trend.toFixed(1)}
              </span>
            )}
          </div>
          <ProgressBar value={toTarget} barClassName={meta.bar} className="mt-2" label={`${meta.label} so với mục tiêu`} />
          {s.latestBand === null && <p className="mt-1.5 text-[11px] text-muted-foreground">Từ bài kiểm tra đầu vào · chưa có band</p>}
        </>
      ) : (
        <p className="text-sm text-muted-foreground">Chưa có dữ liệu đánh giá</p>
      )}
      {s.nextLesson ? (
        <Link href={`/lessons/${s.nextLesson.slug}`} className="group mt-3 flex items-center justify-between gap-2 rounded-lg pt-2 text-xs text-muted-foreground hover:text-primary">
          <span className="truncate">Tiếp theo: {s.nextLesson.title}</span>
          <ArrowRight className="size-3.5 shrink-0 transition-transform group-hover:translate-x-0.5" />
        </Link>
      ) : (
        <span className="mt-3 pt-2 text-xs text-muted-foreground">{s.skill === "Writing" ? "Luyện với AI Writing Coach" : s.skill === "Speaking" ? "Luyện với AI Speaking Partner" : "Không có bài mở trong giai đoạn này"}</span>
      )}
    </div>
  );
}

// ---------------- Weaknesses ----------------
export function WeaknessList({ items }: { items: Weakness[] }) {
  if (items.length === 0)
    return <p className="text-sm text-muted-foreground">Chưa phát hiện lỗi lặp lại. Hệ thống sẽ phân tích khi bạn làm thêm bài tập và bài kiểm tra.</p>;
  const max = Math.max(...items.map((i) => i.errorCount));
  return (
    <ul className="space-y-3">
      {items.map((w) => (
        <li key={w.tag} className="space-y-1.5">
          <div className="flex items-center justify-between gap-2 text-sm">
            <span className="truncate font-medium">{w.label}</span>
            <span className="shrink-0 text-xs text-muted-foreground tabular">{w.errorCount} lỗi{w.status === "Improving" && " · đang cải thiện"}</span>
          </div>
          <ProgressBar value={(w.errorCount / max) * 100} barClassName={w.status === "Improving" ? "bg-warning" : "bg-destructive/70"} label={w.label} />
          {w.lesson && (
            <Link href={`/lessons/${w.lesson.slug}`} className="inline-flex items-center gap-1 text-xs font-medium text-primary hover:underline">
              Ôn: {w.lesson.title} <ArrowRight className="size-3" />
            </Link>
          )}
        </li>
      ))}
    </ul>
  );
}

// ---------------- Streak ----------------
export function StreakCard({ streak }: { streak: Streak }) {
  const weekPct = Math.min(100, (streak.studiedThisWeek / Math.max(1, streak.weekGoalDays)) * 100);
  return (
    <div className="space-y-4">
      <div className="flex items-center gap-4">
        <div className={cn("grid size-14 place-items-center rounded-2xl", streak.current > 0 ? "bg-[oklch(0.95_0.06_60)] text-[oklch(0.65_0.18_45)]" : "bg-muted text-muted-foreground")}>
          <Flame className="size-7" />
        </div>
        <div>
          <p className="text-2xl font-bold tabular">{streak.current} <span className="text-base font-medium text-muted-foreground">ngày liên tiếp</span></p>
          <p className="text-xs text-muted-foreground">Kỷ lục: {streak.longest} ngày</p>
        </div>
      </div>
      <div>
        <div className="mb-1.5 flex justify-between text-xs"><span className="text-muted-foreground">Mục tiêu tuần</span><span className="font-medium tabular">{streak.studiedThisWeek}/{streak.weekGoalDays} ngày</span></div>
        <ProgressBar value={weekPct} barClassName="bg-[oklch(0.7_0.17_50)]" label="Mục tiêu tuần" />
      </div>
      <div>
        <p className="mb-2 text-xs text-muted-foreground">28 ngày gần nhất</p>
        <div className="grid grid-cols-7 gap-1.5" role="img" aria-label={`Đã học ${streak.days.filter((d) => d.studied).length} trong 28 ngày`}>
          {streak.days.map((d) => (
            <span key={d.date} title={`${d.date}: ${d.minutes} phút`}
              className={cn("aspect-square rounded-md", !d.studied ? "bg-muted" : d.minutes >= 30 ? "bg-primary" : d.minutes >= 10 ? "bg-primary/60" : "bg-primary/30")} />
          ))}
        </div>
      </div>
    </div>
  );
}
