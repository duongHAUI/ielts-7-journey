"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { useState } from "react";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { BookmarkPlus, Check, Heart, Loader2, Plus, Trash2, Volume2 } from "lucide-react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { Input } from "@/components/ui/input";
import { Field } from "@/components/shared/form";
import { errorMessage } from "@/lib/api/client";
import { STATUS_LABEL, TOPIC_LABEL, speak, vocabApi, type Word } from "@/lib/api/vocabulary";
import { cn } from "@/lib/utils";

export const VOCAB_TABS = [
  { href: "/vocabulary", label: "Tổng quan" },
  { href: "/vocabulary/review", label: "Ôn tập" },
  { href: "/vocabulary/flashcards", label: "Flashcards" },
  { href: "/vocabulary/quiz", label: "Quiz" },
  { href: "/vocabulary/progress", label: "Tiến độ" },
];

export function VocabTabs() {
  const pathname = usePathname();
  return (
    <nav aria-label="Từ vựng" className="no-scrollbar -mx-4 mb-6 flex gap-1 overflow-x-auto border-b border-border px-4 sm:mx-0 sm:px-0">
      {VOCAB_TABS.map((t) => {
        const active = t.href === "/vocabulary" ? pathname === t.href : pathname.startsWith(t.href);
        return (
          <Link key={t.href} href={t.href} aria-current={active ? "page" : undefined}
            className={cn("relative shrink-0 px-3.5 py-2.5 text-sm font-medium transition-colors",
              active ? "text-primary after:absolute after:inset-x-2 after:-bottom-px after:h-0.5 after:rounded-full after:bg-primary" : "text-muted-foreground hover:text-foreground")}>
            {t.label}
          </Link>
        );
      })}
    </nav>
  );
}

export function SpeakButton({ text, className, size = "icon-sm" }: { text: string; className?: string; size?: "icon-sm" | "icon" | "icon-lg" }) {
  return (
    <Button type="button" variant="ghost" size={size} className={cn("text-primary", className)}
      aria-label={`Phát âm ${text}`} title="Phát âm (giọng máy của trình duyệt)"
      onClick={(e) => { e.stopPropagation(); if (!speak(text)) toast.error("Trình duyệt không hỗ trợ phát âm."); }}>
      <Volume2 />
    </Button>
  );
}

export function StatusPill({ word }: { word: Word }) {
  if (!word.state?.firstLearnedAt) return <span className="rounded-full bg-muted px-2 py-0.5 text-[11px] font-medium text-muted-foreground">Mới</span>;
  const s = word.state.status;
  const cls = s === "Mastered" ? "bg-success/15 text-success" : s === "Reviewing" ? "bg-info/10 text-info" : "bg-primary-soft text-primary";
  return <span className={cn("rounded-full px-2 py-0.5 text-[11px] font-semibold", cls)}>{STATUS_LABEL[s]}</span>;
}

/** Shared mutations that keep every vocabulary view in sync. */
export function useWordActions() {
  const qc = useQueryClient();
  const refresh = () => qc.invalidateQueries({ predicate: (q) => String(q.queryKey[0]).startsWith("vocab") || q.queryKey[0] === "dashboard" });
  const learn = useMutation({ mutationFn: vocabApi.learn, onSuccess: () => { refresh(); toast.success("Đã thêm vào lịch ôn tập"); }, onError: (e) => toast.error(errorMessage(e)) });
  const favorite = useMutation({ mutationFn: ({ id, on }: { id: string; on: boolean }) => vocabApi.favorite(id, on), onSuccess: refresh, onError: (e) => toast.error(errorMessage(e)) });
  const remove = useMutation({ mutationFn: vocabApi.deletePersonal, onSuccess: () => { refresh(); toast.success("Đã xóa từ"); }, onError: (e) => toast.error(errorMessage(e)) });
  return { learn, favorite, remove, refresh };
}

export function WordCard({ word, onOpen }: { word: Word; onOpen: () => void }) {
  return (
    <button onClick={onOpen} className="flex h-full flex-col items-start gap-1.5 rounded-2xl border border-border/70 bg-card p-4 text-left shadow-card transition-colors hover:border-primary/40">
      <div className="flex w-full items-start justify-between gap-2">
        <div className="min-w-0">
          <p className="truncate font-semibold">{word.word}</p>
          <p className="text-xs text-muted-foreground">{word.phonetic} · <i>{word.partOfSpeech}</i></p>
        </div>
        <div className="flex shrink-0 items-center gap-1">
          {word.state?.isFavorite && <Heart className="size-4 fill-vocabulary text-vocabulary" />}
          <StatusPill word={word} />
        </div>
      </div>
      <p className="line-clamp-2 text-sm">{word.meaningVi}</p>
      <p className="mt-auto pt-1 text-[11px] text-muted-foreground">{word.level} · {TOPIC_LABEL[word.topic] ?? word.topic}{word.isAcademic && " · Academic"}</p>
    </button>
  );
}

export function WordDetails({ word }: { word: Word }) {
  return (
    <div className="space-y-4 text-sm">
      {word.meaningEn && <p className="text-muted-foreground"><span className="font-medium text-foreground">Definition: </span>{word.meaningEn}</p>}
      {word.examples.length > 0 && (
        <div className="space-y-2">
          {word.examples.map((e) => (
            <div key={e.sentence} className="rounded-xl bg-muted/60 p-3">
              <p className="flex items-start gap-1 font-medium">“{e.sentence}” <SpeakButton text={e.sentence} className="-mt-1 size-7" /></p>
              {e.translationVi && <p className="text-muted-foreground">{e.translationVi}</p>}
            </div>
          ))}
        </div>
      )}
      <div className="grid gap-3 sm:grid-cols-3">
        <Chips title="Đồng nghĩa" items={word.synonyms} />
        <Chips title="Trái nghĩa" items={word.antonyms} />
        <Chips title="Collocations" items={word.collocations} />
      </div>
    </div>
  );
}

function Chips({ title, items }: { title: string; items: string[] }) {
  return (
    <div>
      <p className="mb-1.5 text-xs font-semibold tracking-wide text-muted-foreground uppercase">{title}</p>
      {items.length === 0 ? <p className="text-xs text-muted-foreground">—</p> : (
        <div className="flex flex-wrap gap-1.5">{items.map((i) => <span key={i} className="rounded-lg bg-primary-soft px-2 py-1 text-xs text-secondary-foreground">{i}</span>)}</div>
      )}
    </div>
  );
}

export function WordDialog({ word, onOpenChange }: { word: Word | null; onOpenChange: (o: boolean) => void }) {
  const { learn, favorite, remove } = useWordActions();
  const [current, setCurrent] = useState<Word | null>(null);
  const w = current && current.id === word?.id ? current : word;
  if (!w) return null;
  const fav = w.state?.isFavorite ?? false;
  const learned = !!w.state?.firstLearnedAt;
  return (
    <Dialog open={!!word} onOpenChange={onOpenChange}>
      <DialogContent className="max-h-[90dvh] overflow-y-auto sm:max-w-xl">
        <DialogHeader>
          <DialogTitle className="flex flex-wrap items-center gap-2 text-2xl">
            {w.word} <SpeakButton text={w.word} size="icon" /> <StatusPill word={w} />
          </DialogTitle>
          <DialogDescription>{w.phonetic} · <i>{w.partOfSpeech}</i> · {w.level} · {TOPIC_LABEL[w.topic] ?? w.topic}</DialogDescription>
        </DialogHeader>
        <p className="text-lg font-semibold text-vocabulary">{w.meaningVi}</p>
        <WordDetails word={w} />
        {w.state && learned && (
          <p className="text-xs text-muted-foreground">
            Ôn lại: {new Date(w.state.dueAt).toLocaleString("vi-VN", { dateStyle: "medium", timeStyle: "short" })} · Đúng {w.state.correctCount} · Sai {w.state.wrongCount}
          </p>
        )}
        <DialogFooter className="gap-2 sm:justify-between">
          {w.isPersonal ? (
            <Button variant="destructive" onClick={() => remove.mutate(w.id, { onSuccess: () => onOpenChange(false) })} disabled={remove.isPending}><Trash2 /> Xóa từ</Button>
          ) : <span />}
          <div className="flex gap-2">
            <Button variant="outline" onClick={() => favorite.mutate({ id: w.id, on: !fav }, { onSuccess: setCurrent })} disabled={favorite.isPending}>
              <Heart className={cn(fav && "fill-vocabulary text-vocabulary")} /> {fav ? "Bỏ yêu thích" : "Yêu thích"}
            </Button>
            <Button onClick={() => learn.mutate(w.id, { onSuccess: setCurrent })} disabled={learned || learn.isPending}>
              {learn.isPending ? <Loader2 className="animate-spin" /> : learned ? <Check /> : <BookmarkPlus />} {learned ? "Đã trong lịch ôn" : "Học từ này"}
            </Button>
          </div>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}

export function AddWordDialog({ initialWord = "", trigger }: { initialWord?: string; trigger?: (open: () => void) => React.ReactNode }) {
  const [open, setOpen] = useState(false);
  const [form, setForm] = useState({ word: initialWord, partOfSpeech: "", meaningVi: "", example: "" });
  const [errors, setErrors] = useState<Record<string, string>>({});
  const { refresh } = useWordActions();
  const add = useMutation({
    mutationFn: () => vocabApi.addPersonal({ ...form, example: form.example || undefined }),
    onSuccess: () => { refresh(); toast.success("Đã lưu vào sổ từ và lịch ôn tập"); setOpen(false); setForm({ word: "", partOfSpeech: "", meaningVi: "", example: "" }); },
    onError: (e) => toast.error(errorMessage(e)),
  });
  const set = (k: keyof typeof form) => (e: React.ChangeEvent<HTMLInputElement>) => setForm((f) => ({ ...f, [k]: e.target.value }));
  return (
    <>
      {trigger ? trigger(() => { setForm((f) => ({ ...f, word: initialWord || f.word })); setOpen(true); }) : <Button variant="outline" onClick={() => setOpen(true)}><Plus /> Thêm từ</Button>}
      <Dialog open={open} onOpenChange={setOpen}>
        <DialogContent>
          <DialogHeader>
            <DialogTitle>Thêm từ vào sổ tay</DialogTitle>
            <DialogDescription>Từ bạn tự thêm sẽ được đưa vào lịch ôn tập ngắt quãng.</DialogDescription>
          </DialogHeader>
          <form className="space-y-3" onSubmit={(e) => {
            e.preventDefault();
            const errs: Record<string, string> = {};
            if (!form.word.trim()) errs.word = "Nhập từ tiếng Anh.";
            if (!form.meaningVi.trim()) errs.meaningVi = "Nhập nghĩa tiếng Việt.";
            setErrors(errs);
            if (!Object.keys(errs).length) add.mutate();
          }}>
            <Field label="Từ tiếng Anh" error={errors.word}><Input value={form.word} onChange={set("word")} maxLength={80} autoCapitalize="off" /></Field>
            <Field label="Loại từ (không bắt buộc)"><Input value={form.partOfSpeech} onChange={set("partOfSpeech")} placeholder="noun, verb, adjective…" maxLength={20} /></Field>
            <Field label="Nghĩa tiếng Việt" error={errors.meaningVi}><Input value={form.meaningVi} onChange={set("meaningVi")} maxLength={200} /></Field>
            <Field label="Câu ví dụ (không bắt buộc)"><Input value={form.example} onChange={set("example")} maxLength={300} /></Field>
            <DialogFooter><Button type="submit" disabled={add.isPending}>{add.isPending && <Loader2 className="animate-spin" />} Lưu từ</Button></DialogFooter>
          </form>
        </DialogContent>
      </Dialog>
    </>
  );
}
