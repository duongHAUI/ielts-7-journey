"use client";

import { useEffect, useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { AlertTriangle, CalendarClock, CheckCircle2, Loader2, Lock, MapPin, Rocket } from "lucide-react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { ErrorState, PageSkeleton } from "@/components/shared/feedback";
import { errorMessage } from "@/lib/api/client";
import { roadmapApi, type RoadmapInfo } from "@/lib/api/learning";
import { SKILLS } from "@/lib/skills";
import { cn } from "@/lib/utils";
import { Header } from "./profile-step";

const MINUTES = [15, 30, 45, 60, 90, 120];

export function RoadmapStep({ onConfirmed }: { onConfirmed: () => void }) {
  const qc = useQueryClient();
  const roadmap = useQuery({ queryKey: ["roadmap"], queryFn: roadmapApi.get });
  const [generated, setInfo] = useState<RoadmapInfo | null>(null);
  // Show the latest proposal from this session, or an existing one after a refresh.
  const info = generated ?? roadmap.data?.roadmap ?? null;

  const generate = useMutation({
    mutationFn: roadmapApi.generate,
    onSuccess: (r) => { setInfo(r); qc.invalidateQueries({ queryKey: ["roadmap"] }); },
    onError: (e) => toast.error(errorMessage(e)),
  });
  const confirm = useMutation({
    mutationFn: roadmapApi.confirm,
    onSuccess: onConfirmed,
    onError: (e) => toast.error(errorMessage(e)),
  });

  // Create the first proposal automatically (or reuse an existing unconfirmed one after refresh).
  useEffect(() => {
    if (roadmap.data && !roadmap.data.roadmap && !generated && !generate.isPending && !generate.isError) generate.mutate({});
  }, [roadmap.data]); // eslint-disable-line react-hooks/exhaustive-deps

  if (roadmap.isError) return <ErrorState error={roadmap.error} onRetry={() => roadmap.refetch()} />;
  if (!info || !roadmap.data) return <PageSkeleton />;
  const stages = roadmap.data.stages;

  return (
    <div className="space-y-6">
      <Header title="Lộ trình đề xuất cho bạn" desc={info.rationale} />

      {info.warnings.map((w) => (
        <div key={w} className="flex gap-3 rounded-2xl border border-warning/30 bg-warning/10 p-4 text-sm">
          <AlertTriangle className="mt-0.5 size-5 shrink-0 text-[oklch(0.55_0.13_70)]" />{w}
        </div>
      ))}

      <div className="grid grid-cols-1 gap-4 lg:grid-cols-[1fr_320px]">
        <ol className="relative space-y-3 before:absolute before:top-4 before:bottom-4 before:left-[19px] before:w-0.5 before:bg-border">
          {stages.map((s) => {
            const before = s.order < info.startStageOrder;
            const isStart = s.order === info.startStageOrder;
            const beyond = s.order > info.targetStageOrder;
            return (
              <li key={s.id} className="relative flex gap-4">
                <span className={cn("z-10 grid size-10 shrink-0 place-items-center rounded-full border-2 text-sm font-bold",
                  isStart ? "border-primary bg-primary text-primary-foreground" : before ? "border-success bg-success text-white" : "border-border bg-card text-muted-foreground")}>
                  {before ? <CheckCircle2 className="size-5" /> : isStart ? <MapPin className="size-5" /> : s.order}
                </span>
                <div className={cn("flex-1 rounded-2xl border bg-card p-4 shadow-card", isStart ? "border-primary/50 ring-1 ring-primary/30" : "border-border/70", beyond && "opacity-60")}>
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <p className="font-semibold">{s.title} <span className="font-normal text-muted-foreground">· {s.subtitle}</span></p>
                    <span className="rounded-full bg-muted px-2.5 py-0.5 text-xs font-medium">{s.bandLabel}</span>
                  </div>
                  <p className="mt-1 text-sm text-muted-foreground">{s.description}</p>
                  <p className="mt-2 text-xs text-muted-foreground">
                    {before ? "Có thể bỏ qua – vẫn mở để ôn tập" : isStart ? "Bạn bắt đầu tại đây" : beyond ? "Ngoài mục tiêu hiện tại" : <span className="inline-flex items-center gap-1"><Lock className="size-3" /> Mở khi hoàn thành giai đoạn trước</span>}
                    {" · "}{s.totalLessons} bài · ~{s.estimatedHours} giờ
                  </p>
                </div>
              </li>
            );
          })}
        </ol>

        <aside className="space-y-4 lg:sticky lg:top-24 lg:self-start">
          <div className="rounded-2xl border border-border/70 bg-card p-5 shadow-card">
            <p className="mb-1 flex items-center gap-2 text-sm text-muted-foreground"><CalendarClock className="size-4 text-primary" /> Dự kiến hoàn thành</p>
            <p className="text-2xl font-bold">~{info.estimatedWeeks} tuần</p>
            <p className="text-sm text-muted-foreground">{info.estimatedHours} giờ · {info.dailyMinutes} phút/ngày · {info.studyDaysPerWeek} ngày/tuần</p>
            <p className="mt-2 text-xs text-muted-foreground">Đây là ước tính định hướng, không phải cam kết đạt band sau một số bài học cố định.</p>
          </div>

          <div className="rounded-2xl border border-border/70 bg-card p-5 shadow-card">
            <p className="mb-3 font-semibold">Điều chỉnh lộ trình</p>
            <p className="mb-2 text-sm text-muted-foreground">Thời gian học mỗi ngày</p>
            <div className="mb-4 flex flex-wrap gap-2">
              {MINUTES.map((m) => (
                <button key={m} type="button" disabled={generate.isPending}
                  onClick={() => generate.mutate({ dailyMinutes: m, startStageOrder: info.startStageOrder })}
                  className={cn("h-10 rounded-xl border px-3 text-sm font-medium", info.dailyMinutes === m ? "border-primary bg-primary text-primary-foreground" : "border-border hover:border-primary/40")}>
                  {m}′
                </button>
              ))}
            </div>
            <p className="mb-2 text-sm text-muted-foreground">Giai đoạn bắt đầu</p>
            <div className="flex flex-wrap gap-2">
              {stages.map((s) => (
                <button key={s.id} type="button" disabled={generate.isPending}
                  onClick={() => generate.mutate({ startStageOrder: s.order })}
                  className={cn("size-10 rounded-xl border text-sm font-semibold", info.startStageOrder === s.order ? "border-primary bg-primary text-primary-foreground" : "border-border hover:border-primary/40")}
                  title={s.title}>
                  {s.order}
                </button>
              ))}
            </div>
            {generate.isPending && <p className="mt-3 flex items-center gap-2 text-xs text-muted-foreground"><Loader2 className="size-3.5 animate-spin" /> Đang cập nhật…</p>}
          </div>

          {info.prioritySkills.length > 0 && (
            <div className="rounded-2xl bg-primary-soft p-4">
              <p className="mb-2 text-sm font-semibold">Ưu tiên</p>
              <div className="flex flex-wrap gap-2">
                {info.prioritySkills.map((s) => <span key={s} className={cn("rounded-full bg-card px-3 py-1 text-sm font-medium", SKILLS[s].text)}>{SKILLS[s].label}</span>)}
              </div>
            </div>
          )}

          <Button size="lg" className="w-full" onClick={() => confirm.mutate()} disabled={confirm.isPending || generate.isPending}>
            {confirm.isPending ? <Loader2 className="animate-spin" /> : <Rocket />} Xác nhận & bắt đầu học
          </Button>
        </aside>
      </div>
    </div>
  );
}
