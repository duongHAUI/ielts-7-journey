"use client";

import { useState } from "react";
import { useMutation } from "@tanstack/react-query";
import { ArrowRight, Loader2 } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Field, FormError } from "@/components/shared/form";
import { errorMessage } from "@/lib/api/client";
import { onboardingApi, type OnboardingProfileInput, type OnboardingState } from "@/lib/api/learning";
import type { EnglishLevel } from "@/lib/api/types";
import { cn } from "@/lib/utils";

const LEVELS: { value: EnglishLevel; title: string; desc: string }[] = [
  { value: "Beginner", title: "Mất gốc", desc: "Gần như chưa biết gì hoặc đã quên hết" },
  { value: "Elementary", title: "Cơ bản", desc: "Biết câu đơn giản, từ vựng thông dụng" },
  { value: "PreIntermediate", title: "Tiền trung cấp", desc: "Giao tiếp đơn giản, đọc hiểu đoạn ngắn" },
  { value: "Intermediate", title: "Trung cấp", desc: "Đã làm quen IELTS, khoảng 5.0" },
  { value: "Unknown", title: "Không chắc", desc: "Để bài kiểm tra xác định giúp mình" },
];
const MINUTES = [15, 30, 45, 60, 90, 120];
const WEAK = [
  { v: "vocabulary", l: "Từ vựng" }, { v: "grammar", l: "Ngữ pháp" }, { v: "listening", l: "Nghe" }, { v: "reading", l: "Đọc" },
  { v: "writing", l: "Viết" }, { v: "speaking", l: "Nói" }, { v: "pronunciation", l: "Phát âm" },
];
const PURPOSES = ["Du học", "Định cư", "Công việc", "Tốt nghiệp đại học", "Phát triển bản thân"];
const BANDS = [5.0, 5.5, 6.0, 6.5, 7.0, 7.5, 8.0];

export function ProfileStep({ onDone }: { onDone: (s: OnboardingState) => void }) {
  const [form, setForm] = useState<OnboardingProfileInput>({
    selfReportedLevel: "Unknown", targetBand: 7.0, examDate: null, dailyMinutes: 45, studyDaysPerWeek: 5, weaknesses: [], purpose: null,
  });
  const [error, setError] = useState<string | null>(null);
  const save = useMutation({
    mutationFn: () => onboardingApi.saveProfile({ ...form, timeZone: Intl.DateTimeFormat().resolvedOptions().timeZone }),
    onSuccess: onDone,
    onError: (e) => setError(errorMessage(e)),
  });
  const set = <K extends keyof OnboardingProfileInput>(k: K, v: OnboardingProfileInput[K]) => setForm((f) => ({ ...f, [k]: v }));
  const today = new Date().toISOString().slice(0, 10);

  return (
    <form
      className="space-y-8"
      onSubmit={(e) => {
        e.preventDefault();
        if (form.examDate && form.examDate < today) { setError("Ngày thi không được ở quá khứ."); return; }
        setError(null);
        save.mutate();
      }}
    >
      <Header title="Hãy kể cho mình về bạn" desc="Thông tin này giúp xây dựng lộ trình phù hợp. Chỉ trình độ và thời gian học là cần thiết, các mục khác có thể bỏ qua." />
      <FormError message={error} />

      <Section title="Trình độ tiếng Anh hiện tại của bạn?">
        <div className="grid gap-2.5 sm:grid-cols-2">
          {LEVELS.map((l) => (
            <SelectCard key={l.value} selected={form.selfReportedLevel === l.value} onClick={() => set("selfReportedLevel", l.value)}>
              <span className="font-semibold">{l.title}</span>
              <span className="text-sm text-muted-foreground">{l.desc}</span>
            </SelectCard>
          ))}
        </div>
      </Section>

      <div className="grid gap-8 md:grid-cols-2">
        <Section title="Band mục tiêu">
          <div className="flex flex-wrap gap-2">
            {BANDS.map((b) => (
              <Chip key={b} selected={form.targetBand === b} onClick={() => set("targetBand", b)}>{b.toFixed(1)}</Chip>
            ))}
          </div>
        </Section>
        <Section title="Ngày dự kiến thi (không bắt buộc)">
          <Field label={<span className="sr-only">Ngày thi</span>}>
            <Input type="date" min={today} value={form.examDate ?? ""} onChange={(e) => set("examDate", e.target.value || null)} className="max-w-xs" />
          </Field>
        </Section>
      </div>

      <div className="grid gap-8 md:grid-cols-2">
        <Section title="Thời gian học mỗi ngày">
          <div className="flex flex-wrap gap-2">
            {MINUTES.map((m) => (
              <Chip key={m} selected={form.dailyMinutes === m} onClick={() => set("dailyMinutes", m)}>{m} phút</Chip>
            ))}
          </div>
        </Section>
        <Section title="Số ngày học mỗi tuần">
          <div className="flex flex-wrap gap-2">
            {[1, 2, 3, 4, 5, 6, 7].map((d) => (
              <Chip key={d} selected={form.studyDaysPerWeek === d} onClick={() => set("studyDaysPerWeek", d)} className="w-11 px-0">{d}</Chip>
            ))}
          </div>
        </Section>
      </div>

      <Section title="Bạn thấy mình yếu ở đâu? (chọn nhiều)">
        <div className="flex flex-wrap gap-2">
          {WEAK.map((w) => {
            const on = form.weaknesses.includes(w.v);
            return (
              <Chip key={w.v} selected={on} multi
                onClick={() => set("weaknesses", on ? form.weaknesses.filter((x) => x !== w.v) : [...form.weaknesses, w.v])}>
                {w.l}
              </Chip>
            );
          })}
        </div>
      </Section>

      <Section title="Mục đích thi IELTS (không bắt buộc)">
        <div className="flex flex-wrap gap-2">
          {PURPOSES.map((p) => (
            <Chip key={p} selected={form.purpose === p} onClick={() => set("purpose", form.purpose === p ? null : p)}>{p}</Chip>
          ))}
        </div>
      </Section>

      <div className="flex justify-end border-t border-border pt-6">
        <Button type="submit" size="lg" disabled={save.isPending} className="w-full sm:w-auto">
          {save.isPending && <Loader2 className="animate-spin" />} Tiếp tục <ArrowRight data-icon="inline-end" />
        </Button>
      </div>
    </form>
  );
}

export function Header({ title, desc }: { title: string; desc?: React.ReactNode }) {
  return (
    <div className="space-y-1.5">
      <h1 className="text-2xl font-bold sm:text-[1.75rem]">{title}</h1>
      {desc && <p className="text-muted-foreground">{desc}</p>}
    </div>
  );
}

function Section({ title, children }: { title: string; children: React.ReactNode }) {
  return (
    <fieldset className="space-y-3">
      <legend className="mb-3 font-semibold">{title}</legend>
      {children}
    </fieldset>
  );
}

function SelectCard({ selected, onClick, children }: { selected: boolean; onClick: () => void; children: React.ReactNode }) {
  return (
    <button type="button" role="radio" aria-checked={selected} onClick={onClick}
      className={cn("flex flex-col items-start gap-0.5 rounded-2xl border p-4 text-left transition-all",
        selected ? "border-primary bg-primary-soft ring-1 ring-primary" : "border-border bg-card hover:border-primary/40")}>
      {children}
    </button>
  );
}

function Chip({ selected, onClick, children, className, multi }: { selected: boolean; onClick: () => void; children: React.ReactNode; className?: string; multi?: boolean }) {
  return (
    <button type="button" role={multi ? "checkbox" : "radio"} aria-checked={selected} onClick={onClick}
      className={cn("h-11 rounded-xl border px-4 text-sm font-medium transition-colors",
        selected ? "border-primary bg-primary text-primary-foreground" : "border-border bg-card hover:border-primary/40", className)}>
      {children}
    </button>
  );
}
