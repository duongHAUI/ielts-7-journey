import { api } from "./client";
import type { Paged } from "./types";

export type VocabStatus = "Learning" | "Reviewing" | "Mastered";
export type VocabRating = "Again" | "Hard" | "Good" | "Easy";

export interface WordState { status: VocabStatus; dueAt: string; intervalDays: number; repetitions: number; lapses: number; isFavorite: boolean; correctCount: number; wrongCount: number; firstLearnedAt: string | null; lastReviewedAt: string | null }
export interface Word {
  id: string; word: string; phonetic: string | null; partOfSpeech: string; meaningVi: string; meaningEn: string | null; level: string; category: string;
  topic: string; isAcademic: boolean; isPersonal: boolean; collocations: string[]; synonyms: string[]; antonyms: string[];
  examples: { sentence: string; translationVi: string | null }[]; state: WordState | null;
}
export interface ReviewCard { word: Word; isNew: boolean; intervals: Record<VocabRating, string> }
export interface DayCount { date: string; reviews: number; newWords: number }
export interface VocabSummary { totalWords: number; learned: number; mastered: number; dueNow: number; newToday: number; dailyNewGoal: number; reviewedToday: number; streak: number; favorites: number; last14Days: DayCount[] }
export interface Facet { value: string; label: string; count: number; learned: number }
export interface VocabFacets { categories: Facet[]; topics: Facet[] }
export interface WeakWord { id: string; word: string; meaningVi: string; wrongCount: number; lapses: number; status: VocabStatus; dueAt: string }
export interface VocabStats {
  learning: number; reviewing: number; mastered: number; due: number; retentionRate30d: number | null; reviews30d: number;
  frequentlyWrong: WeakWord[]; daily30: DayCount[]; weekly12: { weekStart: string; reviews: number; newWords: number }[];
  recentQuizzes: { id: string; mode: string; total: number; correct: number; createdAt: string }[];
}
export type QuizMode = "mixed" | "meaning" | "word" | "fill-blank" | "listen" | "match" | "scramble" | "collocation";
export type QuizSource = "learned" | "due" | "weak" | "favorites" | "topic";
export interface QuizQuestion { id: string; type: Exclude<QuizMode, "mixed">; prompt: string; options: string[]; audioText: string | null; letters: string[]; left: string[]; right: string[] }
export interface QuizStart { attemptId: string; mode: QuizMode; questions: QuizQuestion[] }
export interface QuizResult {
  attemptId: string; total: number; correct: number; score: number;
  items: { questionId: string; type: string; prompt: string; correct: boolean; given: string | null; answer: string; explanation: string }[];
  wordsToReview: Word[];
}
export interface WordFilter { search?: string; category?: string; topic?: string; status?: string; page?: number; pageSize?: number }

const qs = (o: object) => {
  const p = new URLSearchParams();
  for (const [k, v] of Object.entries(o)) if (v !== undefined && v !== null && v !== "") p.set(k, String(v));
  const s = p.toString();
  return s ? `?${s}` : "";
};

export const vocabApi = {
  summary: () => api.get<VocabSummary>("/vocabulary/summary"),
  facets: () => api.get<VocabFacets>("/vocabulary/facets"),
  stats: () => api.get<VocabStats>("/vocabulary/stats"),
  words: (f: WordFilter) => api.get<Paged<Word>>(`/vocabulary/words${qs(f)}`),
  get: (id: string) => api.get<Word>(`/vocabulary/words/${id}`),
  lookup: (q: string) => api.get<Word | undefined>(`/vocabulary/lookup${qs({ q })}`),
  learn: (id: string) => api.post<Word>(`/vocabulary/words/${id}/learn`),
  favorite: (id: string, favorite: boolean) => api.put<Word>(`/vocabulary/words/${id}/favorite`, { favorite }),
  addPersonal: (b: { word: string; partOfSpeech: string; meaningVi: string; meaningEn?: string; example?: string }) => api.post<Word>("/vocabulary/words", b),
  deletePersonal: (id: string) => api.delete<void>(`/vocabulary/words/${id}`),
  queue: (f: { topic?: string; category?: string; limit?: number }) => api.get<ReviewCard[]>(`/vocabulary/review/queue${qs(f)}`),
  review: (b: { itemId: string; rating: VocabRating; elapsedSeconds: number }) => api.post<ReviewCard>("/vocabulary/review", b),
  startQuiz: (b: { mode: QuizMode; source: QuizSource; topic?: string; category?: string; count: number }) => api.post<QuizStart>("/vocabulary/quiz", b),
  submitQuiz: (id: string, b: { answers: Record<string, string | null>; elapsedSeconds: number }) => api.post<QuizResult>(`/vocabulary/quiz/${id}/submit`, b),
};

export const TOPIC_LABEL: Record<string, string> = {
  "daily-life": "Daily life", education: "Education", environment: "Environment", technology: "Technology", health: "Health",
  society: "Society", work: "Work", business: "Business", travel: "Travel", culture: "Culture", government: "Government",
  science: "Science", crime: "Crime", globalization: "Globalization", personal: "Sổ tay cá nhân",
};

export const STATUS_LABEL: Record<VocabStatus, string> = { Learning: "Đang học", Reviewing: "Đang ôn", Mastered: "Đã thuộc" };

/** Pronounce with the browser's speech synthesis (labelled as machine voice in the UI). */
export function speak(text: string, rate = 0.9) {
  if (typeof window === "undefined" || !("speechSynthesis" in window)) return false;
  const synth = window.speechSynthesis;
  synth.cancel();
  const u = new SpeechSynthesisUtterance(text);
  u.lang = "en-GB";
  u.rate = rate;
  const v = synth.getVoices().find((x) => /en-GB/i.test(x.lang)) ?? synth.getVoices().find((x) => x.lang.startsWith("en"));
  if (v) u.voice = v;
  synth.speak(u);
  return true;
}
