"use client";

import Link from "next/link";
import { Suspense, useEffect, useState } from "react";
import { useSearchParams } from "next/navigation";
import { useQuery } from "@tanstack/react-query";
import { BookmarkPlus, Check, ChevronLeft, ChevronRight, Heart, Layers, RefreshCw, Shuffle } from "lucide-react";
import { Button, buttonVariants } from "@/components/ui/button";
import { EmptyState, ErrorState, PageSkeleton } from "@/components/shared/feedback";
import { ProgressBar } from "@/components/shared/progress";
import { SpeakButton, StatusPill, WordDetails, useWordActions } from "@/components/vocabulary/word-ui";
import { TOPIC_LABEL, vocabApi, type Word } from "@/lib/api/vocabulary";
import { cn } from "@/lib/utils";

export default function FlashcardsPage() {
  return <Suspense fallback={<PageSkeleton />}><Flashcards /></Suspense>;
}

function Flashcards() {
  const params = useSearchParams();
  const filter = { category: params.get("category") ?? undefined, topic: params.get("topic") ?? undefined, status: params.get("status") ?? undefined, pageSize: 60 };
  const q = useQuery({ queryKey: ["vocab", "flashcards", filter], queryFn: () => vocabApi.words(filter) });
  const [order, setOrder] = useState<string[] | null>(null);
  const [i, setI] = useState(0);
  const [flipped, setFlipped] = useState(false);
  const [overrides, setOverrides] = useState<Record<string, Word>>({});
  const { learn, favorite } = useWordActions();

  const items = q.data?.items ?? [];
  const deck = order ? order.map((id) => items.find((w) => w.id === id)).filter((w): w is Word => !!w) : items;
  const base = deck[i];
  const card = base ? overrides[base.id] ?? base : undefined;

  const go = (d: number) => { setFlipped(false); setI((x) => Math.min(Math.max(0, x + d), deck.length - 1)); };

  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (e.key === "ArrowRight") go(1);
      else if (e.key === "ArrowLeft") go(-1);
      else if (e.key === " ") { e.preventDefault(); setFlipped((f) => !f); }
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  });

  if (q.isPending) return <PageSkeleton />;
  if (q.isError) return <ErrorState error={q.error} onRetry={() => q.refetch()} />;
  if (deck.length === 0 || !card)
    return <EmptyState icon={Layers} title="Không có thẻ nào" description="Bộ lọc hiện tại chưa có từ. Hãy chọn trình độ hoặc chủ đề khác ở trang Tổng quan." action={<Link href="/vocabulary" className={buttonVariants({ variant: "outline" })}>Chọn bộ từ</Link>} />;

  const learned = !!card.state?.firstLearnedAt;
  const fav = card.state?.isFavorite ?? false;
  const update = (w: Word) => setOverrides((o) => ({ ...o, [w.id]: w }));

  return (
    <div className="mx-auto max-w-2xl space-y-4">
      <div className="flex flex-wrap items-center gap-3">
        <p className="text-sm text-muted-foreground">
          {[filter.category, filter.topic && TOPIC_LABEL[filter.topic], filter.status].filter(Boolean).join(" · ") || "Tất cả từ"}
        </p>
        <ProgressBar value={((i + 1) / deck.length) * 100} className="min-w-24 flex-1" barClassName="bg-vocabulary" label="Vị trí trong bộ thẻ" />
        <span className="text-sm tabular">{i + 1}/{deck.length}</span>
        <Button variant="ghost" size="sm" onClick={() => { setOrder([...items].sort(() => Math.random() - 0.5).map((w) => w.id)); setI(0); setFlipped(false); }}><Shuffle /> Trộn</Button>
      </div>

      <div className="[perspective:1400px]">
        <div role="button" tabIndex={0} onClick={() => setFlipped((f) => !f)} aria-label={flipped ? "Xem mặt trước" : "Lật thẻ xem nghĩa"}
          onKeyDown={(e) => { if (e.key === "Enter") setFlipped((f) => !f); }}
          className={cn("relative block min-h-[22rem] w-full cursor-pointer text-left transition-transform duration-500 outline-none [transform-style:preserve-3d] focus-visible:ring-2 focus-visible:ring-ring rounded-3xl", flipped && "[transform:rotateY(180deg)]")}>
          {/* front */}
          <div className="absolute inset-0 flex flex-col items-center justify-center rounded-3xl border border-border/70 bg-card p-6 shadow-card [backface-visibility:hidden]">
            <div className="absolute top-4 left-4"><StatusPill word={card} /></div>
            <span className="absolute top-4 right-4 text-xs text-muted-foreground">{card.level} · {TOPIC_LABEL[card.topic] ?? card.topic}</span>
            <p className="text-4xl font-bold">{card.word}</p>
            <p className="mt-2 text-muted-foreground">{card.phonetic} · <i>{card.partOfSpeech}</i></p>
            <p className="mt-8 flex items-center gap-1.5 text-xs text-muted-foreground"><RefreshCw className="size-3.5" /> Chạm để lật thẻ</p>
          </div>
          {/* back */}
          <div className="absolute inset-0 overflow-y-auto rounded-3xl border border-vocabulary/30 bg-card p-6 shadow-card [backface-visibility:hidden] [transform:rotateY(180deg)]">
            <p className="text-sm text-muted-foreground">{card.word} · <i>{card.partOfSpeech}</i></p>
            <p className="mb-4 text-2xl font-bold text-vocabulary">{card.meaningVi}</p>
            <WordDetails word={card} />
          </div>
        </div>
      </div>

      <div className="flex items-center justify-between gap-2">
        <Button variant="outline" size="icon-lg" onClick={() => go(-1)} disabled={i === 0} aria-label="Thẻ trước"><ChevronLeft /></Button>
        <div className="flex flex-wrap justify-center gap-2">
          <SpeakButton text={card.word} size="icon-lg" className="border border-border" />
          <Button variant="outline" size="lg" onClick={() => favorite.mutate({ id: card.id, on: !fav }, { onSuccess: update })} disabled={favorite.isPending} aria-pressed={fav} aria-label={fav ? "Bỏ yêu thích" : "Yêu thích"}>
            <Heart className={cn(fav && "fill-vocabulary text-vocabulary")} /><span className="hidden sm:inline">{fav ? "Đã thích" : "Yêu thích"}</span>
          </Button>
          <Button size="lg" onClick={() => learn.mutate(card.id, { onSuccess: update })} disabled={learned || learn.isPending} aria-label={learned ? "Đã học" : "Đánh dấu đã học"}>
            {learned ? <Check /> : <BookmarkPlus />}<span className="hidden sm:inline">{learned ? "Đã học" : "Đánh dấu đã học"}</span>
          </Button>
        </div>
        <Button variant="outline" size="icon-lg" onClick={() => go(1)} disabled={i >= deck.length - 1} aria-label="Thẻ sau"><ChevronRight /></Button>
      </div>
      <p className="text-center text-xs text-muted-foreground">“Đánh dấu đã học” đưa từ vào lịch ôn tập ngắt quãng – ghi nhớ thật sự diễn ra ở mục <Link href="/vocabulary/review" className="text-primary hover:underline">Ôn tập</Link>. Phát âm dùng giọng máy của trình duyệt.</p>
    </div>
  );
}
