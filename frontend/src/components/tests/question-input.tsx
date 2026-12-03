"use client";

import { Check } from "lucide-react";
import { Input } from "@/components/ui/input";
import { Textarea } from "@/components/ui/textarea";
import type { QuestionDto } from "@/lib/api/learning";
import { cn } from "@/lib/utils";

const TFNG = ["TRUE", "FALSE", "NOT GIVEN"];
const YNNG = ["YES", "NO", "NOT GIVEN"];

export function countWords(s: string | null | undefined) {
  return (s ?? "").trim().split(/\s+/).filter(Boolean).length;
}

function meta(q: QuestionDto): { maxWords?: number; minWords?: number; optional?: boolean } {
  try { return JSON.parse(q.metaJson || "{}"); } catch { return {}; }
}

/** Renders the right input for each IELTS question type. */
export function QuestionInput({
  question,
  value,
  onChange,
  disabled,
}: {
  question: QuestionDto;
  value: string | null;
  onChange: (v: string | null) => void;
  disabled?: boolean;
}) {
  const q = question;

  if (q.type === "TrueFalseNotGiven" || q.type === "YesNoNotGiven") {
    const opts = q.type === "TrueFalseNotGiven" ? TFNG : YNNG;
    return (
      <div className="flex flex-wrap gap-2" role="radiogroup">
        {opts.map((o) => (
          <ChoiceChip key={o} selected={value === o} onClick={() => onChange(value === o ? null : o)} disabled={disabled}>
            {o}
          </ChoiceChip>
        ))}
      </div>
    );
  }

  if (q.type === "MultipleSelect") {
    const selected = new Set((value ?? "").split(",").map((s) => s.trim()).filter(Boolean));
    return (
      <div className="grid gap-2" role="group">
        {q.options.map((o) => {
          const on = selected.has(o.key);
          return (
            <OptionRow key={o.key} letter={o.key} text={o.text} selected={on} square disabled={disabled}
              onClick={() => {
                const next = new Set(selected);
                if (on) next.delete(o.key); else next.add(o.key);
                onChange(next.size ? [...next].sort().join(",") : null);
              }} />
          );
        })}
      </div>
    );
  }

  if (q.options.length > 0) {
    return (
      <div className="grid gap-2" role="radiogroup">
        {q.options.map((o) => (
          <OptionRow key={o.key} letter={o.key} text={o.text} selected={value === o.key} disabled={disabled}
            onClick={() => onChange(value === o.key ? null : o.key)} />
        ))}
      </div>
    );
  }

  if (q.type === "WritingTask" || q.type === "SpeakingPrompt") {
    const m = meta(q);
    const words = countWords(value);
    return (
      <div className="space-y-1.5">
        <Textarea
          value={value ?? ""}
          onChange={(e) => onChange(e.target.value || null)}
          disabled={disabled}
          rows={8}
          className="min-h-48 rounded-xl bg-card text-base leading-relaxed"
          placeholder="Viết câu trả lời của bạn ở đây…"
        />
        <p className={cn("text-right text-xs", m.minWords && words < m.minWords ? "text-muted-foreground" : "text-success")}>
          {words} từ{m.minWords ? ` / tối thiểu ${m.minWords}` : ""}
        </p>
      </div>
    );
  }

  const m = meta(q);
  const words = countWords(value);
  const over = m.maxWords !== undefined && words > m.maxWords;
  return (
    <div className="space-y-1">
      <Input
        value={value ?? ""}
        onChange={(e) => onChange(e.target.value || null)}
        disabled={disabled}
        autoComplete="off"
        autoCapitalize="off"
        spellCheck={false}
        aria-invalid={over || undefined}
        className="max-w-sm"
        placeholder="Nhập câu trả lời"
      />
      {m.maxWords !== undefined && (
        <p className={cn("text-xs", over ? "text-destructive" : "text-muted-foreground")}>
          {over ? `Quá giới hạn: tối đa ${m.maxWords} từ` : `Tối đa ${m.maxWords} từ`}
        </p>
      )}
    </div>
  );
}

function OptionRow({ letter, text, selected, onClick, disabled, square }: { letter: string; text: string; selected: boolean; onClick: () => void; disabled?: boolean; square?: boolean }) {
  return (
    <button
      type="button"
      role={square ? "checkbox" : "radio"}
      aria-checked={selected}
      disabled={disabled}
      onClick={onClick}
      className={cn(
        "flex min-h-12 w-full items-center gap-3 rounded-xl border px-3.5 py-2.5 text-left text-[15px] transition-colors",
        selected ? "border-primary bg-primary-soft text-foreground" : "border-border bg-card hover:border-primary/40 hover:bg-muted/50",
        disabled && "pointer-events-none opacity-60",
      )}
    >
      <span className={cn("grid size-7 shrink-0 place-items-center border text-sm font-semibold", square ? "rounded-md" : "rounded-full",
        selected ? "border-primary bg-primary text-primary-foreground" : "border-border text-muted-foreground")}>
        {selected && square ? <Check className="size-4" /> : letter}
      </span>
      <span>{text}</span>
    </button>
  );
}

export function ChoiceChip({ selected, onClick, children, disabled }: { selected: boolean; onClick: () => void; children: React.ReactNode; disabled?: boolean }) {
  return (
    <button
      type="button"
      role="radio"
      aria-checked={selected}
      onClick={onClick}
      disabled={disabled}
      className={cn(
        "h-11 rounded-xl border px-4 text-sm font-semibold transition-colors",
        selected ? "border-primary bg-primary text-primary-foreground" : "border-border bg-card hover:border-primary/40",
      )}
    >
      {children}
    </button>
  );
}
