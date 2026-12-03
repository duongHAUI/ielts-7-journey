import { api } from "./client";
import type { LessonRef } from "./learning";
import type { Paged } from "./types";

export type WritingTaskType = "Task1" | "Task2" | "Sentences" | "Paragraph";
export type WritingStatus = "Draft" | "Submitted" | "Evaluating" | "Evaluated" | "Failed";
export type RevisionSource = "Autosave" | "Manual" | "Submit" | "SentenceRevision";
export type CorrectionKind = "Error" | "Unnatural" | "Advanced" | "Style";
export type Severity = "Minor" | "Moderate" | "Major";

export interface Prompt {
  id: string; slug: string; taskType: WritingTaskType; level: string; title: string; promptText: string; visualJson: string | null; topic: string;
  difficulty: "Easy" | "Medium" | "Hard"; minWords: number; suggestedMinutes: number; guidance: string[]; usefulPhrases: string[]; attempts: number; bestBand: number | null;
}
export interface Revision { id: string; versionNumber: number; source: RevisionSource; wordCount: number; note: string | null; createdAt: string; text: string | null }
export interface Correction {
  id: string; sentenceIndex: number; original: string; suggested: string; category: string; kind: CorrectionKind; severity: Severity;
  explanation: string; whyBetter: string; studyTopic: string | null; tag: string | null; isResolved: boolean; learnerRewrite: string | null;
}
export interface Evaluation {
  id: string; revisionId: string; revisionVersion: number; provider: string; model: string; isDemo: boolean; createdAt: string;
  overallBand: number; taskScore: number; coherenceCohesion: number; lexicalResource: number; grammar: number; taskCriterionName: string;
  summary: string; strengths: string[]; weaknesses: string[]; taskIssues: string[]; structureIssues: string[]; improvements: string[];
  vocabularyJson: string; grammarJson: string; structureJson: string; planJson: string; corrections: Correction[]; recommendedLessons: LessonRef[]; language: string;
}
export interface Submission {
  id: string; promptId: string | null; taskType: WritingTaskType; promptText: string; visualJson: string | null; title: string; minWords: number; suggestedMinutes: number;
  guidance: string[]; usefulPhrases: string[]; currentText: string; wordCount: number; status: WritingStatus; submittedAt: string | null; timeSpentSeconds: number;
  updatedAt: string; revisions: Revision[]; latestEvaluation: Evaluation | null;
  evaluationHistory: { id: string; revisionVersion: number; overallBand: number; isDemo: boolean; createdAt: string }[]; aiConfigured: boolean; demoAllowed: boolean;
}
export interface SubmissionListItem { id: string; title: string; taskType: WritingTaskType; status: WritingStatus; wordCount: number; latestBand: number | null; latestIsDemo: boolean; versions: number; updatedAt: string; openMajorCorrections: number }
export interface BandPoint { date: string; overall: number; task: number; coherence: number; lexical: number; grammar: number; isDemo: boolean; submissionId: string }
export interface WritingDashboard {
  totalSubmissions: number; evaluated: number; latestBand: number | null; latestIsDemo: boolean; targetBand: number;
  averageCriteria: Record<"task" | "coherence" | "lexical" | "grammar", number | null>; trend: BandPoint[];
  frequentErrors: { key: string; label: string; count: number }[]; recent: SubmissionListItem[]; needsWork: SubmissionListItem[];
  aiConfigured: boolean; demoAllowed: boolean; recommendedLevel: string;
}
export interface TutorMessage { id: string; role: "user" | "assistant"; content: string; sentence: string | null; isDemo: boolean; createdAt: string }

export const writingApi = {
  prompts: (level?: string) => api.get<Prompt[]>(`/writing/prompts${level ? `?level=${level}` : ""}`),
  dashboard: () => api.get<WritingDashboard>("/writing/dashboard"),
  history: (page = 1) => api.get<Paged<SubmissionListItem>>(`/writing/history?page=${page}&pageSize=20`),
  create: (b: { promptId?: string; taskType?: WritingTaskType; customPrompt?: string }) => api.post<Submission>("/writing/submissions", b),
  get: (id: string) => api.get<Submission>(`/writing/submissions/${id}`),
  save: (id: string, b: { text: string; mode: "autosave" | "manual"; note?: string; elapsedSeconds: number }) => api.put<Submission>(`/writing/submissions/${id}/text`, b),
  revision: (id: string, revId: string) => api.get<Revision>(`/writing/submissions/${id}/revisions/${revId}`),
  evaluate: (id: string) => api.post<Submission>(`/writing/submissions/${id}/evaluate`, undefined, { timeoutMs: 180_000 }),
  rewrite: (id: string, correctionId: string, text: string) => api.post<Correction>(`/writing/submissions/${id}/corrections/${correctionId}/rewrite`, { text }),
  tutor: (id: string) => api.get<TutorMessage[]>(`/writing/submissions/${id}/tutor`),
  ask: (id: string, b: { question: string; sentence?: string }) => api.post<TutorMessage>(`/writing/submissions/${id}/tutor`, b, { timeoutMs: 90_000 }),
  remove: (id: string) => api.delete<void>(`/writing/submissions/${id}`),
};

export const TASK_LABEL: Record<WritingTaskType, string> = { Task1: "IELTS Task 1", Task2: "IELTS Task 2", Sentences: "Viết câu", Paragraph: "Đoạn văn" };

export function countWords(s: string) {
  return (s.match(/[A-Za-zÀ-ỹ0-9]+(?:['’-][A-Za-zÀ-ỹ0-9]+)*/g) ?? []).length;
}

/** Word-level diff (LCS) for comparing two versions. */
export function diffWords(a: string, b: string): { text: string; type: "same" | "add" | "del" }[] {
  const x = a.split(/(\s+)/), y = b.split(/(\s+)/);
  const n = x.length, m = y.length;
  if (n * m > 4_000_000) return [{ text: a, type: "del" }, { text: b, type: "add" }];
  const dp = Array.from({ length: n + 1 }, () => new Uint16Array(m + 1));
  for (let i = n - 1; i >= 0; i--) for (let j = m - 1; j >= 0; j--) dp[i][j] = x[i] === y[j] ? dp[i + 1][j + 1] + 1 : Math.max(dp[i + 1][j], dp[i][j + 1]);
  const out: { text: string; type: "same" | "add" | "del" }[] = [];
  let i = 0, j = 0;
  const push = (text: string, type: "same" | "add" | "del") => { const last = out[out.length - 1]; if (last?.type === type) last.text += text; else out.push({ text, type }); };
  while (i < n && j < m) {
    if (x[i] === y[j]) { push(x[i], "same"); i++; j++; }
    else if (dp[i + 1][j] >= dp[i][j + 1]) { push(x[i++], "del"); }
    else push(y[j++], "add");
  }
  while (i < n) push(x[i++], "del");
  while (j < m) push(y[j++], "add");
  return out;
}
