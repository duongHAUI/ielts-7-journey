"use client";

import Link from "next/link";
import { useState } from "react";
import { keepPreviousData, useQuery } from "@tanstack/react-query";
import { Brain, ChevronLeft, ChevronRight, Flame, GraduationCap, Heart, Layers, ListChecks, Search, Sparkles, Target } from "lucide-react";
import { Button, buttonVariants } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { CardSkeleton, EmptyState, ErrorState } from "@/components/shared/feedback";
import { ProgressBar } from "@/components/shared/progress";
import { TimeBars } from "@/components/shared/charts";
import { Card } from "@/components/dashboard/widgets";
import { AddWordDialog, WordCard, WordDialog } from "@/components/vocabulary/word-ui";
import { vocabApi, type Word, type WordFilter } from "@/lib/api/vocabulary";
import { cn } from "@/lib/utils";

const STATUSES = [
  { v: "", l: "Tất cả" }, { v: "new", l: "Chưa học" }, { v: "learning", l: "Đang học" }, { v: "reviewing", l: "Đang ôn" },
  { v: "mastered", l: "Đã thuộc" }, { v: "due", l: "Đến hạn ôn" }, { v: "favorite", l: "Yêu thích" }, { v: "personal", l: "Từ của tôi" },
];

export default function VocabularyPage() {
  const summary = useQuery({ queryKey: ["vocab", "summary"], queryFn: vocabApi.summary });
  const facets = useQuery({ queryKey: ["vocab", "facets"], queryFn: vocabApi.facets });
  const [filter, setFilter] = useState<WordFilter>({ page: 1, pageSize: 24 });
  const [search, setSearch] = useState("");
  const words = useQuery({ queryKey: ["vocab", "words", filter], queryFn: () => vocabApi.words(filter), placeholderData: keepPreviousData });
  const [open, setOpen] = useState<Word | null>(null);

  const s = summary.data;
  const setF = (patch: Partial<WordFilter>) => setFilter((f) => ({ ...f, ...patch, page: patch.page ?? 1 }));
  const totalPages = words.data ? Math.max(1, Math.ceil(words.data.total / words.data.pageSize)) : 1;

  return (
    <div className="space-y-6">
      {summary.isError ? <ErrorState error={summary.error} onRetry={() => summary.refetch()} /> : !s ? (
        <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">{[0, 1, 2, 3].map((i) => <CardSkeleton key={i} lines={1} />)}</div>
      ) : (
        <>
          <div className="grid grid-cols-2 gap-3 lg:grid-cols-6">
            <Stat icon={GraduationCap} label="Đã học" value={s.learned} sub={`/${s.totalWords} từ`} />
            <Stat icon={Sparkles} label="Đã thuộc" value={s.mastered} />
            <Stat icon={Brain} label="Cần ôn" value={s.dueNow} highlight={s.dueNow > 0} />
            <Stat icon={Target} label="Từ mới hôm nay" value={s.newToday} sub={`/${s.dailyNewGoal}`} />
            <Stat icon={Flame} label="Chuỗi ngày học" value={s.streak} sub="ngày" />
            <Stat icon={Heart} label="Yêu thích" value={s.favorites} />
          </div>

          <div className="grid grid-cols-1 gap-6 lg:grid-cols-[1fr_340px]">
            <Card title="Hoạt động 14 ngày qua">
              {s.last14Days.every((d) => d.reviews === 0 && d.newWords === 0) ? (
                <EmptyState title="Chưa có hoạt động" description="Bắt đầu phiên ôn tập đầu tiên để theo dõi tiến độ học từ mỗi ngày." className="py-8" />
              ) : (
                <TimeBars data={s.last14Days} series={[{ key: "reviews", label: "Lượt ôn" }, { key: "newWords", label: "Từ mới" }]} label="Lượt ôn và từ mới theo ngày" />
              )}
            </Card>
            <div className="space-y-4">
              <Card title="Mục tiêu hôm nay">
                <div className="mb-1 flex justify-between text-sm"><span className="text-muted-foreground">Từ mới</span><b className="tabular">{s.newToday}/{s.dailyNewGoal}</b></div>
                <ProgressBar value={(s.newToday / Math.max(1, s.dailyNewGoal)) * 100} barClassName="bg-vocabulary" label="Mục tiêu từ mới hôm nay" />
                <Link href="/vocabulary/review" className={cn(buttonVariants({ size: "lg" }), "mt-4 w-full")}>
                  <Brain /> {s.dueNow > 0 ? `Ôn ${s.dueNow} từ đến hạn` : s.newToday < s.dailyNewGoal ? "Học từ mới" : "Ôn tập thêm"}
                </Link>
              </Card>
              <div className="grid grid-cols-2 gap-3">
                <Link href="/vocabulary/flashcards" className="flex flex-col gap-2 rounded-2xl border border-border/70 bg-card p-4 shadow-card hover:border-primary/40"><Layers className="size-5 text-primary" /><span className="text-sm font-semibold">Flashcards</span></Link>
                <Link href="/vocabulary/quiz" className="flex flex-col gap-2 rounded-2xl border border-border/70 bg-card p-4 shadow-card hover:border-primary/40"><ListChecks className="size-5 text-primary" /><span className="text-sm font-semibold">Quiz từ vựng</span></Link>
              </div>
            </div>
          </div>
        </>
      )}

      {facets.data && (
        <div className="space-y-4">
          <div>
            <h2 className="mb-3 font-semibold">Theo trình độ</h2>
            <div className="no-scrollbar -mx-4 flex gap-3 overflow-x-auto px-4 pb-1 sm:mx-0 sm:grid sm:grid-cols-3 sm:px-0 lg:grid-cols-6">
              {facets.data.categories.map((c) => (
                <button key={c.value} onClick={() => setF({ category: filter.category === c.value ? undefined : c.value })}
                  className={cn("min-w-36 shrink-0 rounded-2xl border p-3.5 text-left transition-colors", filter.category === c.value ? "border-primary bg-primary-soft" : "border-border/70 bg-card hover:border-primary/40")}>
                  <p className="text-sm font-semibold">{c.label}</p>
                  <p className="mb-2 text-xs text-muted-foreground tabular">{c.learned}/{c.count} từ đã học</p>
                  <ProgressBar value={c.count ? (c.learned / c.count) * 100 : 0} className="h-1.5" barClassName="bg-vocabulary" label={c.label} />
                </button>
              ))}
            </div>
          </div>
          <div>
            <h2 className="mb-3 font-semibold">Chủ đề IELTS</h2>
            <div className="flex flex-wrap gap-2">
              {facets.data.topics.map((t) => (
                <button key={t.value} onClick={() => setF({ topic: filter.topic === t.value ? undefined : t.value })}
                  className={cn("h-9 rounded-full border px-3.5 text-sm font-medium transition-colors", filter.topic === t.value ? "border-primary bg-primary text-primary-foreground" : "border-border bg-card hover:border-primary/40")}>
                  {t.label} <span className="opacity-70 tabular">{t.learned}/{t.count}</span>
                </button>
              ))}
            </div>
          </div>
        </div>
      )}

      <section className="space-y-4">
        <div className="flex flex-col gap-3 sm:flex-row sm:items-center">
          <form className="relative flex-1" onSubmit={(e) => { e.preventDefault(); setF({ search: search.trim() || undefined }); }}>
            <Search className="pointer-events-none absolute top-1/2 left-3.5 size-4 -translate-y-1/2 text-muted-foreground" />
            <Input value={search} onChange={(e) => setSearch(e.target.value)} placeholder="Tìm từ tiếng Anh hoặc nghĩa tiếng Việt…" className="pl-10" aria-label="Tìm từ" />
          </form>
          <AddWordDialog />
        </div>
        <div className="no-scrollbar -mx-4 flex gap-2 overflow-x-auto px-4 sm:mx-0 sm:flex-wrap sm:px-0">
          {STATUSES.map((st) => (
            <button key={st.v} onClick={() => setF({ status: st.v || undefined })}
              className={cn("h-9 shrink-0 rounded-full border px-3.5 text-sm transition-colors", (filter.status ?? "") === st.v ? "border-primary bg-primary-soft font-semibold text-primary" : "border-border bg-card text-muted-foreground hover:text-foreground")}>
              {st.l}
            </button>
          ))}
          {(filter.category || filter.topic || filter.search) && (
            <button onClick={() => { setSearch(""); setFilter({ page: 1, pageSize: 24, status: filter.status }); }} className="h-9 shrink-0 px-2 text-sm text-primary hover:underline">Xóa bộ lọc</button>
          )}
        </div>

        {words.isError ? <ErrorState error={words.error} onRetry={() => words.refetch()} /> : !words.data ? (
          <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4">{Array.from({ length: 8 }).map((_, i) => <CardSkeleton key={i} lines={2} />)}</div>
        ) : words.data.items.length === 0 ? (
          <EmptyState icon={Search} title="Không tìm thấy từ nào" description="Thử bỏ bớt bộ lọc hoặc thêm từ mới vào sổ tay của bạn." />
        ) : (
          <>
            <p className="text-sm text-muted-foreground">{words.data.total} từ</p>
            <div className={cn("grid gap-3 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4", words.isFetching && "opacity-70")}>
              {words.data.items.map((w) => <WordCard key={w.id} word={w} onOpen={() => setOpen(w)} />)}
            </div>
            {totalPages > 1 && (
              <div className="flex items-center justify-center gap-3">
                <Button variant="outline" size="icon" disabled={filter.page === 1} onClick={() => setF({ page: (filter.page ?? 1) - 1 })} aria-label="Trang trước"><ChevronLeft /></Button>
                <span className="text-sm tabular">{filter.page}/{totalPages}</span>
                <Button variant="outline" size="icon" disabled={filter.page === totalPages} onClick={() => setF({ page: (filter.page ?? 1) + 1 })} aria-label="Trang sau"><ChevronRight /></Button>
              </div>
            )}
            <div className="flex justify-center">
              <Link href={`/vocabulary/flashcards?${new URLSearchParams(Object.entries({ category: filter.category ?? "", topic: filter.topic ?? "", status: filter.status ?? "" }).filter(([, v]) => v)).toString()}`} className={buttonVariants({ variant: "outline" })}>
                <Layers /> Học các từ này bằng Flashcards
              </Link>
            </div>
          </>
        )}
      </section>

      <WordDialog word={open} onOpenChange={(o) => !o && setOpen(null)} />
    </div>
  );
}

function Stat({ icon: Icon, label, value, sub, highlight }: { icon: React.ComponentType<{ className?: string }>; label: string; value: number; sub?: string; highlight?: boolean }) {
  return (
    <div className={cn("rounded-2xl border bg-card p-4 shadow-card", highlight ? "border-vocabulary/40" : "border-border/70")}>
      <p className="flex items-center gap-1.5 text-xs text-muted-foreground"><Icon className="size-4 text-vocabulary" />{label}</p>
      <p className="mt-1 text-2xl font-bold tabular">{value}<span className="text-sm font-medium text-muted-foreground">{sub}</span></p>
    </div>
  );
}
