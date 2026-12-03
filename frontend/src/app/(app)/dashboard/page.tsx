"use client";

import Link from "next/link";
import { useQuery } from "@tanstack/react-query";
import { ArrowRight, CalendarDays, Clock, Sparkles, Target } from "lucide-react";
import { buttonVariants } from "@/components/ui/button";
import { ErrorState, PageSkeleton } from "@/components/shared/feedback";
import { DataBadge } from "@/components/shared/page";
import { RingGauge } from "@/components/shared/progress";
import { Card, RoadmapStepper, SkillCard, StreakCard, TodayPlan, WeaknessList } from "@/components/dashboard/widgets";
import { dashboardApi, roadmapApi } from "@/lib/api/learning";
import { formatBand } from "@/lib/skills";
import { cn } from "@/lib/utils";

function greeting() {
  const h = new Date().getHours();
  return h < 11 ? "Chào buổi sáng" : h < 14 ? "Chào buổi trưa" : h < 18 ? "Chào buổi chiều" : "Chào buổi tối";
}

export default function DashboardPage() {
  const dash = useQuery({ queryKey: ["dashboard"], queryFn: dashboardApi.get });
  const roadmap = useQuery({ queryKey: ["roadmap"], queryFn: roadmapApi.get });

  if (dash.isPending) return <PageSkeleton />;
  if (dash.isError) return <ErrorState error={dash.error} onRetry={() => dash.refetch()} />;
  const d = dash.data;
  const hours = Math.floor(d.totalMinutes / 60);
  const mins = d.totalMinutes % 60;
  const firstName = d.displayName.trim().split(/\s+/).pop();

  return (
    <div className="space-y-6">
      <div className="grid grid-cols-1 gap-6 lg:grid-cols-[1fr_360px] 2xl:grid-cols-[1fr_400px]">
        {/* Welcome */}
        <section className="relative overflow-hidden rounded-3xl bg-gradient-to-br from-[oklch(0.55_0.2_285)] via-[oklch(0.5_0.2_275)] to-[oklch(0.52_0.17_258)] p-6 text-white shadow-raised sm:p-8">
          <div className="pointer-events-none absolute -top-16 -right-10 size-64 rounded-full bg-white/10 blur-2xl" />
          <Target className="pointer-events-none absolute right-6 bottom-4 size-32 text-white/10 sm:size-44" strokeWidth={1.25} />
          <p className="text-sm text-white/80">{greeting()}, {firstName} 👋</p>
          <h1 className="mt-1 text-2xl leading-tight font-bold text-white sm:text-[2rem]">
            Cùng hướng tới <span className="text-[oklch(0.88_0.14_85)]">IELTS {formatBand(d.targetBand)}</span> nhé!
          </h1>
          <p className="mt-2 max-w-md text-sm text-white/85">
            {d.continueLesson
              ? <>Bài tiếp theo: <b>{d.continueLesson.title}</b> · {d.continueLesson.estimatedMinutes} phút</>
              : "Học đều đặn mỗi ngày, bạn sẽ làm được!"}
          </p>
          <div className="mt-5 flex flex-wrap gap-2">
            <Link href={d.continueLesson ? `/lessons/${d.continueLesson.slug}` : "/roadmap"}
              className={cn(buttonVariants({ size: "lg" }), "bg-white text-primary shadow-none hover:bg-white/90")}>
              {d.continueLesson?.state === "InProgress" ? "Tiếp tục học" : "Bắt đầu học ngay"} <ArrowRight data-icon="inline-end" />
            </Link>
            {d.daysToExam !== null && (
              <span className="inline-flex h-11 items-center gap-2 rounded-xl bg-white/15 px-4 text-sm font-medium">
                <CalendarDays className="size-4" /> Còn {d.daysToExam} ngày đến kỳ thi
              </span>
            )}
          </div>
        </section>

        {/* Overall progress */}
        <Card title="Tiến độ tổng quan">
          <div className="flex items-center gap-5">
            <RingGauge value={d.overallProgressPercent} size={104} label={`${Math.round(d.overallProgressPercent)}%`} sublabel="lộ trình" />
            <dl className="space-y-1.5 text-sm">
              <div><dt className="inline text-muted-foreground">Mục tiêu: </dt><dd className="inline font-semibold">IELTS {formatBand(d.targetBand)}</dd></div>
              <div><dt className="inline text-muted-foreground">Trình độ: </dt><dd className="inline font-semibold">{d.currentLevelLabel}</dd></div>
              <div><dt className="inline text-muted-foreground">Giai đoạn: </dt><dd className="inline font-semibold">{d.currentStageOrder}. {d.currentStageTitle}</dd></div>
              <div className="flex items-center gap-1.5 text-muted-foreground"><Clock className="size-3.5" /> {hours > 0 ? `${hours} giờ ` : ""}{mins} phút · {d.daysStudied} ngày học</div>
            </dl>
          </div>
          <div className="mt-4 rounded-xl bg-muted/60 p-3 text-sm">
            {d.estimatedOverallBand !== null ? (
              <div className="flex items-center justify-between gap-2">
                <span className="text-muted-foreground">Band ước tính hiện tại</span>
                <span className="flex items-center gap-2 font-bold">{formatBand(d.estimatedOverallBand)} <DataBadge kind="estimate" /></span>
              </div>
            ) : (
              <p className="text-muted-foreground">
                <Sparkles className="mr-1 inline size-4 text-primary" />
                Chưa đủ dữ liệu để ước tính band. Cần kết quả cả 4 kỹ năng (bài thi thử, Writing, Speaking).
              </p>
            )}
          </div>
        </Card>
      </div>

      <div className="grid grid-cols-1 gap-6 lg:grid-cols-[1fr_360px] 2xl:grid-cols-[1fr_400px]">
        <div className="min-w-0 space-y-6">
          <Card title="Lộ trình học cá nhân hóa" action={<Link href="/roadmap" className="flex items-center gap-1 text-sm font-medium text-primary hover:underline">Xem chi tiết <ArrowRight className="size-4" /></Link>}>
            {roadmap.data ? <RoadmapStepper stages={roadmap.data.stages} current={roadmap.data.currentStageOrder} /> : <div className="h-20 animate-pulse rounded-xl bg-muted" />}
          </Card>

          <div>
            <h2 className="mb-3 font-semibold">Các kỹ năng của bạn</h2>
            <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
              {d.skills.map((s) => <SkillCard key={s.skill} s={s} />)}
            </div>
          </div>

          <Card title="Điểm yếu cần khắc phục" action={d.prioritySkills.length > 0 && <span className="text-xs text-muted-foreground">Ưu tiên: {d.prioritySkills.join(", ")}</span>}>
            <WeaknessList items={d.weaknesses} />
          </Card>
        </div>

        <div className="space-y-6">
          <Card title="Hôm nay bạn cần học" action={<span className="rounded-full bg-primary-soft px-2.5 py-0.5 text-xs font-semibold text-primary">{d.todayPlan.totalMinutes} phút</span>}>
            <TodayPlan plan={d.todayPlan} />
          </Card>
          <Card title="Chuỗi ngày học">
            <StreakCard streak={d.streak} />
          </Card>
        </div>
      </div>
    </div>
  );
}
