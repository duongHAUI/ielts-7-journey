"use client";

import Link from "next/link";
import { useState } from "react";
import { useMutation } from "@tanstack/react-query";
import { ArrowRight, CheckCircle2, Loader2, MessageCircleQuestion, PenLine, ThumbsDown, ThumbsUp } from "lucide-react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { DataBadge } from "@/components/shared/page";
import { RingGauge } from "@/components/shared/progress";
import { errorMessage } from "@/lib/api/client";
import { type Correction, type CorrectionKind, type Evaluation } from "@/lib/api/writing";
import { formatBand } from "@/lib/skills";
import { cn } from "@/lib/utils";

const TABS = [
  { k: "overview", l: "Tổng quan" }, { k: "corrections", l: "Sửa từng câu" }, { k: "vocab", l: "Từ vựng" },
  { k: "grammar", l: "Ngữ pháp" }, { k: "structure", l: "Cấu trúc" }, { k: "plan", l: "Kế hoạch" },
] as const;

const KIND: Record<CorrectionKind, { l: string; cls: string }> = {
  Error: { l: "Lỗi", cls: "bg-destructive/10 text-destructive" },
  Unnatural: { l: "Chưa tự nhiên", cls: "bg-warning/15 text-[oklch(0.5_0.12_70)]" },
  Advanced: { l: "Gợi ý nâng cao", cls: "bg-info/10 text-info" },
  Style: { l: "Phong cách", cls: "bg-muted text-muted-foreground" },
};
const SEV: Record<string, string> = { Major: "Nghiêm trọng", Moderate: "Trung bình", Minor: "Nhỏ" };

type J = Record<string, unknown>;
const parse = (s: string): J => { try { return JSON.parse(s) as J; } catch { return {}; } };
const arr = <T,>(v: unknown) => (Array.isArray(v) ? (v as T[]) : []);
const str = (v: unknown) => (typeof v === "string" ? v : "");

export function EvaluationPanel({ ev, onAsk, onRewrite }: { ev: Evaluation; onAsk: (sentence: string) => void; onRewrite: (correctionId: string, text: string) => Promise<void> }) {
  const [tab, setTab] = useState<(typeof TABS)[number]["k"]>("overview");
  const [kind, setKind] = useState<CorrectionKind | "all">("all");
  const vocab = parse(ev.vocabularyJson), grammar = parse(ev.grammarJson), structure = parse(ev.structureJson), plan = parse(ev.planJson);
  const criteria = [
    { l: ev.taskCriterionName, v: ev.taskScore }, { l: "Coherence & Cohesion", v: ev.coherenceCohesion },
    { l: "Lexical Resource", v: ev.lexicalResource }, { l: "Grammatical Range & Accuracy", v: ev.grammar },
  ];
  const corrections = ev.corrections.filter((c) => kind === "all" || c.kind === kind);

  return (
    <div className="space-y-4">
      <div className="no-scrollbar -mx-1 flex gap-1 overflow-x-auto px-1">
        {TABS.map((t) => (
          <button key={t.k} onClick={() => setTab(t.k)} aria-pressed={tab === t.k}
            className={cn("h-9 shrink-0 rounded-full px-3.5 text-sm font-medium transition-colors", tab === t.k ? "bg-primary text-primary-foreground" : "bg-muted text-muted-foreground hover:text-foreground")}>
            {t.l}{t.k === "corrections" && ` (${ev.corrections.length})`}
          </button>
        ))}
      </div>

      {tab === "overview" && (
        <div className="space-y-4">
          <div className="flex flex-wrap items-center gap-2 text-xs text-muted-foreground">
            <span>Phiên bản v{ev.revisionVersion} · {new Date(ev.createdAt).toLocaleString("vi-VN", { dateStyle: "short", timeStyle: "short" })}</span>
            <DataBadge kind={ev.isDemo ? "demo" : "estimate"} />
          </div>
          <div className="flex flex-col items-center gap-4 rounded-2xl bg-muted/40 p-4 sm:flex-row">
            <RingGauge value={ev.overallBand} max={9} size={110} label={formatBand(ev.overallBand)} sublabel="Overall" color="var(--skill-writing)" />
            <div className="grid w-full flex-1 grid-cols-2 gap-2">
              {criteria.map((c) => (
                <div key={c.l} className="rounded-xl bg-card p-2.5 text-center shadow-card">
                  <p className="text-xl font-bold tabular">{formatBand(c.v)}</p>
                  <p className="text-[11px] leading-tight text-muted-foreground">{c.l}</p>
                </div>
              ))}
            </div>
          </div>
          <p className="text-sm leading-relaxed">{ev.summary}</p>
          <ListBlock icon={ThumbsUp} tone="text-success" title="Điểm mạnh" items={ev.strengths} />
          <ListBlock icon={ThumbsDown} tone="text-destructive" title="Điểm cần cải thiện" items={ev.weaknesses} />
          <ListBlock title="Vấn đề về yêu cầu đề bài" items={ev.taskIssues} />
          <p className="text-xs text-muted-foreground">Band là ước tính phục vụ học tập, không phải điểm IELTS chính thức{ev.isDemo && " – kết quả DEMO chỉ dựa trên quy tắc đơn giản"}.</p>
        </div>
      )}

      {tab === "corrections" && (
        <div className="space-y-3">
          <div className="flex flex-wrap gap-1.5">
            {(["all", "Error", "Unnatural", "Advanced", "Style"] as const).map((k) => (
              <button key={k} onClick={() => setKind(k)} className={cn("h-8 rounded-full border px-3 text-xs", kind === k ? "border-primary bg-primary-soft font-semibold text-primary" : "border-border")}>
                {k === "all" ? "Tất cả" : KIND[k].l} ({k === "all" ? ev.corrections.length : ev.corrections.filter((c) => c.kind === k).length})
              </button>
            ))}
          </div>
          {corrections.length === 0 ? <p className="rounded-xl border border-dashed border-border p-6 text-center text-sm text-muted-foreground">Không có mục nào.</p>
            : corrections.map((c) => <CorrectionCard key={c.id} c={c} onAsk={onAsk} onRewrite={onRewrite} />)}
        </div>
      )}

      {tab === "vocab" && (
        <div className="space-y-4 text-sm">
          {str(vocab.comment) && <p>{str(vocab.comment)}</p>}
          <Section title="Từ lặp lại">
            {arr<J>(vocab.repeatedWords).length === 0 ? <Empty /> : arr<J>(vocab.repeatedWords).map((w, i) => (
              <div key={i} className="flex flex-wrap items-center gap-2 rounded-xl bg-muted/50 p-2.5">
                <b>{str(w.word)}</b><span className="text-xs text-muted-foreground">×{String(w.count ?? "")}</span>
                {arr<string>(w.alternatives).map((a) => <span key={a} className="rounded-lg bg-success/10 px-2 py-0.5 text-xs text-success">{a}</span>)}
              </div>
            ))}
          </Section>
          <Section title="Từ dùng chưa tốt → gợi ý">
            {arr<J>(vocab.weakChoices).length === 0 ? <Empty /> : arr<J>(vocab.weakChoices).map((w, i) => (
              <div key={i} className="rounded-xl bg-muted/50 p-2.5"><span className="text-destructive line-through">{str(w.original)}</span> → <b className="text-success">{str(w.better)}</b>{str(w.note) && <p className="text-xs text-muted-foreground">{str(w.note)}</p>}</div>
            ))}
          </Section>
          <Section title="Collocation nên dùng">
            {arr<string>(vocab.collocations).length === 0 ? <Empty /> : <div className="flex flex-wrap gap-1.5">{arr<string>(vocab.collocations).map((c) => <span key={c} className="rounded-lg bg-primary-soft px-2 py-1 text-xs">{c}</span>)}</div>}
          </Section>
        </div>
      )}

      {tab === "grammar" && (
        <div className="space-y-4 text-sm">
          {str(grammar.comment) && <p>{str(grammar.comment)}</p>}
          <Section title="Lỗi theo loại">
            {arr<J>(grammar.mistakeTypes).length === 0 ? <Empty /> : arr<J>(grammar.mistakeTypes).map((m, i) => (
              <div key={i} className="rounded-xl bg-muted/50 p-2.5"><div className="flex justify-between gap-2"><b>{str(m.type)}</b><span className="text-xs text-destructive tabular">{String(m.count ?? "")} lỗi</span></div>{str(m.example) && <p className="text-xs text-muted-foreground italic">“{str(m.example)}”</p>}</div>
            ))}
          </Section>
          {str(grammar.sentenceVariety) && <Section title="Đa dạng cấu trúc câu"><p>{str(grammar.sentenceVariety)}</p></Section>}
        </div>
      )}

      {tab === "structure" && (
        <div className="space-y-3 text-sm">
          {[["Mở bài", structure.introduction], ["Thân bài", structure.body], ["Kết bài", structure.conclusion], ["Mạch lập luận", structure.progression]].map(([l, v]) => (
            <div key={String(l)} className="rounded-xl bg-muted/50 p-3"><p className="mb-1 text-xs font-semibold text-muted-foreground uppercase">{String(l)}</p><p>{str(v) || "—"}</p></div>
          ))}
          <ListBlock title="Vấn đề cấu trúc" items={ev.structureIssues} />
        </div>
      )}

      {tab === "plan" && (
        <div className="space-y-4 text-sm">
          <ListBlock title="3 điểm yếu cần ưu tiên" items={arr<string>(plan.topWeaknesses)} />
          <ListBlock title="Bài tập đề xuất" items={arr<string>(plan.exercises)} />
          <ListBlock title="Gợi ý cải thiện" items={ev.improvements} />
          {str(plan.nextTask) && <div className="rounded-xl bg-primary-soft p-3"><p className="text-xs font-semibold text-primary uppercase">Bài viết tiếp theo nên thử</p><p className="mt-1">{str(plan.nextTask)}</p></div>}
          {ev.recommendedLessons.length > 0 && (
            <Section title="Bài học nên ôn">
              {ev.recommendedLessons.map((l) => (
                <Link key={l.id} href={`/lessons/${l.slug}`} className="flex items-center justify-between gap-2 rounded-xl border border-border/60 p-2.5 hover:border-primary/40">
                  <span>{l.title}<span className="block text-xs text-muted-foreground">{l.estimatedMinutes} phút</span></span><ArrowRight className="size-4 text-primary" />
                </Link>
              ))}
            </Section>
          )}
        </div>
      )}
    </div>
  );
}

function CorrectionCard({ c, onAsk, onRewrite }: { c: Correction; onAsk: (s: string) => void; onRewrite: (id: string, text: string) => Promise<void> }) {
  const [editing, setEditing] = useState(false);
  const [text, setText] = useState(c.learnerRewrite ?? c.original);
  const rewrite = useMutation({
    mutationFn: () => onRewrite(c.id, text),
    onSuccess: () => { toast.success("Đã áp dụng câu bạn viết lại vào bản nháp (phiên bản mới)."); setEditing(false); },
    onError: (e) => toast.error(errorMessage(e)),
  });
  return (
    <div className={cn("rounded-2xl border bg-card p-3.5", c.isResolved ? "border-success/30 opacity-80" : "border-border/70")}>
      <div className="mb-2 flex flex-wrap items-center gap-1.5 text-[11px]">
        <span className={cn("rounded-full px-2 py-0.5 font-semibold", KIND[c.kind].cls)}>{KIND[c.kind].l}</span>
        <span className="rounded-full bg-muted px-2 py-0.5">{c.category}</span>
        {c.kind === "Error" && <span className="rounded-full bg-muted px-2 py-0.5">{SEV[c.severity]}</span>}
        {c.isResolved && <span className="flex items-center gap-1 rounded-full bg-success/15 px-2 py-0.5 font-semibold text-success"><CheckCircle2 className="size-3" />Đã khắc phục</span>}
      </div>
      <p className="text-sm"><span className="rounded bg-destructive/10 px-1 text-destructive line-through decoration-destructive/60">{c.original}</span></p>
      <p className="mt-1 text-sm"><span className="rounded bg-success/10 px-1 font-medium text-success">{c.suggested}</span></p>
      <p className="mt-2 text-sm">{c.explanation}</p>
      {c.whyBetter && <p className="mt-1 text-xs text-muted-foreground"><b>Vì sao tốt hơn:</b> {c.whyBetter}</p>}
      {c.studyTopic && <p className="mt-1 text-xs text-primary">📘 Kiến thức cần học: {c.studyTopic}</p>}
      {c.learnerRewrite && !editing && <p className="mt-2 rounded-lg bg-primary-soft/60 px-2 py-1 text-xs">Bạn đã viết lại: “{c.learnerRewrite}”</p>}
      {editing ? (
        <form className="mt-2 flex flex-col gap-2 sm:flex-row" onSubmit={(e) => { e.preventDefault(); if (text.trim()) rewrite.mutate(); }}>
          <Input value={text} onChange={(e) => setText(e.target.value)} className="flex-1" aria-label="Viết lại câu" maxLength={1000} autoFocus />
          <div className="flex gap-2"><Button type="submit" size="sm" disabled={rewrite.isPending}>{rewrite.isPending && <Loader2 className="animate-spin" />} Lưu</Button><Button type="button" variant="ghost" size="sm" onClick={() => setEditing(false)}>Hủy</Button></div>
        </form>
      ) : !c.isResolved && (
        <div className="mt-2 flex flex-wrap gap-2">
          <Button variant="outline" size="sm" onClick={() => setEditing(true)}><PenLine /> Tự viết lại</Button>
          <Button variant="ghost" size="sm" onClick={() => onAsk(c.original)}><MessageCircleQuestion /> Hỏi AI</Button>
        </div>
      )}
    </div>
  );
}

function ListBlock({ title, items, icon: Icon, tone }: { title: string; items: string[]; icon?: React.ComponentType<{ className?: string }>; tone?: string }) {
  if (!items.length) return null;
  return (
    <div>
      <p className="mb-1.5 flex items-center gap-1.5 text-sm font-semibold">{Icon && <Icon className={cn("size-4", tone)} />}{title}</p>
      <ul className="space-y-1 pl-1 text-sm">{items.map((i) => <li key={i} className="flex gap-2"><span className="mt-2 size-1.5 shrink-0 rounded-full bg-muted-foreground/50" />{i}</li>)}</ul>
    </div>
  );
}
function Section({ title, children }: { title: string; children: React.ReactNode }) {
  return <div><p className="mb-1.5 text-xs font-semibold tracking-wide text-muted-foreground uppercase">{title}</p><div className="space-y-1.5">{children}</div></div>;
}
function Empty() { return <p className="text-xs text-muted-foreground">Không có.</p>; }
