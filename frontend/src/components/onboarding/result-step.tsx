"use client";

import { useQuery } from "@tanstack/react-query";
import { AlertCircle, ArrowRight, CheckCircle2, Clock, Info, Target, TrendingUp } from "lucide-react";
import { Button } from "@/components/ui/button";
import { ErrorState, PageSkeleton } from "@/components/shared/feedback";
import { ProgressBar } from "@/components/shared/progress";
import { onboardingApi } from "@/lib/api/learning";
import { SKILLS } from "@/lib/skills";
import { cn } from "@/lib/utils";
import { Header } from "./profile-step";

export function ResultStep({ onNext, onRetake }: { onNext: () => void; onRetake?: () => void }) {
  const q = useQuery({ queryKey: ["onboarding", "analysis"], queryFn: onboardingApi.analysis });
  if (q.isPending) return <PageSkeleton />;
  if (q.isError) return <ErrorState error={q.error} onRetry={() => q.refetch()} />;
  const a = q.data;

  return (
    <div className="space-y-6">
      <Header title="Kết quả đánh giá" desc={a.summary} />

      <div className="grid gap-4 md:grid-cols-3">
        <Stat icon={Target} label="Trình độ hiện tại" value={a.levelLabel} sub={`Tương đương ${a.cefrApprox} (CEFR)`} />
        <Stat icon={TrendingUp} label="Bắt đầu từ" value={`Giai đoạn ${a.startStageOrder}`} sub={a.startStageTitle} />
        <Stat icon={Clock} label="Thời gian dự kiến" value={`~${a.estimatedWeeks} tuần`} sub={`Khoảng ${a.estimatedHours} giờ học theo lịch của bạn`} />
      </div>

      <section className="rounded-2xl border border-border/70 bg-card p-5 shadow-card">
        <h2 className="mb-4 font-semibold">Kết quả theo kỹ năng</h2>
        <div className="grid gap-4 sm:grid-cols-2">
          {a.skills.map((s) => {
            const meta = SKILLS[s.skill];
            return (
              <div key={s.skill} className="flex gap-3 rounded-xl border border-border/60 p-3.5">
                <div className={cn("grid size-10 shrink-0 place-items-center rounded-xl", meta.soft, meta.text)}><meta.icon className="size-5" /></div>
                <div className="min-w-0 flex-1 space-y-1.5">
                  <div className="flex items-center justify-between gap-2">
                    <p className="font-medium">{meta.label}</p>
                    <span className={cn("text-sm font-semibold", s.status === "assessed" ? "text-foreground" : "text-muted-foreground")}>
                      {s.status === "assessed" ? `${Math.round(s.percent ?? 0)}% · ${s.label}` : s.label}
                    </span>
                  </div>
                  {s.status === "assessed" && <ProgressBar value={s.percent ?? 0} barClassName={meta.bar} label={meta.label} />}
                  <p className="text-xs text-muted-foreground">{s.comment}</p>
                </div>
              </div>
            );
          })}
        </div>
      </section>

      <div className="grid gap-4 md:grid-cols-2">
        <ListCard icon={CheckCircle2} tone="success" title="Điểm mạnh" items={a.strengths} empty="Chưa xác định – hãy hoàn thành thêm bài học." />
        <ListCard icon={AlertCircle} tone="warning" title="Kiến thức cần bổ sung" items={[...a.weaknesses, ...a.knowledgeGaps].slice(0, 8)} empty="Không phát hiện lỗ hổng lớn." />
      </div>

      {a.prioritySkills.length > 0 && (
        <div className="rounded-2xl bg-primary-soft p-4">
          <p className="mb-2 text-sm font-semibold">Kỹ năng ưu tiên trong lộ trình</p>
          <div className="flex flex-wrap gap-2">
            {a.prioritySkills.map((s) => {
              const m = SKILLS[s];
              return <span key={s} className={cn("inline-flex items-center gap-1.5 rounded-full bg-card px-3 py-1 text-sm font-medium", m.text)}><m.icon className="size-4" />{m.label}</span>;
            })}
          </div>
        </div>
      )}

      <div className="space-y-2 rounded-2xl border border-border/70 bg-muted/40 p-4">
        {a.notes.map((n) => (
          <p key={n} className="flex gap-2 text-sm text-muted-foreground"><Info className="mt-0.5 size-4 shrink-0" />{n}</p>
        ))}
      </div>

      <div className="flex flex-col-reverse gap-3 border-t border-border pt-6 sm:flex-row sm:justify-between">
        {!a.placementCompleted && onRetake ? <Button variant="ghost" size="lg" onClick={onRetake}>Làm bài kiểm tra đầu vào</Button> : <span />}
        <Button size="lg" onClick={onNext}>Xem lộ trình đề xuất <ArrowRight data-icon="inline-end" /></Button>
      </div>
    </div>
  );
}

function Stat({ icon: Icon, label, value, sub }: { icon: React.ComponentType<{ className?: string }>; label: string; value: string; sub: string }) {
  return (
    <div className="rounded-2xl border border-border/70 bg-card p-5 shadow-card">
      <div className="mb-3 flex items-center gap-2 text-sm text-muted-foreground"><Icon className="size-4 text-primary" />{label}</div>
      <p className="text-xl font-bold">{value}</p>
      <p className="text-sm text-muted-foreground">{sub}</p>
    </div>
  );
}

function ListCard({ icon: Icon, title, items, empty, tone }: { icon: React.ComponentType<{ className?: string }>; title: string; items: string[]; empty: string; tone: "success" | "warning" }) {
  return (
    <section className="rounded-2xl border border-border/70 bg-card p-5 shadow-card">
      <h2 className="mb-3 flex items-center gap-2 font-semibold">
        <Icon className={cn("size-5", tone === "success" ? "text-success" : "text-warning")} />{title}
      </h2>
      {items.length === 0 ? <p className="text-sm text-muted-foreground">{empty}</p> : (
        <ul className="space-y-1.5">
          {items.map((i) => <li key={i} className="flex gap-2 text-sm"><span className={cn("mt-2 size-1.5 shrink-0 rounded-full", tone === "success" ? "bg-success" : "bg-warning")} />{i}</li>)}
        </ul>
      )}
    </section>
  );
}
