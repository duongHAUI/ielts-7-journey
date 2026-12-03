"use client";

import Link from "next/link";
import { useState } from "react";
import { useQuery } from "@tanstack/react-query";
import { BookOpen, CheckCircle2, Clock, Gauge, History, PlayCircle, Target, TrendingDown } from "lucide-react";
import { buttonVariants } from "@/components/ui/button";
import { CardSkeleton, EmptyState, ErrorState } from "@/components/shared/feedback";
import { DataBadge, PageHeader } from "@/components/shared/page";
import { ProgressBar } from "@/components/shared/progress";
import { TrendLine } from "@/components/shared/charts";
import { Card } from "@/components/dashboard/widgets";
import { SkillLessons } from "@/components/skills/skill-lessons";
import { QUESTION_TYPE_LABEL, testsApi, type TestSummary } from "@/lib/api/learning";
import { SKILLS, formatBand } from "@/lib/skills";
import { cn } from "@/lib/utils";

const LEVELS = [
  { v: "Beginner", l: "Beginner" },
  { v: "Elementary", l: "Elementary" },
  { v: "IELTS", l: "IELTS" },
];

const TOPIC_LABEL: Record<string, string> = {
  "alphabet-numbers": "Alphabet & Numbers", "basic-conversations": "Basic Conversations", "daily-activities": "Daily Activities",
  shopping: "Shopping", transportation: "Transportation", directions: "Directions", map: "Map", "work-study": "Work & Study",
  "section-1": "Section 1", "section-2": "Section 2", "section-3": "Section 3", "section-4": "Section 4",
  "short-stories": "Short Stories", "daily-life": "Daily Life", "simple-articles": "Simple Articles", health: "Health",
  "everyday-topics": "Everyday Topics", culture: "Culture", "short-informative-texts": "Informative Texts", "descriptive-articles": "Descriptive Articles",
  travel: "Travel", science: "Science", education: "Education", environment: "Environment", history: "History", technology: "Technology",
};

export function PracticeHub({ skill, description }: { skill: "Listening" | "Reading"; description: string }) {
  const meta = SKILLS[skill];
  const summary = useQuery({ queryKey: ["practice", skill], queryFn: () => testsApi.practice(skill) });
  const tests = useQuery({ queryKey: ["tests", skill], queryFn: () => testsApi.list(skill) });
  const [level, setLevel] = useState<string>("");
  const [status, setStatus] = useState<"" | "todo" | "done">("");
  const [difficulty, setDifficulty] = useState<string>("");
  const base = skill === "Listening" ? "/listening" : "/reading";

  const filtered = (tests.data ?? []).filter((t) =>
    (!level || t.level === level) && (!difficulty || t.difficulty === difficulty) &&
    (!status || (status === "done" ? !!t.lastAttempt : !t.lastAttempt)));
  const s = summary.data;

  return (
    <div className="space-y-6">
      <PageHeader title={skill} description={description} />

      {summary.isError ? <ErrorState error={summary.error} onRetry={() => summary.refetch()} /> : !s ? (
        <div className="grid grid-cols-2 gap-3 lg:grid-cols-5">{[0, 1, 2, 3, 4].map((i) => <CardSkeleton key={i} lines={1} />)}</div>
      ) : (
        <>
          <div className="grid grid-cols-2 gap-3 lg:grid-cols-5">
            <Tile icon={CheckCircle2} label="Bài đã hoàn thành" value={`${s.completedTests}/${s.availableTests}`} cls={meta.text} />
            <Tile icon={Target} label="Kết quả gần nhất" value={s.latest ? `${s.latest.correct}/${s.latest.total}` : "—"} sub={s.latest ? `${Math.round(s.latest.percent)}%` : undefined} cls={meta.text} />
            <Tile icon={Gauge} label="Band ước tính" value={s.latestBand !== null ? formatBand(s.latestBand) : "—"} sub={s.latestBand === null ? "Cần bài thi đủ 40 câu" : undefined} cls={meta.text} />
            {skill === "Reading"
              ? <Tile icon={BookOpen} label="Tốc độ đọc TB" value={s.averageReadingWpm ? `${s.averageReadingWpm}` : "—"} sub={s.averageReadingWpm ? "từ/phút" : undefined} cls={meta.text} />
              : <Tile icon={Target} label="Độ chính xác TB" value={s.averageAccuracy !== null ? `${Math.round(s.averageAccuracy)}%` : "—"} cls={meta.text} />}
            <Tile icon={Clock} label="Thời gian luyện" value={`${s.practiceMinutes}`} sub="phút" cls={meta.text} />
          </div>

          {s.attempts > 0 && (
            <div className="grid grid-cols-1 gap-6 lg:grid-cols-[1fr_360px]">
              <Card title="Kết quả theo thời gian">
                <TrendLine data={[...s.history].reverse().map((h) => ({ date: h.submittedAt.slice(0, 10), percent: Math.round(h.percent) }))}
                  series={[{ key: "percent", label: "Tỷ lệ đúng (%)" }]} xKey="date" domain={[0, 100]} unit="%" label={`Tỷ lệ đúng ${skill} theo thời gian`} height={180} />
              </Card>
              <Card title="Theo dạng câu hỏi">
                {s.questionTypes.length === 0 ? <p className="text-sm text-muted-foreground">Chưa có dữ liệu.</p> : (
                  <ul className="space-y-3">
                    {s.questionTypes.map((t) => (
                      <li key={t.type}>
                        <div className="mb-1 flex justify-between gap-2 text-sm"><span className="truncate">{QUESTION_TYPE_LABEL[t.type]}</span><span className="shrink-0 text-xs text-muted-foreground tabular">{t.correct}/{t.total} · {Math.round(t.percent)}%</span></div>
                        <ProgressBar value={t.percent} barClassName={t.percent < 60 ? "bg-destructive/70" : meta.bar} label={QUESTION_TYPE_LABEL[t.type]} />
                      </li>
                    ))}
                  </ul>
                )}
                {s.weakTypes.length > 0 && (
                  <p className="mt-3 flex gap-1.5 rounded-xl bg-destructive/5 p-2.5 text-xs"><TrendingDown className="size-4 shrink-0 text-destructive" />
                    Cần luyện thêm: {s.weakTypes.map((t) => QUESTION_TYPE_LABEL[t.type]).join(", ")}</p>
                )}
                {s.parts.length > 0 && (
                  <div className="mt-4 border-t border-border pt-3">
                    <p className="mb-2 text-xs font-semibold text-muted-foreground uppercase">Theo phần thi IELTS</p>
                    <div className="grid grid-cols-2 gap-2">
                      {s.parts.map((p) => <div key={p.part} className="rounded-lg bg-muted/60 p-2 text-xs"><p className="font-medium">{p.part}</p><p className="tabular text-muted-foreground">{p.correct}/{p.total} · {Math.round(p.percent)}%</p></div>)}
                    </div>
                  </div>
                )}
              </Card>
            </div>
          )}
        </>
      )}

      <section className="space-y-4">
        <div className="flex flex-col gap-3 lg:flex-row lg:items-center lg:justify-between">
          <h2 className="font-semibold">Bài luyện tập</h2>
          <div className="no-scrollbar -mx-4 flex gap-2 overflow-x-auto px-4 sm:mx-0 sm:flex-wrap sm:px-0">
            <Chip on={!level} onClick={() => setLevel("")}>Tất cả</Chip>
            {LEVELS.map((l) => <Chip key={l.v} on={level === l.v} onClick={() => setLevel(l.v)}>{l.l}</Chip>)}
            <span className="mx-1 w-px shrink-0 bg-border" />
            <Chip on={status === "todo"} onClick={() => setStatus(status === "todo" ? "" : "todo")}>Chưa làm</Chip>
            <Chip on={status === "done"} onClick={() => setStatus(status === "done" ? "" : "done")}>Đã làm</Chip>
            <select value={difficulty} onChange={(e) => setDifficulty(e.target.value)} aria-label="Độ khó" className="h-9 shrink-0 rounded-full border border-border bg-card px-3 text-sm">
              <option value="">Mọi độ khó</option><option value="Easy">Dễ</option><option value="Medium">Trung bình</option><option value="Hard">Khó</option>
            </select>
          </div>
        </div>

        {tests.isError ? <ErrorState error={tests.error} onRetry={() => tests.refetch()} /> : !tests.data ? (
          <div className="grid gap-3 md:grid-cols-2 xl:grid-cols-3">{[0, 1, 2].map((i) => <CardSkeleton key={i} />)}</div>
        ) : filtered.length === 0 ? (
          <EmptyState title="Không có bài phù hợp" description="Thử đổi bộ lọc." />
        ) : (
          LEVELS.filter((l) => !level || l.v === level).map((l) => {
            const group = filtered.filter((t) => t.level === l.v);
            if (!group.length) return null;
            return (
              <div key={l.v}>
                <p className="mb-2 text-sm font-semibold text-muted-foreground">{l.l}</p>
                <div className="grid gap-3 md:grid-cols-2 xl:grid-cols-3">{group.map((t) => <TestCard key={t.id} t={t} href={`${base}/${t.id}`} />)}</div>
              </div>
            );
          })
        )}
      </section>

      {s && s.history.length > 0 && (
        <Card title={<span className="flex items-center gap-2"><History className="size-4" /> Lịch sử luyện {skill}</span>}>
          <ul className="divide-y divide-border">
            {s.history.map((h) => (
              <li key={h.attemptId}>
                <Link href={`/results/${h.attemptId}`} className="flex items-center justify-between gap-3 py-2.5 text-sm hover:text-primary">
                  <span className="min-w-0"><span className="block truncate font-medium">{h.title}</span>
                    <span className="text-xs text-muted-foreground">{new Date(h.submittedAt).toLocaleString("vi-VN", { dateStyle: "short", timeStyle: "short" })} · {h.mode === "Exam" ? "Thi thật" : "Luyện tập"}</span></span>
                  <span className="shrink-0 font-semibold tabular">{h.correct}/{h.total}</span>
                </Link>
              </li>
            ))}
          </ul>
        </Card>
      )}

      <SkillLessons embedded skill={skill} title={`Bài học ${skill} theo lộ trình`} description="Kiến thức và kỹ thuật nền tảng, mở khóa theo tiến độ" />
    </div>
  );
}

function Tile({ icon: Icon, label, value, sub, cls }: { icon: React.ComponentType<{ className?: string }>; label: string; value: string; sub?: string; cls: string }) {
  return (
    <div className="rounded-2xl border border-border/70 bg-card p-4 shadow-card">
      <p className="flex items-center gap-1.5 text-xs text-muted-foreground"><Icon className={cn("size-4", cls)} />{label}</p>
      <p className="mt-1 text-2xl font-bold tabular">{value}{sub && <span className="ml-1 text-xs font-medium text-muted-foreground">{sub}</span>}</p>
    </div>
  );
}

function Chip({ on, onClick, children }: { on: boolean; onClick: () => void; children: React.ReactNode }) {
  return <button onClick={onClick} aria-pressed={on} className={cn("h-9 shrink-0 rounded-full border px-3.5 text-sm transition-colors", on ? "border-primary bg-primary text-primary-foreground" : "border-border bg-card hover:border-primary/40")}>{children}</button>;
}

const DIFF: Record<string, string> = { Easy: "Dễ", Medium: "Trung bình", Hard: "Khó" };

function TestCard({ t, href }: { t: TestSummary; href: string }) {
  const done = t.lastAttempt;
  return (
    <Link href={href} className="flex h-full flex-col rounded-2xl border border-border/70 bg-card p-4 shadow-card transition-colors hover:border-primary/40">
      <div className="mb-2 flex flex-wrap gap-1.5 text-[11px]">
        {t.topics.slice(0, 2).map((x) => <span key={x} className="rounded-full bg-primary-soft px-2 py-0.5 font-medium text-secondary-foreground">{TOPIC_LABEL[x] ?? x}</span>)}
        <span className="rounded-full bg-muted px-2 py-0.5">{DIFF[t.difficulty]}</span>
        {t.isSeed && <DataBadge kind="seed" />}
      </div>
      <p className="font-semibold">{t.title}</p>
      <p className="mt-1 line-clamp-2 text-sm text-muted-foreground">{t.description}</p>
      <div className="mt-auto flex items-center justify-between gap-2 pt-3 text-xs text-muted-foreground">
        <span>{t.questionCount} câu · {t.durationMinutes} phút</span>
        {t.inProgressAttemptId ? <span className={cn(buttonVariants({ size: "xs" }))}><PlayCircle /> Làm tiếp</span>
          : done ? <span className="flex items-center gap-1 font-medium text-success"><CheckCircle2 className="size-3.5" /> Đã làm</span>
          : <span className="font-medium text-primary">Bắt đầu →</span>}
      </div>
    </Link>
  );
}
