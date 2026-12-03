"use client";

import { useEffect, useRef, useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { Bot, GitCompare, Loader2, Send, X } from "lucide-react";
import { toast } from "sonner";
import { Bar, BarChart, CartesianGrid, Legend, Line, LineChart, ResponsiveContainer, Tooltip, XAxis, YAxis } from "recharts";
import { Button } from "@/components/ui/button";
import { Textarea } from "@/components/ui/textarea";
import { SERIES } from "@/components/shared/charts";
import { errorMessage } from "@/lib/api/client";
import { diffWords, writingApi, type Revision, type Submission } from "@/lib/api/writing";
import { formatBand } from "@/lib/skills";
import { cn } from "@/lib/utils";

// ---------------- Task 1 visual ----------------
interface Visual { type: "line" | "bar"; title: string; unit?: string; categories: string[]; series: { name: string; values: number[] }[] }

export function Task1Visual({ json }: { json: string }) {
  let v: Visual;
  try { v = JSON.parse(json); } catch { return null; }
  const data = v.categories.map((c, i) => ({ c, ...Object.fromEntries(v.series.map((s) => [s.name, s.values[i]])) }));
  return (
    <figure className="rounded-xl border border-border/60 bg-card p-3" aria-label={v.title}>
      <figcaption className="mb-2 text-center text-sm font-semibold">{v.title}</figcaption>
      <div className="h-56">
        <ResponsiveContainer width="100%" height="100%">
          {v.type === "line" ? (
            <LineChart data={data} margin={{ top: 4, right: 8, left: -16, bottom: 0 }}>
              <CartesianGrid vertical={false} stroke="var(--border)" /><XAxis dataKey="c" fontSize={11} tickLine={false} /><YAxis fontSize={11} tickLine={false} axisLine={false} unit={v.unit} />
              <Tooltip /><Legend wrapperStyle={{ fontSize: 12 }} />
              {v.series.map((s, i) => <Line key={s.name} dataKey={s.name} stroke={SERIES[i % SERIES.length]} strokeWidth={2} dot={{ r: 4 }} />)}
            </LineChart>
          ) : (
            <BarChart data={data} margin={{ top: 4, right: 8, left: -16, bottom: 0 }} barGap={2}>
              <CartesianGrid vertical={false} stroke="var(--border)" /><XAxis dataKey="c" fontSize={11} tickLine={false} /><YAxis fontSize={11} tickLine={false} axisLine={false} unit={v.unit} />
              <Tooltip /><Legend wrapperStyle={{ fontSize: 12 }} />
              {v.series.map((s, i) => <Bar key={s.name} dataKey={s.name} fill={SERIES[i % SERIES.length]} radius={[4, 4, 0, 0]} maxBarSize={22} />)}
            </BarChart>
          )}
        </ResponsiveContainer>
      </div>
      <details className="mt-1 text-xs text-muted-foreground"><summary className="cursor-pointer">Xem số liệu dạng bảng</summary>
        <table className="mt-1 w-full text-left tabular"><thead><tr><th></th>{v.categories.map((c) => <th key={c}>{c}</th>)}</tr></thead>
          <tbody>{v.series.map((s) => <tr key={s.name}><td className="font-medium">{s.name}</td>{s.values.map((x, i) => <td key={i}>{x}{v.unit}</td>)}</tr>)}</tbody></table>
      </details>
    </figure>
  );
}

// ---------------- Versions & compare ----------------
const SOURCE_VI: Record<string, string> = { Autosave: "Tự động lưu", Manual: "Lưu thủ công", Submit: "Nộp chấm", SentenceRevision: "Sửa câu" };

export function VersionsPanel({ s }: { s: Submission }) {
  const [a, setA] = useState<string | null>(null);
  const [b, setB] = useState<string | null>(null);
  const ra = useQuery({ queryKey: ["writing", "rev", a], queryFn: () => writingApi.revision(s.id, a!), enabled: !!a, staleTime: Infinity });
  const rb = useQuery({ queryKey: ["writing", "rev", b], queryFn: () => writingApi.revision(s.id, b!), enabled: !!b, staleTime: Infinity });
  const bandOf = (r: Revision) => s.evaluationHistory.find((e) => e.revisionVersion === r.versionNumber);

  if (s.revisions.length === 0) return <p className="text-sm text-muted-foreground">Chưa có phiên bản nào. Phiên bản được tạo khi bạn lưu thủ công, nộp chấm, sửa câu, hoặc tự động mỗi vài phút khi đang viết.</p>;
  return (
    <div className="space-y-3">
      <p className="text-xs text-muted-foreground">Chọn hai phiên bản (A và B) để so sánh. Bài gốc không bao giờ bị ghi đè.</p>
      <ul className="max-h-72 space-y-1.5 overflow-y-auto pr-1">
        {s.revisions.map((r) => {
          const ev = bandOf(r);
          return (
            <li key={r.id} className="flex items-center gap-2 rounded-xl border border-border/60 p-2 text-sm">
              <span className="w-9 shrink-0 font-semibold tabular">v{r.versionNumber}</span>
              <span className="min-w-0 flex-1"><span className="block truncate">{r.note ?? SOURCE_VI[r.source]}</span>
                <span className="text-xs text-muted-foreground">{new Date(r.createdAt).toLocaleString("vi-VN", { dateStyle: "short", timeStyle: "short" })} · {r.wordCount} từ{ev && ` · band ${formatBand(ev.overallBand)}${ev.isDemo ? " (demo)" : ""}`}</span></span>
              <button onClick={() => setA(r.id)} className={cn("size-7 rounded-lg border text-xs font-bold", a === r.id ? "border-primary bg-primary text-primary-foreground" : "border-border")} aria-label={`Chọn v${r.versionNumber} làm A`}>A</button>
              <button onClick={() => setB(r.id)} className={cn("size-7 rounded-lg border text-xs font-bold", b === r.id ? "border-primary bg-primary text-primary-foreground" : "border-border")} aria-label={`Chọn v${r.versionNumber} làm B`}>B</button>
            </li>
          );
        })}
      </ul>
      {a && b && (
        ra.data && rb.data ? (
          <div className="rounded-xl border border-border/60 bg-card p-3">
            <p className="mb-2 flex items-center gap-1.5 text-xs font-semibold"><GitCompare className="size-4" /> v{ra.data.versionNumber} → v{rb.data.versionNumber}
              <span className="ml-auto font-normal text-muted-foreground">{rb.data.wordCount - ra.data.wordCount >= 0 ? "+" : ""}{rb.data.wordCount - ra.data.wordCount} từ</span></p>
            <p className="text-sm leading-relaxed whitespace-pre-wrap">
              {diffWords(ra.data.text ?? "", rb.data.text ?? "").map((p, i) => (
                <span key={i} className={p.type === "add" ? "rounded bg-success/15 text-success" : p.type === "del" ? "rounded bg-destructive/10 text-destructive line-through" : ""}>{p.text}</span>
              ))}
            </p>
          </div>
        ) : <p className="flex items-center gap-2 text-sm text-muted-foreground"><Loader2 className="size-4 animate-spin" /> Đang tải…</p>
      )}
    </div>
  );
}

// ---------------- AI tutor ----------------
const SUGGESTIONS = ["Tại sao câu này sai?", "Viết câu này tự nhiên hơn thế nào?", "Làm sao nâng cấp đoạn mở bài?", "Giải thích lỗi lớn nhất của mình bằng tiếng Việt"];

export function TutorPanel({ s, sentence, onClearSentence }: { s: Submission; sentence: string | null; onClearSentence: () => void }) {
  const qc = useQueryClient();
  const history = useQuery({ queryKey: ["writing", "tutor", s.id], queryFn: () => writingApi.tutor(s.id) });
  const [q, setQ] = useState("");
  const endRef = useRef<HTMLDivElement>(null);
  const ask = useMutation({
    mutationFn: (question: string) => writingApi.ask(s.id, { question, sentence: sentence ?? undefined }),
    onSuccess: () => { setQ(""); onClearSentence(); qc.invalidateQueries({ queryKey: ["writing", "tutor", s.id] }); },
    onError: (e) => toast.error(errorMessage(e)),
  });
  useEffect(() => { endRef.current?.scrollIntoView({ block: "end" }); }, [history.data, ask.isPending]);

  return (
    <div className="flex h-full min-h-80 flex-col">
      <div className="mb-3 flex-1 space-y-3 overflow-y-auto pr-1" aria-live="polite">
        {(history.data ?? []).length === 0 && !ask.isPending && (
          <div className="rounded-xl bg-muted/50 p-3 text-sm text-muted-foreground">
            <p className="mb-2 flex items-center gap-1.5 font-medium text-foreground"><Bot className="size-4 text-primary" />Hỏi AI về bài viết của bạn</p>
            AI trả lời dựa trên chính bài viết và kết quả chấm hiện tại.{!s.latestEvaluation && " (Nên nộp chấm trước để câu trả lời cụ thể hơn.)"}
          </div>
        )}
        {(history.data ?? []).map((m) => (
          <div key={m.id} className={cn("max-w-[92%] rounded-2xl px-3.5 py-2.5 text-sm whitespace-pre-wrap", m.role === "user" ? "ml-auto bg-primary text-primary-foreground" : "bg-muted")}>
            {m.sentence && <p className="mb-1 border-l-2 border-current/40 pl-2 text-xs italic opacity-80">“{m.sentence}”</p>}
            {m.content}
            {m.isDemo && <span className="mt-1 block text-[10px] opacity-70">DEMO – chưa cấu hình AI</span>}
          </div>
        ))}
        {ask.isPending && <div className="flex w-fit items-center gap-2 rounded-2xl bg-muted px-3.5 py-2.5 text-sm"><Loader2 className="size-4 animate-spin" /> AI đang trả lời…</div>}
        <div ref={endRef} />
      </div>
      {sentence && (
        <div className="mb-2 flex items-start gap-2 rounded-xl bg-primary-soft px-3 py-2 text-xs">
          <span className="flex-1 italic">Về câu: “{sentence}”</span>
          <button onClick={onClearSentence} aria-label="Bỏ chọn câu"><X className="size-3.5" /></button>
        </div>
      )}
      <div className="no-scrollbar mb-2 flex gap-1.5 overflow-x-auto">
        {SUGGESTIONS.map((x) => <button key={x} onClick={() => setQ(x)} className="h-8 shrink-0 rounded-full border border-border px-3 text-xs hover:border-primary/40">{x}</button>)}
      </div>
      <form className="flex gap-2" onSubmit={(e) => { e.preventDefault(); if (q.trim().length >= 2) ask.mutate(q.trim()); }}>
        <Textarea value={q} onChange={(e) => setQ(e.target.value)} rows={2} maxLength={1000} placeholder="Nhập câu hỏi…" className="min-h-11 flex-1 resize-none"
          onKeyDown={(e) => { if (e.key === "Enter" && !e.shiftKey) { e.preventDefault(); if (q.trim().length >= 2) ask.mutate(q.trim()); } }} />
        <Button type="submit" size="icon-lg" disabled={ask.isPending || q.trim().length < 2} aria-label="Gửi câu hỏi"><Send /></Button>
      </form>
    </div>
  );
}
