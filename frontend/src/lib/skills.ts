import {
  BookOpen, BookText, Headphones, Languages, Mic, PenLine, Puzzle, Target, type LucideIcon,
} from "lucide-react";
import type { Skill } from "@/lib/api/types";

interface SkillMeta {
  label: string;
  labelVi: string;
  icon: LucideIcon;
  /** Tailwind classes using the fixed skill colour tokens. */
  text: string;
  bg: string;
  soft: string;
  bar: string;
  hex: string; // for charts
}

export const SKILLS: Record<Skill, SkillMeta> = {
  Listening: { label: "Listening", labelVi: "Nghe", icon: Headphones, text: "text-listening", bg: "bg-listening", soft: "bg-listening/10", bar: "bg-listening", hex: "var(--skill-listening)" },
  Reading: { label: "Reading", labelVi: "Đọc", icon: BookOpen, text: "text-reading", bg: "bg-reading", soft: "bg-reading/10", bar: "bg-reading", hex: "var(--skill-reading)" },
  Writing: { label: "Writing", labelVi: "Viết", icon: PenLine, text: "text-writing", bg: "bg-writing", soft: "bg-writing/10", bar: "bg-writing", hex: "var(--skill-writing)" },
  Speaking: { label: "Speaking", labelVi: "Nói", icon: Mic, text: "text-speaking", bg: "bg-speaking", soft: "bg-speaking/10", bar: "bg-speaking", hex: "var(--skill-speaking)" },
  Vocabulary: { label: "Vocabulary", labelVi: "Từ vựng", icon: Languages, text: "text-vocabulary", bg: "bg-vocabulary", soft: "bg-vocabulary/10", bar: "bg-vocabulary", hex: "var(--skill-vocabulary)" },
  Grammar: { label: "Grammar", labelVi: "Ngữ pháp", icon: Puzzle, text: "text-grammar", bg: "bg-grammar", soft: "bg-grammar/10", bar: "bg-grammar", hex: "var(--skill-grammar)" },
  Pronunciation: { label: "Pronunciation", labelVi: "Phát âm", icon: Mic, text: "text-speaking", bg: "bg-speaking", soft: "bg-speaking/10", bar: "bg-speaking", hex: "var(--skill-speaking)" },
  Strategy: { label: "Strategy", labelVi: "Chiến lược", icon: Target, text: "text-primary", bg: "bg-primary", soft: "bg-primary/10", bar: "bg-primary", hex: "var(--primary)" },
};

export const CORE_SKILLS: Skill[] = ["Listening", "Reading", "Writing", "Speaking"];

export const fallbackSkillIcon = BookText;

export function formatBand(b: number | null | undefined) {
  if (b === null || b === undefined) return "—";
  return b.toFixed(1);
}
