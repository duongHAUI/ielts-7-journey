"use client";

import Link from "next/link";
import { useQuery } from "@tanstack/react-query";
import { CheckCircle2, Circle, Lock, PlayCircle, RotateCcw } from "lucide-react";
import { EmptyState, ErrorState, PageSkeleton } from "@/components/shared/feedback";
import { PageHeader } from "@/components/shared/page";
import { roadmapApi, type LessonState } from "@/lib/api/learning";
import type { Skill } from "@/lib/api/types";
import { SKILLS } from "@/lib/skills";
import { cn } from "@/lib/utils";

const ICON: Record<LessonState, React.ComponentType<{ className?: string }>> = {
  Locked: Lock, Available: Circle, InProgress: PlayCircle, Completed: CheckCircle2, NeedsReview: RotateCcw,
};

/** All roadmap lessons for one skill, grouped by stage, with real unlock state. */
export function SkillLessons({ skill, title, description, embedded }: { skill: Skill; title: string; description: string; embedded?: boolean }) {
  const q = useQuery({ queryKey: ["roadmap"], queryFn: roadmapApi.get });
  if (q.isPending) return <PageSkeleton />;
  if (q.isError) return <ErrorState error={q.error} onRetry={() => q.refetch()} />;
  const meta = SKILLS[skill];
  const groups = q.data.stages
    .map((s) => ({ stage: s, lessons: s.modules.flatMap((m) => m.lessons).filter((l) => l.skill === skill) }))
    .filter((g) => g.lessons.length > 0);
  const all = groups.flatMap((g) => g.lessons);
  const done = all.filter((l) => l.state === "Completed").length;

  return (
    <section>
      {embedded
        ? <div className="mb-4"><h2 className="font-semibold">{title}</h2><p className="text-sm text-muted-foreground">{description} · <span className="tabular">{done}/{all.length}</span> bài đã hoàn thành</p></div>
        : <PageHeader title={title} description={description} />}
      {!embedded && (
        <div className="mb-6 flex items-center gap-4 rounded-2xl border border-border/70 bg-card p-4 shadow-card">
          <div className={cn("grid size-12 place-items-center rounded-2xl", meta.soft, meta.text)}><meta.icon className="size-6" /></div>
          <div><p className="text-lg font-bold tabular">{done}/{all.length} bài đã hoàn thành</p><p className="text-sm text-muted-foreground">Bài học {meta.label} trong lộ trình của bạn</p></div>
        </div>
      )}
      {groups.length === 0 ? (
        <EmptyState title="Chưa có bài học" description="Nội dung kỹ năng này đang được bổ sung." />
      ) : (
        <div className="space-y-6">
          {groups.map(({ stage, lessons }) => (
            <div key={stage.id}>
              <p className="mb-2 text-sm font-semibold text-muted-foreground">{stage.order}. {stage.title} · {stage.bandLabel}</p>
              <ul className="grid gap-3 md:grid-cols-2">
                {lessons.map((l) => {
                  const Icon = ICON[l.state];
                  const inner = (
                    <>
                      <Icon className={cn("mt-0.5 size-5 shrink-0", l.state === "Completed" ? "text-success" : l.state === "Locked" ? "text-muted-foreground" : l.state === "NeedsReview" ? "text-warning" : "text-primary")} />
                      <div className="min-w-0">
                        <p className="font-medium">{l.title}</p>
                        <p className="line-clamp-2 text-sm text-muted-foreground">{l.summary}</p>
                        <p className="mt-1 text-xs text-muted-foreground">{l.estimatedMinutes} phút{l.bestScore !== null && ` · Điểm cao nhất ${l.bestScore}%`}</p>
                      </div>
                    </>
                  );
                  return (
                    <li key={l.id}>
                      {l.state === "Locked"
                        ? <div className="flex h-full gap-3 rounded-2xl border border-border/60 bg-card/60 p-4 opacity-70" title="Hoàn thành các bài trước để mở khóa">{inner}</div>
                        : <Link href={`/lessons/${l.slug}`} className="flex h-full gap-3 rounded-2xl border border-border/70 bg-card p-4 shadow-card transition-colors hover:border-primary/40">{inner}</Link>}
                    </li>
                  );
                })}
              </ul>
            </div>
          ))}
        </div>
      )}
    </section>
  );
}
