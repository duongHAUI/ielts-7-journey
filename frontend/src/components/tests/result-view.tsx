"use client";

import Link from "next/link";
import { useMemo, useState } from "react";
import { ArrowRight, CheckCircle2, CircleSlash, Clock, Eye, FileText, Gauge, Lightbulb, RotateCcw, XCircle } from "lucide-react";
import { buttonVariants } from "@/components/ui/button";
import { DataBadge } from "@/components/shared/page";
import { ProgressBar, RingGauge } from "@/components/shared/progress";
import { Card } from "@/components/dashboard/widgets";
import { PassagePanel } from "./passage-panel";
import { QUESTION_TYPE_LABEL, type QuestionReview, type QuestionType, type TestResult } from "@/lib/api/learning";
import { SKILLS, formatBand } from "@/lib/skills";
import { cn } from "@/lib/utils";

/** Strategy tips per question type, shown for types the learner got wrong. */
const TIPS: Partial<Record<QuestionType, string>> = {
  TrueFalseNotGiven: "FALSE = bài nói ngược lại; NOT GIVEN = bài không đề cập. Đừng dùng kiến thức bên ngoài, chú ý từ tuyệt đối như all/only/never.",
  YesNoNotGiven: "Câu hỏi về QUAN ĐIỂM tác giả. Tìm các cụm như 'In my view', 'I believe', 'it would be a mistake'.",
  MatchingHeadings: "Đọc câu đầu và câu cuối mỗi đoạn để tìm ý chính; tránh heading chỉ chứa một từ khóa xuất hiện trong đoạn.",
  MatchingInformation: "Một đoạn có thể chứa nhiều thông tin; tìm paraphrase của cụm danh từ trong câu hỏi.",
  MatchingFeatures: "Gạch chân tên người trong bài trước, rồi đọc kỹ câu xung quanh mỗi tên.",
  MatchingSentenceEndings: "Ghép phải đúng cả ngữ pháp lẫn nghĩa; loại các kết thúc không nối được về mặt ngữ pháp trước.",
  SentenceCompletion: "Kiểm tra giới hạn số từ và chép đúng chính tả từ bài.",
  SummaryCompletion: "Xác định loại từ cần điền (danh từ, tính từ…) và tìm đoạn tương ứng – tóm tắt thường đi theo thứ tự bài.",
  ShortAnswer: "Câu trả lời thường là danh từ/số liệu cụ thể; không viết quá số từ cho phép.",
  FormCompletion: "Đọc trước để đoán loại thông tin; cẩn thận khi người nói sửa lại thông tin (bẫy).",
  NoteCompletion: "Ghi chú đi theo thứ tự bài nghe; nghe từ khóa đồng nghĩa thay vì chờ đúng từ trong đề.",
  MultipleChoice: "Các phương án sai thường được nhắc đến trong bài để gây nhiễu – nghe/đọc đến hết ý trước khi chọn.",
  MapLabelling: "Xác định điểm bắt đầu và hướng đi (left/right, opposite, next to) trước khi audio phát.",
  Matching: "Nghe ai nói gì – người nói có thể đồng ý rồi đổi ý.",
};

export function ResultView({ r, retryHref, backHref }: { r: TestResult; retryHref: string; backHref: string }) {
  const [filter, setFilter] = useState<"all" | "wrong" | "empty">("all");
  const [focus, setFocus] = useState<{ sectionId: string; evidence: string | null } | null>(null);
  const pct = r.totalAutoScored ? Math.round((r.correct / r.totalAutoScored) * 100) : 0;
  const isListening = r.category === "Listening" || r.sections.some((s) => s.skill === "Listening");

  const shown = r.review.filter((q) => q.isCorrect !== null && (filter === "all" || (filter === "wrong" ? q.isCorrect === false && q.yourAnswer : !q.yourAnswer)));
  const wrongTypes = useMemo(() => [...new Set(r.review.filter((q) => q.isCorrect === false).map((q) => q.type))].filter((t) => TIPS[t]), [r.review]);
  const sourceSection = focus ? r.sections.find((s) => s.sectionId === focus.sectionId) : r.sections[0];
  const sourceText = sourceSection ? (r.transcripts[sourceSection.sectionId] ?? sourceSection.passage) : null;
  const sourceIsTranscript = sourceSection ? !!r.transcripts[sourceSection.sectionId] : false;

  return (
    <div className="space-y-6">
      <div className="grid grid-cols-1 gap-6 lg:grid-cols-[1fr_320px]">
        <section className="rounded-3xl border border-border/70 bg-card p-5 shadow-card sm:p-6">
          <p className="text-sm text-muted-foreground">{r.level} · {r.mode === "Exam" ? "Thi thật" : "Luyện tập"} · {r.submittedAt && new Date(r.submittedAt).toLocaleString("vi-VN", { dateStyle: "medium", timeStyle: "short" })}</p>
          <h1 className="mt-1 text-xl font-bold sm:text-2xl">{r.testTitle}</h1>
          <div className="mt-5 flex flex-wrap items-center gap-6">
            <RingGauge value={pct} size={110} label={`${pct}%`} sublabel="đúng" color="var(--primary)" />
            <div className="grid flex-1 grid-cols-3 gap-2 text-center">
              <Count icon={CheckCircle2} cls="text-success" label="Đúng" n={r.correct} />
              <Count icon={XCircle} cls="text-destructive" label="Sai" n={r.incorrect} />
              <Count icon={CircleSlash} cls="text-muted-foreground" label="Bỏ trống" n={r.unanswered} />
            </div>
          </div>
          <div className="mt-5 rounded-xl bg-muted/60 p-3 text-sm">
            {r.overallBand !== null ? (
              <p className="flex items-center justify-between gap-2"><span>Band ước tính (theo bảng quy đổi của đề)</span><span className="flex items-center gap-2 text-lg font-bold">{formatBand(r.overallBand)} <DataBadge kind="estimate" /></span></p>
            ) : (
              <p className="text-muted-foreground">Bài luyện tập này không có bảng quy đổi band riêng nên không ước tính band – band chỉ được tính trên bài thi đủ cấu trúc (Thi thử).</p>
            )}
          </div>
        </section>

        <div className="space-y-4">
          <Card title="Thời gian làm bài">
            <p className="flex items-center gap-2 text-2xl font-bold tabular"><Clock className="size-5 text-primary" />{Math.floor(r.durationSeconds / 60)}:{String(r.durationSeconds % 60).padStart(2, "0")}</p>
            {r.recommendedSeconds > 0 && (
              <>
                <ProgressBar value={Math.min(100, (r.durationSeconds / r.recommendedSeconds) * 100)} className="mt-3" barClassName={r.durationSeconds > r.recommendedSeconds ? "bg-warning" : "bg-primary"} label="Thời gian so với khuyến nghị" />
                <p className="mt-1.5 text-xs text-muted-foreground">
                  Khuyến nghị {Math.round(r.recommendedSeconds / 60)} phút. {r.durationSeconds > r.recommendedSeconds ? "Bạn dùng nhiều thời gian hơn – hãy luyện chế độ thi thật để quen áp lực giờ." : "Bạn hoàn thành trong thời gian cho phép."}
                </p>
              </>
            )}
            {r.readingWordsPerMinute && <p className="mt-3 flex items-center gap-2 text-sm"><Gauge className="size-4 text-reading" />Tốc độ đọc: <b className="tabular">{r.readingWordsPerMinute}</b> từ/phút</p>}
          </Card>
          {r.sections.length > 1 && (
            <Card title="Theo phần">
              <ul className="space-y-2.5">{r.sections.map((s) => (
                <li key={s.sectionId}><div className="mb-1 flex justify-between text-sm"><span className="truncate">{s.title}</span><span className="tabular text-muted-foreground">{s.correct}/{s.total}</span></div>
                  <ProgressBar value={s.total ? (s.correct / s.total) * 100 : 0} barClassName={SKILLS[s.skill].bar} label={s.title} /></li>
              ))}</ul>
            </Card>
          )}
        </div>
      </div>

      {(r.weaknesses.length > 0 || r.recommendedLessons.length > 0 || wrongTypes.length > 0) && (
        <div className="grid grid-cols-1 gap-6 lg:grid-cols-2">
          <Card title="Phân tích lỗi">
            {r.weaknesses.length === 0 ? <p className="text-sm text-muted-foreground">Không có lỗi lặp lại.</p> : (
              <ul className="space-y-2">{r.weaknesses.map((w) => <li key={w.tag} className="flex justify-between gap-2 text-sm"><span>{w.label}</span><span className="tabular text-destructive">sai {w.wrong}/{w.total}</span></li>)}</ul>
            )}
            {wrongTypes.length > 0 && (
              <div className="mt-4 space-y-2 border-t border-border pt-3">
                {wrongTypes.map((t) => <p key={t} className="flex gap-2 text-sm"><Lightbulb className="mt-0.5 size-4 shrink-0 text-warning" /><span><b>{QUESTION_TYPE_LABEL[t]}:</b> {TIPS[t]}</span></p>)}
              </div>
            )}
          </Card>
          <Card title="Bài học nên ôn lại">
            {r.recommendedLessons.length === 0 ? <p className="text-sm text-muted-foreground">Không có đề xuất – tiếp tục lộ trình của bạn.</p> : (
              <ul className="space-y-2">{r.recommendedLessons.map((l) => (
                <li key={l.id}><Link href={`/lessons/${l.slug}`} className="flex items-center justify-between gap-2 rounded-xl border border-border/60 p-3 text-sm hover:border-primary/40">
                  <span><span className="font-medium">{l.title}</span><span className="block text-xs text-muted-foreground">{SKILLS[l.skill].label} · {l.estimatedMinutes} phút</span></span><ArrowRight className="size-4 shrink-0 text-primary" /></Link></li>
              ))}</ul>
            )}
            <p className="mt-3 text-xs text-muted-foreground">Các lỗi này đã được ghi nhận và sẽ xuất hiện trong kế hoạch học hôm nay.</p>
          </Card>
        </div>
      )}

      <div className="grid grid-cols-1 gap-6 xl:grid-cols-2">
        <section className="min-w-0">
          <div className="mb-3 flex flex-wrap items-center justify-between gap-2">
            <h2 className="font-semibold">Đáp án & giải thích</h2>
            <div className="flex rounded-xl bg-muted p-1 text-sm">
              {([["all", "Tất cả"], ["wrong", "Sai"], ["empty", "Bỏ trống"]] as const).map(([k, l]) => (
                <button key={k} onClick={() => setFilter(k)} className={cn("rounded-lg px-3 py-1", filter === k && "bg-card font-semibold shadow-sm")}>{l}</button>
              ))}
            </div>
          </div>
          <div className="space-y-3">
            {shown.length === 0 ? <p className="rounded-2xl border border-dashed border-border p-6 text-center text-sm text-muted-foreground">Không có câu nào.</p>
              : shown.map((q) => <ReviewItem key={q.questionId} q={q} active={focus?.evidence === q.evidence && !!q.evidence} onShow={() => setFocus({ sectionId: q.sectionId, evidence: q.evidence })} />)}
          </div>
        </section>
        {sourceText && (
          <section className="min-w-0">
            <h2 className="mb-3 flex items-center gap-2 font-semibold"><FileText className="size-4" />{sourceIsTranscript ? "Transcript" : "Bài đọc"} {r.sections.length > 1 && <span className="text-sm font-normal text-muted-foreground">· {sourceSection?.title}</span>}</h2>
            <div className="rounded-2xl border border-border/70 bg-card p-5 shadow-card xl:sticky xl:top-20 xl:max-h-[calc(100dvh-7rem)] xl:overflow-y-auto">
              <PassagePanel key={sourceSection?.sectionId} markdown={sourceText} evidence={focus?.evidence ?? null} plain={sourceIsTranscript}
                storageKey={sourceSection ? `hl:${r.attemptId}:${sourceSection.sectionId}` : undefined} />
            </div>
            <p className="mt-2 text-xs text-muted-foreground">Bấm “Xem trong bài” ở mỗi câu để highlight đoạn chứa đáp án{isListening ? " trong transcript" : ""}.</p>
          </section>
        )}
      </div>

      <div className="flex flex-col gap-2 sm:flex-row sm:justify-center">
        <Link href={retryHref} className={buttonVariants({ variant: "outline" })}><RotateCcw /> Làm lại</Link>
        <Link href={backHref} className={buttonVariants()}>Bài luyện khác <ArrowRight data-icon="inline-end" /></Link>
      </div>
    </div>
  );
}

function Count({ icon: Icon, cls, label, n }: { icon: React.ComponentType<{ className?: string }>; cls: string; label: string; n: number }) {
  return <div className="rounded-xl bg-muted/50 p-2.5"><Icon className={cn("mx-auto size-5", cls)} /><p className="mt-1 text-xl font-bold tabular">{n}</p><p className="text-xs text-muted-foreground">{label}</p></div>;
}

function ReviewItem({ q, onShow, active }: { q: QuestionReview; onShow: () => void; active: boolean }) {
  const state = q.isCorrect ? "correct" : q.yourAnswer ? "wrong" : "empty";
  const opt = (k: string | null) => (k && q.options.find((o) => o.key === k)?.text) ?? k;
  return (
    <div className={cn("rounded-2xl border bg-card p-4 transition-colors", active ? "border-primary ring-1 ring-primary/40" : state === "correct" ? "border-success/30" : state === "wrong" ? "border-destructive/30" : "border-border")}>
      <div className="flex items-start gap-2.5">
        {state === "correct" ? <CheckCircle2 className="mt-0.5 size-5 shrink-0 text-success" /> : state === "wrong" ? <XCircle className="mt-0.5 size-5 shrink-0 text-destructive" /> : <CircleSlash className="mt-0.5 size-5 shrink-0 text-muted-foreground" />}
        <div className="min-w-0 flex-1 space-y-1.5 text-sm">
          <p><b className="tabular">{q.number}.</b> {q.prompt} <span className="text-xs text-muted-foreground">· {QUESTION_TYPE_LABEL[q.type]}</span></p>
          <p>Bạn trả lời: <b className={state === "correct" ? "text-success" : state === "wrong" ? "text-destructive" : "text-muted-foreground"}>{q.yourAnswer ? (q.options.length ? `${q.yourAnswer}. ${opt(q.yourAnswer)}` : q.yourAnswer) : "(bỏ trống)"}</b></p>
          {state !== "correct" && <p>Đáp án đúng: <b className="text-success">{q.options.length ? q.acceptedAnswers.map((a) => `${a}. ${opt(a)}`).join(" / ") : q.acceptedAnswers.join(" / ")}</b></p>}
          {q.explanation && <p className="text-muted-foreground">{q.explanation}</p>}
          {q.evidence && (
            <div className="flex flex-wrap items-start gap-2 rounded-lg bg-success/5 p-2 text-xs">
              <span className="flex-1 italic">“{q.evidence}”</span>
              <button onClick={onShow} className="flex items-center gap-1 font-medium text-primary hover:underline"><Eye className="size-3.5" /> Xem trong bài</button>
            </div>
          )}
        </div>
      </div>
    </div>
  );
}
