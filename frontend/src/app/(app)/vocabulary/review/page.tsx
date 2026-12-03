"use client";

import Link from "next/link";
import { useEffect, useRef, useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { CheckCircle2, Eye, PartyPopper, RotateCcw } from "lucide-react";
import { toast } from "sonner";
import { Button, buttonVariants } from "@/components/ui/button";
import { EmptyState, ErrorState, PageSkeleton } from "@/components/shared/feedback";
import { ProgressBar } from "@/components/shared/progress";
import { SpeakButton, WordDetails } from "@/components/vocabulary/word-ui";
import { errorMessage } from "@/lib/api/client";
import { TOPIC_LABEL, speak, vocabApi, type ReviewCard, type VocabRating } from "@/lib/api/vocabulary";
import { cn } from "@/lib/utils";

const RATINGS: { r: VocabRating; label: string; key: string; cls: string }[] = [
  { r: "Again", label: "Quên", key: "1", cls: "border-destructive/40 text-destructive hover:bg-destructive/5" },
  { r: "Hard", label: "Khó", key: "2", cls: "border-warning/50 text-[oklch(0.5_0.12_70)] hover:bg-warning/10" },
  { r: "Good", label: "Nhớ", key: "3", cls: "border-success/40 text-success hover:bg-success/5" },
  { r: "Easy", label: "Dễ", key: "4", cls: "border-info/40 text-info hover:bg-info/5" },
];

export default function ReviewPage() {
  const qc = useQueryClient();
  const queue = useQuery({ queryKey: ["vocab", "queue"], queryFn: () => vocabApi.queue({ limit: 20 }), staleTime: Infinity, refetchOnMount: "always" });
  const [cards, setCards] = useState<ReviewCard[] | null>(null);
  const [index, setIndex] = useState(0);
  const [revealed, setRevealed] = useState(false);
  const [stats, setStats] = useState<Record<VocabRating, number>>({ Again: 0, Hard: 0, Good: 0, Easy: 0 });
  const shownAt = useRef(0);

  const list = cards ?? queue.data ?? null;
  const card = list?.[index];

  useEffect(() => { shownAt.current = Date.now(); }, [index, list]);

  const review = useMutation({
    mutationFn: (rating: VocabRating) => vocabApi.review({ itemId: card!.word.id, rating, elapsedSeconds: Math.min(120, Math.round((Date.now() - shownAt.current) / 1000)) }),
    onSuccess: (updated, rating) => {
      setStats((s) => ({ ...s, [rating]: s[rating] + 1 }));
      const base = list!;
      // "Again" puts the card back at the end of this session.
      setCards(rating === "Again" ? [...base, { ...updated, isNew: false }] : base);
      setIndex((i) => i + 1);
      setRevealed(false);
    },
    onError: (e) => toast.error(errorMessage(e)),
  });

  // Keyboard: Space = reveal, 1–4 = rate.
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (!card || review.isPending || (e.target as HTMLElement)?.tagName === "INPUT") return;
      if (!revealed && (e.key === " " || e.key === "Enter")) { e.preventDefault(); setRevealed(true); }
      else if (revealed) { const r = RATINGS.find((x) => x.key === e.key); if (r) review.mutate(r.r); }
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [card, revealed, review]);

  if (queue.isPending) return <PageSkeleton />;
  if (queue.isError) return <ErrorState error={queue.error} onRetry={() => queue.refetch()} />;
  if (!list || list.length === 0)
    return <EmptyState icon={CheckCircle2} title="Không có từ nào cần ôn lúc này" description="Bạn đã đạt mục tiêu từ mới hôm nay và ôn hết từ đến hạn. Quay lại sau nhé!" action={<Link href="/vocabulary/quiz" className={buttonVariants({ variant: "outline" })}>Làm quiz củng cố</Link>} />;

  if (index >= list.length) {
    const total = Object.values(stats).reduce((a, b) => a + b, 0);
    return (
      <div className="mx-auto max-w-lg rounded-3xl border border-border/70 bg-card p-8 text-center shadow-card">
        <PartyPopper className="mx-auto mb-3 size-12 text-vocabulary" />
        <h2 className="text-xl font-bold">Hoàn thành phiên ôn tập!</h2>
        <p className="mt-1 text-muted-foreground">Bạn đã đánh giá {total} lượt thẻ.</p>
        <div className="mt-5 grid grid-cols-4 gap-2">
          {RATINGS.map((r) => <div key={r.r} className="rounded-xl bg-muted/60 p-2"><p className="text-lg font-bold tabular">{stats[r.r]}</p><p className="text-xs text-muted-foreground">{r.label}</p></div>)}
        </div>
        <div className="mt-6 flex flex-col gap-2 sm:flex-row sm:justify-center">
          <Button variant="outline" onClick={() => { setCards(null); setIndex(0); setStats({ Again: 0, Hard: 0, Good: 0, Easy: 0 }); qc.invalidateQueries({ queryKey: ["vocab"] }); }}><RotateCcw /> Phiên mới</Button>
          <Link href="/vocabulary" className={buttonVariants()}>Về tổng quan</Link>
        </div>
      </div>
    );
  }

  const w = card!.word;
  return (
    <div className="mx-auto max-w-2xl space-y-4">
      <div className="flex items-center gap-3">
        <ProgressBar value={(index / list.length) * 100} barClassName="bg-vocabulary" className="flex-1" label="Tiến độ phiên ôn" />
        <span className="text-sm text-muted-foreground tabular">{index + 1}/{list.length}</span>
      </div>

      <div className="min-h-80 rounded-3xl border border-border/70 bg-card p-6 shadow-card sm:p-8">
        <div className="flex items-center justify-between text-xs text-muted-foreground">
          <span>{card!.isNew ? <b className="text-vocabulary">Từ mới</b> : "Ôn tập"} · {w.level} · {TOPIC_LABEL[w.topic] ?? w.topic}</span>
          <i>{w.partOfSpeech}</i>
        </div>
        <div className="mt-8 text-center">
          <p className="text-3xl font-bold sm:text-4xl">{w.word}</p>
          <p className="mt-1 flex items-center justify-center gap-1 text-muted-foreground">{w.phonetic} <SpeakButton text={w.word} /></p>
        </div>
        {revealed ? (
          <div className="mt-6 animate-fade-up border-t border-border pt-5">
            <p className="mb-3 text-center text-xl font-semibold text-vocabulary">{w.meaningVi}</p>
            <WordDetails word={w} />
          </div>
        ) : (
          <div className="mt-10 flex justify-center">
            <Button size="lg" onClick={() => { setRevealed(true); speak(w.word); }}><Eye /> Hiện nghĩa <kbd className="ml-1 hidden rounded bg-white/20 px-1.5 text-xs sm:inline">Space</kbd></Button>
          </div>
        )}
      </div>

      {revealed && (
        <div className="sticky bottom-20 z-10 md:bottom-4">
          <div className="rounded-2xl bg-background/90 p-1.5 shadow-raised backdrop-blur">
          <p className="mb-1.5 text-center text-xs text-muted-foreground">Bạn nhớ từ này thế nào?</p>
          <div className="grid grid-cols-4 gap-2">
            {RATINGS.map((r) => (
              <button key={r.r} disabled={review.isPending} onClick={() => review.mutate(r.r)}
                className={cn("flex min-h-16 flex-col items-center justify-center rounded-xl border-2 bg-card px-1 transition-colors disabled:opacity-50", r.cls)}>
                <span className="text-sm font-bold">{r.label}</span>
                <span className="text-[11px] opacity-80">{card!.intervals[r.r]}</span>
                <kbd className="hidden text-[10px] opacity-60 sm:block">{r.key}</kbd>
              </button>
            ))}
          </div>
          </div>
        </div>
      )}
    </div>
  );
}
