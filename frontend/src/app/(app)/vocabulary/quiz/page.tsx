"use client";

import Link from "next/link";
import { useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { ArrowRight, CheckCircle2, Delete, Loader2, Play, RotateCcw, Trophy, Volume2, XCircle } from "lucide-react";
import { toast } from "sonner";
import { Button, buttonVariants } from "@/components/ui/button";
import { FormError } from "@/components/shared/form";
import { ProgressBar } from "@/components/shared/progress";
import { WordCard, WordDialog } from "@/components/vocabulary/word-ui";
import { errorMessage } from "@/lib/api/client";
import { speak, vocabApi, type QuizMode, type QuizQuestion, type QuizResult, type QuizSource, type QuizStart, type Word } from "@/lib/api/vocabulary";
import { cn } from "@/lib/utils";

const MODES: { v: QuizMode; l: string; d: string }[] = [
  { v: "mixed", l: "Tổng hợp", d: "Trộn nhiều dạng" },
  { v: "meaning", l: "Chọn nghĩa đúng", d: "Từ → nghĩa tiếng Việt" },
  { v: "word", l: "Chọn từ đúng", d: "Nghĩa → từ tiếng Anh" },
  { v: "fill-blank", l: "Điền từ vào câu", d: "Hoàn thành câu ví dụ" },
  { v: "listen", l: "Nghe và chọn từ", d: "Luyện nghe từ vựng" },
  { v: "match", l: "Ghép từ với nghĩa", d: "5 cặp mỗi câu" },
  { v: "scramble", l: "Sắp xếp chữ cái", d: "Luyện chính tả" },
  { v: "collocation", l: "Điền collocation", d: "Cụm từ hay đi cùng nhau" },
];
const SOURCES: { v: QuizSource; l: string }[] = [
  { v: "learned", l: "Từ đã học" }, { v: "due", l: "Từ đến hạn ôn" }, { v: "weak", l: "Từ hay sai" }, { v: "favorites", l: "Từ yêu thích" }, { v: "topic", l: "Theo chủ đề" },
];

export default function QuizPage() {
  const [quiz, setQuiz] = useState<QuizStart | null>(null);
  const [result, setResult] = useState<QuizResult | null>(null);
  if (result) return <Results result={result} onRestart={() => { setResult(null); setQuiz(null); }} />;
  if (quiz) return <Runner quiz={quiz} onDone={setResult} onCancel={() => setQuiz(null)} />;
  return <Setup onStart={setQuiz} />;
}

function Setup({ onStart }: { onStart: (q: QuizStart) => void }) {
  const facets = useQuery({ queryKey: ["vocab", "facets"], queryFn: vocabApi.facets });
  const [mode, setMode] = useState<QuizMode>("mixed");
  const [source, setSource] = useState<QuizSource>("learned");
  const [topic, setTopic] = useState<string>("");
  const [count, setCount] = useState(10);
  const start = useMutation({ mutationFn: () => vocabApi.startQuiz({ mode, source, topic: source === "topic" ? topic || undefined : undefined, count }), onSuccess: onStart });

  return (
    <div className="mx-auto max-w-3xl space-y-6">
      <FormError message={start.error ? errorMessage(start.error) : null} />
      <section>
        <h2 className="mb-3 font-semibold">Dạng bài</h2>
        <div className="grid grid-cols-2 gap-2 sm:grid-cols-4">
          {MODES.map((m) => (
            <button key={m.v} onClick={() => setMode(m.v)} aria-pressed={mode === m.v}
              className={cn("rounded-2xl border p-3 text-left transition-colors", mode === m.v ? "border-primary bg-primary-soft ring-1 ring-primary" : "border-border/70 bg-card hover:border-primary/40")}>
              <p className="text-sm font-semibold">{m.l}</p><p className="text-xs text-muted-foreground">{m.d}</p>
            </button>
          ))}
        </div>
      </section>
      <section>
        <h2 className="mb-3 font-semibold">Nguồn từ</h2>
        <div className="flex flex-wrap gap-2">
          {SOURCES.map((s) => (
            <button key={s.v} onClick={() => setSource(s.v)} aria-pressed={source === s.v}
              className={cn("h-10 rounded-xl border px-4 text-sm font-medium", source === s.v ? "border-primary bg-primary text-primary-foreground" : "border-border bg-card hover:border-primary/40")}>{s.l}</button>
          ))}
        </div>
        {source === "topic" && facets.data && (
          <div className="mt-3 flex flex-wrap gap-2">
            {facets.data.topics.map((t) => (
              <button key={t.value} onClick={() => setTopic(t.value)} className={cn("h-9 rounded-full border px-3 text-sm", topic === t.value ? "border-primary bg-primary-soft font-semibold text-primary" : "border-border bg-card")}>{t.label}</button>
            ))}
          </div>
        )}
      </section>
      <section>
        <h2 className="mb-3 font-semibold">Số câu</h2>
        <div className="flex gap-2">{[5, 10, 15, 20].map((n) => <button key={n} onClick={() => setCount(n)} className={cn("size-11 rounded-xl border text-sm font-semibold", count === n ? "border-primary bg-primary text-primary-foreground" : "border-border bg-card")}>{n}</button>)}</div>
      </section>
      <Button size="lg" className="w-full sm:w-auto" onClick={() => start.mutate()} disabled={start.isPending || (source === "topic" && !topic)}>
        {start.isPending ? <Loader2 className="animate-spin" /> : <Play />} Bắt đầu quiz
      </Button>
    </div>
  );
}

function Runner({ quiz, onDone, onCancel }: { quiz: QuizStart; onDone: (r: QuizResult) => void; onCancel: () => void }) {
  const qc = useQueryClient();
  const [i, setI] = useState(0);
  const [answers, setAnswers] = useState<Record<string, string | null>>({});
  const [startedAt] = useState(() => Date.now());
  const submit = useMutation({
    mutationFn: () => vocabApi.submitQuiz(quiz.attemptId, { answers, elapsedSeconds: Math.round((Date.now() - startedAt) / 1000) }),
    onSuccess: (r) => { qc.invalidateQueries({ predicate: (x) => String(x.queryKey[0]).startsWith("vocab") || x.queryKey[0] === "dashboard" }); onDone(r); },
    onError: (e) => toast.error(errorMessage(e)),
  });
  const q = quiz.questions[i];
  const set = (v: string | null) => setAnswers((a) => ({ ...a, [q.id]: v }));
  const last = i === quiz.questions.length - 1;
  const answered = !!(answers[q.id] ?? "").trim();

  return (
    <div className="mx-auto max-w-2xl space-y-4">
      <div className="flex items-center gap-3">
        <ProgressBar value={((i + 1) / quiz.questions.length) * 100} className="flex-1" barClassName="bg-vocabulary" label="Tiến độ quiz" />
        <span className="text-sm tabular">{i + 1}/{quiz.questions.length}</span>
        <Button variant="ghost" size="sm" onClick={onCancel}>Thoát</Button>
      </div>
      <div className="rounded-3xl border border-border/70 bg-card p-5 shadow-card sm:p-7">
        <p className="mb-5 text-lg font-semibold">{q.prompt}</p>
        <QuestionBody key={q.id} q={q} value={answers[q.id] ?? null} onChange={set} />
      </div>
      <div className="flex justify-between gap-2">
        <Button variant="outline" onClick={() => setI(i - 1)} disabled={i === 0}>Câu trước</Button>
        {last ? (
          <Button onClick={() => submit.mutate()} disabled={submit.isPending}>{submit.isPending && <Loader2 className="animate-spin" />} Nộp bài</Button>
        ) : (
          <Button onClick={() => setI(i + 1)} variant={answered ? "default" : "outline"}>{answered ? "Câu tiếp" : "Bỏ qua"} <ArrowRight data-icon="inline-end" /></Button>
        )}
      </div>
    </div>
  );
}

function QuestionBody({ q, value, onChange }: { q: QuizQuestion; value: string | null; onChange: (v: string | null) => void }) {
  if (q.type === "match") return <Match q={q} value={value} onChange={onChange} />;
  if (q.type === "scramble") return <Scramble q={q} value={value} onChange={onChange} />;
  return (
    <div className="space-y-4">
      {q.type === "listen" && q.audioText && (
        <Button variant="outline" size="lg" onClick={() => speak(q.audioText!, 0.8)}><Volume2 /> Nghe (giọng máy)</Button>
      )}
      <div className="grid gap-2 sm:grid-cols-2" role="radiogroup">
        {q.options.map((o) => (
          <button key={o} role="radio" aria-checked={value === o} onClick={() => onChange(o)}
            className={cn("min-h-12 rounded-xl border px-4 py-2 text-left text-[15px]", value === o ? "border-primary bg-primary-soft font-semibold" : "border-border hover:border-primary/40")}>{o}</button>
        ))}
      </div>
    </div>
  );
}

function Scramble({ q, value, onChange }: { q: QuizQuestion; value: string | null; onChange: (v: string | null) => void }) {
  // Track which letter tiles are used so duplicates work correctly.
  const [used, setUsed] = useState<number[]>([]);
  const word = used.map((idx) => q.letters[idx]).join("");
  const pick = (idx: number) => { const next = [...used, idx]; setUsed(next); onChange(next.map((x) => q.letters[x]).join("")); };
  const back = () => { const next = used.slice(0, -1); setUsed(next); onChange(next.length ? next.map((x) => q.letters[x]).join("") : null); };
  return (
    <div className="space-y-4">
      <div className="flex min-h-14 items-center justify-center rounded-2xl border-2 border-dashed border-border px-3 text-2xl font-bold tracking-widest">{word || value || <span className="text-base font-normal text-muted-foreground">Chọn chữ cái bên dưới</span>}</div>
      <div className="flex flex-wrap justify-center gap-2">
        {q.letters.map((l, idx) => (
          <button key={idx} disabled={used.includes(idx)} onClick={() => pick(idx)} className="size-11 rounded-xl border border-border bg-card text-lg font-semibold uppercase disabled:opacity-30">{l}</button>
        ))}
      </div>
      <div className="flex justify-center gap-2">
        <Button variant="ghost" onClick={back} disabled={!used.length}><Delete /> Xóa</Button>
        <Button variant="ghost" onClick={() => { setUsed([]); onChange(null); }} disabled={!used.length}><RotateCcw /> Làm lại</Button>
      </div>
    </div>
  );
}

function Match({ q, value, onChange }: { q: QuizQuestion; value: string | null; onChange: (v: string | null) => void }) {
  const parse = (s: string | null) => Object.fromEntries((s ?? "").split(",").filter(Boolean).map((p) => p.split(":").map(Number))) as Record<number, number>;
  const map = parse(value);
  const [left, setLeft] = useState<number | null>(null);
  const choose = (r: number) => {
    if (left === null) return;
    const next = { ...map };
    for (const k of Object.keys(next)) if (next[Number(k)] === r) delete next[Number(k)];
    next[left] = r;
    setLeft(null);
    onChange(Object.entries(next).map(([a, b]) => `${a}:${b}`).join(",") || null);
  };
  const used = new Set(Object.values(map));
  return (
    <div className="grid grid-cols-2 gap-3">
      <div className="space-y-2">
        {q.left.map((w, i) => (
          <button key={i} onClick={() => setLeft(i)} className={cn("flex min-h-12 w-full items-center justify-between rounded-xl border px-3 text-left text-sm font-semibold",
            left === i ? "border-primary bg-primary-soft" : map[i] !== undefined ? "border-success/50 bg-success/5" : "border-border")}>
            {w}{map[i] !== undefined && <span className="ml-2 grid size-6 shrink-0 place-items-center rounded-full bg-success text-xs text-white">{map[i] + 1}</span>}
          </button>
        ))}
      </div>
      <div className="space-y-2">
        {q.right.map((m, j) => (
          <button key={j} onClick={() => choose(j)} disabled={left === null}
            className={cn("flex min-h-12 w-full items-center gap-2 rounded-xl border px-3 text-left text-sm", used.has(j) ? "border-success/50 bg-success/5" : "border-border", left !== null && "hover:border-primary")}>
            <span className="grid size-6 shrink-0 place-items-center rounded-full bg-muted text-xs font-bold">{j + 1}</span>{m}
          </button>
        ))}
      </div>
      <p className="col-span-2 text-xs text-muted-foreground">Chọn một từ bên trái, rồi chọn nghĩa tương ứng bên phải.</p>
    </div>
  );
}

function Results({ result, onRestart }: { result: QuizResult; onRestart: () => void }) {
  const [open, setOpen] = useState<Word | null>(null);
  return (
    <div className="mx-auto max-w-3xl space-y-6">
      <div className="rounded-3xl border border-border/70 bg-card p-6 text-center shadow-card">
        <Trophy className={cn("mx-auto mb-2 size-10", result.score >= 70 ? "text-success" : "text-warning")} />
        <p className="text-4xl font-bold tabular">{result.score}%</p>
        <p className="text-muted-foreground">Đúng {result.correct}/{result.total} · Sai {result.total - result.correct}</p>
        <div className="mt-5 flex flex-col justify-center gap-2 sm:flex-row">
          <Button variant="outline" onClick={onRestart}><RotateCcw /> Làm quiz khác</Button>
          {result.wordsToReview.length > 0 && <Link href="/vocabulary/review" className={buttonVariants()}>Ôn các từ sai ngay</Link>}
        </div>
      </div>
      <section className="space-y-2">
        <h2 className="font-semibold">Chi tiết từng câu</h2>
        {result.items.map((it, n) => (
          <div key={it.questionId} className={cn("rounded-2xl border bg-card p-4", it.correct ? "border-success/30" : "border-destructive/30")}>
            <p className="flex gap-2 text-sm font-medium">{it.correct ? <CheckCircle2 className="size-5 shrink-0 text-success" /> : <XCircle className="size-5 shrink-0 text-destructive" />}{n + 1}. {it.prompt}</p>
            {!it.correct && <p className="mt-1 pl-7 text-sm">Bạn trả lời: <b>{it.given || "(bỏ trống)"}</b> · Đáp án: <b className="text-success">{it.answer}</b></p>}
            <p className="mt-1 pl-7 text-sm text-muted-foreground">{it.explanation}</p>
          </div>
        ))}
      </section>
      {result.wordsToReview.length > 0 && (
        <section>
          <h2 className="mb-1 font-semibold">Từ cần ôn tập</h2>
          <p className="mb-3 text-sm text-muted-foreground">Các từ này đã được đưa lại vào lịch ôn tập để bạn gặp lại sớm.</p>
          <div className="grid gap-3 sm:grid-cols-2">{result.wordsToReview.map((w) => <WordCard key={w.id} word={w} onOpen={() => setOpen(w)} />)}</div>
        </section>
      )}
      <WordDialog word={open} onOpenChange={(o) => !o && setOpen(null)} />
    </div>
  );
}
