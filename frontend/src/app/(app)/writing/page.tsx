"use client";

import Link from "next/link";
import { useState } from "react";
import { useRouter } from "next/navigation";
import { useMutation, useQuery } from "@tanstack/react-query";
import { AlertTriangle, ArrowRight, Clock, FileText, Loader2, PenLine, Plus, Sparkles, Target } from "lucide-react";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { Textarea } from "@/components/ui/textarea";
import { Card } from "@/components/dashboard/widgets";
import { CardSkeleton, EmptyState, ErrorState } from "@/components/shared/feedback";
import { DataBadge, PageHeader } from "@/components/shared/page";
import { ProgressBar } from "@/components/shared/progress";
import { TrendLine } from "@/components/shared/charts";
import { SkillLessons } from "@/components/skills/skill-lessons";
import { AiStatusBanner } from "@/components/writing/ai-status";
import { errorMessage } from "@/lib/api/client";
import { TASK_LABEL, writingApi, type Prompt, type SubmissionListItem, type WritingTaskType } from "@/lib/api/writing";
import { formatBand } from "@/lib/skills";
import { cn } from "@/lib/utils";

const LEVELS = [
  { v: "Beginner", l: "Beginner", d: "Viết câu đúng, đoạn văn ngắn" },
  { v: "Elementary", l: "Elementary", d: "Đoạn văn mô tả & nêu quan điểm" },
  { v: "IELTS", l: "IELTS", d: "Task 1 & Task 2" },
];
const CRITERIA: { k: "task" | "coherence" | "lexical" | "grammar"; l: string }[] = [
  { k: "task", l: "Task Achievement / Response" }, { k: "coherence", l: "Coherence & Cohesion" }, { k: "lexical", l: "Lexical Resource" }, { k: "grammar", l: "Grammatical Range & Accuracy" },
];

export default function WritingPage() {
  const router = useRouter();
  const dash = useQuery({ queryKey: ["writing", "dashboard"], queryFn: writingApi.dashboard });
  const [level, setLevel] = useState<string | null>(null);
  const activeLevel = level ?? dash.data?.recommendedLevel ?? "Beginner";
  const prompts = useQuery({ queryKey: ["writing", "prompts", activeLevel], queryFn: () => writingApi.prompts(activeLevel) });
  const start = useMutation({ mutationFn: writingApi.create, onSuccess: (s) => router.push(`/writing/${s.id}`), onError: (e) => toast.error(errorMessage(e)) });
  const d = dash.data;

  return (
    <div className="space-y-6">
      <PageHeader title="AI Writing Coach" description="Viết – nhận chấm theo 4 tiêu chí IELTS – sửa từng câu – viết lại và theo dõi tiến bộ."
        actions={<FreeWritingDialog onCreate={(b) => start.mutate(b)} pending={start.isPending} />} />
      {d && <AiStatusBanner aiConfigured={d.aiConfigured} demoAllowed={d.demoAllowed} />}

      {dash.isError ? <ErrorState error={dash.error} onRetry={() => dash.refetch()} /> : !d ? (
        <div className="grid grid-cols-2 gap-3 lg:grid-cols-4">{[0, 1, 2, 3].map((i) => <CardSkeleton key={i} lines={1} />)}</div>
      ) : (
        <>
          <div className="grid grid-cols-2 gap-3 lg:grid-cols-4">
            <Tile icon={FileText} label="Bài đã viết" value={String(d.totalSubmissions)} sub={`${d.evaluated} đã chấm`} />
            <Tile icon={Sparkles} label="Band gần nhất" value={d.latestBand !== null ? formatBand(d.latestBand) : "—"} badge={d.latestBand !== null ? (d.latestIsDemo ? "demo" : "estimate") : undefined} />
            <Tile icon={Target} label="Mục tiêu" value={formatBand(d.targetBand)} />
            <Tile icon={AlertTriangle} label="Bài cần cải thiện" value={String(d.needsWork.length)} />
          </div>

          {d.trend.length > 0 && (
            <div className="grid grid-cols-1 gap-6 lg:grid-cols-[1fr_360px]">
              <Card title="Band theo thời gian">
                <TrendLine data={d.trend.map((t) => ({ date: t.date.slice(0, 10), overall: t.overall }))} series={[{ key: "overall", label: "Overall (ước tính)" }]}
                  xKey="date" domain={[0, 9]} label="Band Writing theo thời gian" height={190} />
                {d.trend.some((t) => t.isDemo) && <p className="mt-1 text-xs text-muted-foreground">Một số điểm là kết quả DEMO (chưa cấu hình AI), chỉ mang tính minh họa.</p>}
              </Card>
              <Card title="Trung bình 4 tiêu chí (5 bài gần nhất)">
                <ul className="space-y-3">
                  {CRITERIA.map((c) => {
                    const v = d.averageCriteria[c.k];
                    return (
                      <li key={c.k}>
                        <div className="mb-1 flex justify-between text-sm"><span className="truncate">{c.l}</span><b className="tabular">{v !== null ? formatBand(v) : "—"}</b></div>
                        <ProgressBar value={v !== null ? (v / 9) * 100 : 0} barClassName="bg-writing" label={c.l} />
                      </li>
                    );
                  })}
                </ul>
              </Card>
            </div>
          )}

          {(d.frequentErrors.length > 0 || d.needsWork.length > 0) && (
            <div className="grid grid-cols-1 gap-6 lg:grid-cols-2">
              <Card title="Lỗi thường gặp">
                {d.frequentErrors.length === 0 ? <p className="text-sm text-muted-foreground">Chưa có dữ liệu.</p> : (
                  <ul className="space-y-2">{d.frequentErrors.map((e) => (
                    <li key={e.key} className="flex items-center justify-between gap-2 text-sm"><span>{e.label}</span><span className="rounded-full bg-destructive/10 px-2 py-0.5 text-xs font-semibold text-destructive tabular">{e.count}</span></li>
                  ))}</ul>
                )}
              </Card>
              <Card title="Bài cần cải thiện">
                {d.needsWork.length === 0 ? <p className="text-sm text-muted-foreground">Không có bài nào cần sửa gấp.</p> : <SubmissionList items={d.needsWork} />}
              </Card>
            </div>
          )}
        </>
      )}

      <section>
        <div className="mb-3 flex flex-col gap-2 sm:flex-row sm:items-end sm:justify-between">
          <div><h2 className="font-semibold">Lộ trình luyện viết</h2><p className="text-sm text-muted-foreground">Bắt đầu từ câu đơn giản – không cần viết ngay một bài IELTS hoàn chỉnh.</p></div>
        </div>
        <div className="mb-4 grid grid-cols-3 gap-2">
          {LEVELS.map((l) => (
            <button key={l.v} onClick={() => setLevel(l.v)} aria-pressed={activeLevel === l.v}
              className={cn("rounded-2xl border p-3 text-left transition-colors", activeLevel === l.v ? "border-primary bg-primary-soft ring-1 ring-primary" : "border-border/70 bg-card hover:border-primary/40")}>
              <p className="flex flex-wrap items-center gap-1.5 text-sm font-semibold">{l.l}{d?.recommendedLevel === l.v && <span className="rounded-full bg-writing/15 px-1.5 py-0.5 text-[10px] font-semibold text-[oklch(0.5_0.13_55)]">Phù hợp</span>}</p>
              <p className="hidden text-xs text-muted-foreground sm:block">{l.d}</p>
            </button>
          ))}
        </div>
        {prompts.isError ? <ErrorState error={prompts.error} onRetry={() => prompts.refetch()} /> : !prompts.data ? (
          <div className="grid gap-3 md:grid-cols-2 xl:grid-cols-3">{[0, 1, 2].map((i) => <CardSkeleton key={i} />)}</div>
        ) : prompts.data.length === 0 ? <EmptyState title="Chưa có đề ở cấp độ này" /> : (
          <div className="grid gap-3 md:grid-cols-2 xl:grid-cols-3">
            {prompts.data.map((p) => <PromptCard key={p.id} p={p} pending={start.isPending && start.variables?.promptId === p.id} onStart={() => start.mutate({ promptId: p.id })} />)}
          </div>
        )}
      </section>

      {d && d.recent.length > 0 && (
        <Card title="Bài viết gần đây"><SubmissionList items={d.recent} /></Card>
      )}

      <SkillLessons embedded skill="Writing" title="Bài học Writing theo lộ trình" description="Ngữ pháp và kỹ thuật viết nền tảng" />
    </div>
  );
}

function Tile({ icon: Icon, label, value, sub, badge }: { icon: React.ComponentType<{ className?: string }>; label: string; value: string; sub?: string; badge?: "demo" | "estimate" }) {
  return (
    <div className="rounded-2xl border border-border/70 bg-card p-4 shadow-card">
      <p className="flex items-center gap-1.5 text-xs text-muted-foreground"><Icon className="size-4 text-writing" />{label}</p>
      <p className="mt-1 flex flex-wrap items-center gap-2 text-2xl font-bold tabular">{value}{badge && <DataBadge kind={badge} />}</p>
      {sub && <p className="text-xs text-muted-foreground">{sub}</p>}
    </div>
  );
}

function PromptCard({ p, onStart, pending }: { p: Prompt; onStart: () => void; pending: boolean }) {
  return (
    <div className="flex h-full flex-col rounded-2xl border border-border/70 bg-card p-4 shadow-card">
      <div className="mb-2 flex flex-wrap gap-1.5 text-[11px]">
        <span className="rounded-full bg-writing/15 px-2 py-0.5 font-semibold text-[oklch(0.5_0.13_55)]">{TASK_LABEL[p.taskType]}</span>
        <span className="rounded-full bg-muted px-2 py-0.5">{p.minWords}+ từ</span>
        <span className="flex items-center gap-1 rounded-full bg-muted px-2 py-0.5"><Clock className="size-3" />{p.suggestedMinutes} phút</span>
      </div>
      <p className="font-semibold">{p.title}</p>
      <p className="mt-1 line-clamp-3 text-sm whitespace-pre-line text-muted-foreground">{p.promptText}</p>
      <div className="mt-auto flex items-center justify-between gap-2 pt-3">
        <span className="text-xs text-muted-foreground">{p.attempts > 0 ? `Đã viết ${p.attempts} lần${p.bestBand !== null ? ` · cao nhất ${formatBand(p.bestBand)}` : ""}` : "Chưa viết"}</span>
        <Button size="sm" onClick={onStart} disabled={pending}>{pending ? <Loader2 className="animate-spin" /> : <PenLine />} {p.attempts > 0 ? "Viết tiếp" : "Bắt đầu"}</Button>
      </div>
    </div>
  );
}

const STATUS_VI: Record<string, string> = { Draft: "Bản nháp", Submitted: "Đã nộp", Evaluating: "Đang chấm", Evaluated: "Đã chấm", Failed: "Chấm lỗi" };

function SubmissionList({ items }: { items: SubmissionListItem[] }) {
  return (
    <ul className="divide-y divide-border">
      {items.map((s) => (
        <li key={s.id}>
          <Link href={`/writing/${s.id}`} className="flex items-center justify-between gap-3 py-2.5 text-sm hover:text-primary">
            <span className="min-w-0"><span className="block truncate font-medium">{s.title}</span>
              <span className="text-xs text-muted-foreground">{TASK_LABEL[s.taskType]} · {s.wordCount} từ · {STATUS_VI[s.status]} · v{s.versions}{s.openMajorCorrections > 0 && ` · ${s.openMajorCorrections} lỗi lớn chưa sửa`}</span></span>
            <span className="flex shrink-0 items-center gap-1.5 font-semibold tabular">{s.latestBand !== null ? formatBand(s.latestBand) : "—"}{s.latestIsDemo && s.latestBand !== null && <span className="text-[10px] font-normal text-muted-foreground">demo</span>}<ArrowRight className="size-4 text-muted-foreground" /></span>
          </Link>
        </li>
      ))}
    </ul>
  );
}

function FreeWritingDialog({ onCreate, pending }: { onCreate: (b: { taskType: WritingTaskType; customPrompt: string }) => void; pending: boolean }) {
  const [open, setOpen] = useState(false);
  const [task, setTask] = useState<WritingTaskType>("Paragraph");
  const [prompt, setPrompt] = useState("");
  return (
    <>
      <Button variant="outline" onClick={() => setOpen(true)}><Plus /> Viết đề tự chọn</Button>
      <Dialog open={open} onOpenChange={setOpen}>
        <DialogContent>
          <DialogHeader><DialogTitle>Viết với đề của bạn</DialogTitle><DialogDescription>Dán đề bài (ví dụ từ sách hoặc giáo viên) và chọn loại bài.</DialogDescription></DialogHeader>
          <div className="grid grid-cols-2 gap-2 sm:grid-cols-4">
            {(Object.keys(TASK_LABEL) as WritingTaskType[]).map((t) => (
              <button key={t} onClick={() => setTask(t)} className={cn("h-10 rounded-xl border text-sm", task === t ? "border-primary bg-primary-soft font-semibold" : "border-border")}>{TASK_LABEL[t]}</button>
            ))}
          </div>
          <Textarea value={prompt} onChange={(e) => setPrompt(e.target.value)} rows={5} maxLength={2000} placeholder="Nhập đề bài…" />
          <DialogFooter><Button onClick={() => onCreate({ taskType: task, customPrompt: prompt })} disabled={pending || prompt.trim().length < 10}>{pending && <Loader2 className="animate-spin" />} Bắt đầu viết</Button></DialogFooter>
        </DialogContent>
      </Dialog>
    </>
  );
}
