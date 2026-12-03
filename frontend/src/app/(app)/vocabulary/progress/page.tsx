"use client";

import Link from "next/link";
import { useState } from "react";
import { useQuery } from "@tanstack/react-query";
import { AlertTriangle, Brain } from "lucide-react";
import { buttonVariants } from "@/components/ui/button";
import { EmptyState, ErrorState, PageSkeleton } from "@/components/shared/feedback";
import { TimeBars } from "@/components/shared/charts";
import { Card } from "@/components/dashboard/widgets";
import { STATUS_LABEL, vocabApi } from "@/lib/api/vocabulary";
import { cn } from "@/lib/utils";

const MODE_LABEL: Record<string, string> = {
  mixed: "Tổng hợp", meaning: "Chọn nghĩa", word: "Chọn từ", "fill-blank": "Điền từ", listen: "Nghe", match: "Ghép nghĩa", scramble: "Sắp xếp chữ", collocation: "Collocation",
};

export default function VocabProgressPage() {
  const q = useQuery({ queryKey: ["vocab", "stats"], queryFn: vocabApi.stats });
  const [range, setRange] = useState<"daily" | "weekly">("daily");
  if (q.isPending) return <PageSkeleton />;
  if (q.isError) return <ErrorState error={q.error} onRetry={() => q.refetch()} />;
  const s = q.data;
  const total = s.learning + s.reviewing + s.mastered;

  if (total === 0)
    return <EmptyState icon={Brain} title="Chưa có dữ liệu từ vựng" description="Hãy học vài từ đầu tiên. Tiến độ ghi nhớ sẽ xuất hiện ở đây." action={<Link href="/vocabulary/review" className={buttonVariants()}>Bắt đầu học</Link>} />;

  const parts = [
    { k: "Learning" as const, v: s.learning, cls: "bg-primary/50" },
    { k: "Reviewing" as const, v: s.reviewing, cls: "bg-primary" },
    { k: "Mastered" as const, v: s.mastered, cls: "bg-success" },
  ];

  return (
    <div className="space-y-6">
      <div className="grid grid-cols-2 gap-3 lg:grid-cols-4">
        <Tile label="Từ đã học" value={String(total)} />
        <Tile label="Đã thuộc" value={String(s.mastered)} />
        <Tile label="Đang chờ ôn" value={String(s.due)} />
        <Tile label="Tỷ lệ ghi nhớ (30 ngày)" value={s.retentionRate30d === null ? "—" : `${s.retentionRate30d}%`} sub={`${s.reviews30d} lượt ôn`} />
      </div>

      <Card title="Trạng thái ghi nhớ">
        <div className="flex h-3 w-full gap-0.5 overflow-hidden rounded-full" role="img" aria-label={parts.map((p) => `${STATUS_LABEL[p.k]} ${p.v}`).join(", ")}>
          {parts.filter((p) => p.v > 0).map((p) => <span key={p.k} className={p.cls} style={{ width: `${(p.v / total) * 100}%` }} />)}
        </div>
        <ul className="mt-3 flex flex-wrap gap-4 text-sm">
          {parts.map((p) => <li key={p.k} className="flex items-center gap-1.5"><span className={cn("size-2.5 rounded-sm", p.cls)} />{STATUS_LABEL[p.k]} <b className="tabular">{p.v}</b></li>)}
        </ul>
        <p className="mt-2 text-xs text-muted-foreground">“Đã thuộc” = khoảng ôn lại từ 21 ngày trở lên.</p>
      </Card>

      <Card title="Hoạt động học từ" action={
        <div className="flex rounded-lg bg-muted p-0.5 text-xs">
          {(["daily", "weekly"] as const).map((r) => <button key={r} onClick={() => setRange(r)} className={cn("rounded-md px-2.5 py-1", range === r && "bg-card font-semibold shadow-sm")}>{r === "daily" ? "30 ngày" : "12 tuần"}</button>)}
        </div>}>
        {range === "daily"
          ? <TimeBars data={s.daily30} series={[{ key: "reviews", label: "Lượt ôn" }, { key: "newWords", label: "Từ mới" }]} label="Hoạt động 30 ngày" />
          : <TimeBars data={s.weekly12.map((w) => ({ ...w, date: w.weekStart }))} series={[{ key: "reviews", label: "Lượt ôn" }, { key: "newWords", label: "Từ mới" }]} label="Hoạt động theo tuần" />}
      </Card>

      <div className="grid grid-cols-1 gap-6 lg:grid-cols-2">
        <Card title="Từ thường xuyên sai" action={s.frequentlyWrong.length > 0 && <Link href="/vocabulary/quiz" className="text-sm font-medium text-primary hover:underline">Luyện ngay</Link>}>
          {s.frequentlyWrong.length === 0 ? <p className="text-sm text-muted-foreground">Chưa có từ nào bị sai nhiều lần. Tuyệt vời!</p> : (
            <ul className="divide-y divide-border">
              {s.frequentlyWrong.map((w) => (
                <li key={w.id} className="flex items-center justify-between gap-3 py-2.5 text-sm">
                  <div className="min-w-0"><p className="font-semibold">{w.word}</p><p className="truncate text-muted-foreground">{w.meaningVi}</p></div>
                  <span className="flex shrink-0 items-center gap-1 text-destructive tabular"><AlertTriangle className="size-3.5" />{w.wrongCount + w.lapses} lần</span>
                </li>
              ))}
            </ul>
          )}
          <p className="mt-3 text-xs text-muted-foreground">Từ hay sai được đưa vào lịch ôn sớm hơn và xuất hiện trong kế hoạch học hôm nay.</p>
        </Card>
        <Card title="Quiz gần đây">
          {s.recentQuizzes.length === 0 ? <p className="text-sm text-muted-foreground">Bạn chưa làm quiz nào.</p> : (
            <ul className="divide-y divide-border">
              {s.recentQuizzes.map((qz) => (
                <li key={qz.id} className="flex items-center justify-between py-2.5 text-sm">
                  <span>{MODE_LABEL[qz.mode] ?? qz.mode} · <span className="text-muted-foreground">{new Date(qz.createdAt).toLocaleDateString("vi-VN")}</span></span>
                  <b className="tabular">{qz.correct}/{qz.total}</b>
                </li>
              ))}
            </ul>
          )}
        </Card>
      </div>
    </div>
  );
}

function Tile({ label, value, sub }: { label: string; value: string; sub?: string }) {
  return (
    <div className="rounded-2xl border border-border/70 bg-card p-4 shadow-card">
      <p className="text-xs text-muted-foreground">{label}</p>
      <p className="mt-1 text-2xl font-bold tabular">{value}</p>
      {sub && <p className="text-xs text-muted-foreground">{sub}</p>}
    </div>
  );
}
