"use client";

import { CheckCircle2, Lightbulb, XCircle } from "lucide-react";
import { Input } from "@/components/ui/input";
import { Markdown } from "@/components/shared/markdown";
import { SpeechPlayer } from "@/components/shared/speech-player";
import type { LessonBlock, QuizItemResult } from "@/lib/api/learning";
import { cn } from "@/lib/utils";

type Json = Record<string, unknown>;
const parse = (s: string): Json => { try { return JSON.parse(s); } catch { return {}; } };

export interface QuizItem { id: string; type: "choice" | "text"; prompt: string; options?: string[] }

export function quizItems(block: LessonBlock): QuizItem[] {
  return ((parse(block.bodyJson).items as QuizItem[]) ?? []);
}

/** Renders non-quiz lesson content blocks. */
export function ContentBlock({ block }: { block: LessonBlock }) {
  const body = parse(block.bodyJson);
  switch (block.kind) {
    case "Text":
      return <Markdown>{String(body.markdown ?? "")}</Markdown>;
    case "Tip":
      return (
        <div className="flex gap-3 rounded-2xl border border-warning/30 bg-warning/10 p-4">
          <Lightbulb className="mt-0.5 size-5 shrink-0 text-[oklch(0.6_0.14_70)]" />
          <Markdown className="[&_p]:my-0">{String(body.markdown ?? "")}</Markdown>
        </div>
      );
    case "Example": {
      const items = (body.items as { en: string; vi: string; note?: string }[]) ?? [];
      return (
        <div className="space-y-2">
          {body.title ? <p className="text-sm font-semibold">{String(body.title)}</p> : null}
          {items.map((it, i) => (
            <div key={i} className="rounded-xl border border-border/60 bg-card p-3.5">
              <p className="font-medium">{it.en}</p>
              <p className="text-sm text-muted-foreground">{it.vi}</p>
              {it.note && <p className="mt-1 text-xs text-primary">💡 {it.note}</p>}
            </div>
          ))}
        </div>
      );
    }
    case "Vocabulary": {
      const items = (body.items as { word: string; phonetic?: string; pos?: string; vi: string; example?: string }[]) ?? [];
      return (
        <div className="grid gap-2 sm:grid-cols-2">
          {items.map((it) => (
            <div key={it.word} className="rounded-xl border border-border/60 bg-card p-3.5">
              <p className="flex flex-wrap items-baseline gap-x-2">
                <span className="font-semibold text-vocabulary">{it.word}</span>
                {it.phonetic && <span className="text-sm text-muted-foreground">{it.phonetic}</span>}
                {it.pos && <span className="text-xs text-muted-foreground italic">{it.pos}</span>}
              </p>
              <p className="text-sm">{it.vi}</p>
              {it.example && <p className="mt-1 text-sm text-muted-foreground italic">“{it.example}”</p>}
            </div>
          ))}
        </div>
      );
    }
    case "Audio":
      return <SpeechPlayer audioUrl={(body.audioUrl as string) ?? null} script={String(body.script ?? "")} title={String(body.title ?? "Bài nghe")} maxPlays={3} />;
    case "Passage":
      return (
        <article className="rounded-2xl border border-reading/20 bg-reading/5 p-5">
          {body.title ? <h3 className="mb-2 font-semibold">{String(body.title)}</h3> : null}
          <Markdown>{String(body.markdown ?? "")}</Markdown>
        </article>
      );
    default:
      return null;
  }
}

export function QuizBlock({
  block,
  answers,
  onAnswer,
  results,
}: {
  block: LessonBlock;
  answers: Record<string, string | null>;
  onAnswer: (key: string, v: string | null) => void;
  results: Record<string, QuizItemResult> | null;
}) {
  const body = parse(block.bodyJson);
  const items = quizItems(block);
  return (
    <div className="space-y-4">
      <p className="font-semibold">{String(body.title ?? "Luyện tập")}</p>
      {items.map((it, i) => {
        const key = `${block.id}:${it.id}`;
        const r = results?.[key];
        const value = answers[key] ?? null;
        return (
          <div key={key} className={cn("rounded-2xl border bg-card p-4 transition-colors", r ? (r.correct ? "border-success/40" : "border-destructive/40") : "border-border/70")}>
            <p className="mb-3 flex gap-2 text-[15px]"><span className="font-semibold tabular text-muted-foreground">{i + 1}.</span><span className="whitespace-pre-line">{it.prompt}</span></p>
            {it.type === "choice" ? (
              <div className="grid gap-2 sm:grid-cols-2" role="radiogroup">
                {(it.options ?? []).map((o) => {
                  const selected = value === o;
                  const isAnswer = r?.answers.includes(o);
                  return (
                    <button key={o} type="button" role="radio" aria-checked={selected} disabled={!!r}
                      onClick={() => onAnswer(key, selected ? null : o)}
                      className={cn("min-h-11 rounded-xl border px-3.5 py-2 text-left text-sm transition-colors",
                        r ? (isAnswer ? "border-success bg-success/10 font-medium" : selected ? "border-destructive bg-destructive/10" : "border-border opacity-70")
                          : selected ? "border-primary bg-primary-soft font-medium" : "border-border hover:border-primary/40")}>
                      {o}
                    </button>
                  );
                })}
              </div>
            ) : (
              <Input value={value ?? ""} disabled={!!r} onChange={(e) => onAnswer(key, e.target.value || null)} placeholder="Nhập câu trả lời" className="max-w-md" autoComplete="off" />
            )}
            {r && (
              <div className={cn("mt-3 flex gap-2 rounded-xl p-3 text-sm", r.correct ? "bg-success/10" : "bg-destructive/5")}>
                {r.correct ? <CheckCircle2 className="mt-0.5 size-4 shrink-0 text-success" /> : <XCircle className="mt-0.5 size-4 shrink-0 text-destructive" />}
                <div>
                  {!r.correct && <p className="font-medium">Đáp án: {r.answers.join(" / ")}</p>}
                  <p className="text-muted-foreground">{r.explanation}</p>
                </div>
              </div>
            )}
          </div>
        );
      })}
    </div>
  );
}
