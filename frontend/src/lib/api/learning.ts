import { api } from "./client";
import type { EnglishLevel, ProgressStatus, Skill } from "./types";

// ---------- Tests (shared by placement & mock tests) ----------
export type TestCategory = "Placement" | "Listening" | "Reading" | "Writing" | "Speaking" | "Full" | "Practice";
export type QuestionType =
  | "MultipleChoice" | "MultipleSelect" | "TrueFalseNotGiven" | "YesNoNotGiven" | "MatchingHeadings" | "MatchingInformation"
  | "Matching" | "SentenceCompletion" | "FormCompletion" | "NoteCompletion" | "ShortAnswer" | "TableCompletion" | "MapLabelling"
  | "MatchingFeatures" | "MatchingSentenceEndings" | "SummaryCompletion" | "WritingTask" | "SpeakingPrompt";
export type AttemptMode = "Practice" | "Exam";
export type AttemptStatus = "InProgress" | "Submitted" | "Abandoned";
export type Difficulty = "Easy" | "Medium" | "Hard";

export interface OptionDto { key: string; text: string }
export interface QuestionDto { id: string; number: number; type: QuestionType; groupInstruction: string | null; prompt: string; options: OptionDto[]; metaJson: string; sectionId: string }
export interface SectionDto {
  id: string; order: number; skill: Skill; title: string; instructions: string; passage: string | null;
  audioUrl: string | null; speechScript: string | null; durationMinutes: number | null; questions: QuestionDto[];
}
export interface TestDetail {
  id: string; slug: string; title: string; description: string; category: TestCategory; difficulty: Difficulty; level: string;
  durationMinutes: number; isSeed: boolean; sections: SectionDto[];
}
export interface AnswerState { questionId: string; value: string | null; isFlagged: boolean }
export interface Attempt {
  id: string; testId: string; status: AttemptStatus; mode: AttemptMode; startedAt: string; expiresAt: string | null; remainingSeconds: number | null;
  currentQuestionId: string | null; answers: AnswerState[];
}
export interface SkillScore { skill: Skill; correct: number; total: number; percent: number; band: number | null }
export interface WeaknessItem { tag: string; label: string; wrong: number; total: number }
export interface LessonRef { id: string; slug: string; title: string; skill: Skill; estimatedMinutes: number; reason: string | null }
export interface QuestionReview {
  questionId: string; number: number; skill: Skill; sectionTitle: string; type: QuestionType; prompt: string; options: OptionDto[];
  yourAnswer: string | null; acceptedAnswers: string[]; isCorrect: boolean | null; explanation: string; evidence: string | null; sectionId: string; tags: string[];
}
export interface SectionResult { sectionId: string; order: number; skill: Skill; title: string; correct: number; total: number; passage: string | null }
export interface PendingSection { skill: Skill; title: string; status: string; link: string | null }
export interface TestResult {
  attemptId: string; testId: string; testTitle: string; category: TestCategory; level: string; mode: AttemptMode; submittedAt: string | null; durationSeconds: number;
  recommendedSeconds: number; readingWordsPerMinute: number | null; sections: SectionResult[];
  correct: number; incorrect: number; unanswered: number; totalAutoScored: number; overallBand: number | null;
  skills: SkillScore[]; weaknesses: WeaknessItem[]; recommendedLessons: LessonRef[]; pending: PendingSection[];
  review: QuestionReview[]; transcripts: Record<string, string>;
}
export interface TestSummary {
  id: string; slug: string; title: string; description: string; category: TestCategory; difficulty: Difficulty; level: string; format: string;
  durationMinutes: number; questionCount: number; skills: Skill[]; topics: string[]; isSeed: boolean;
  lastAttempt: { id: string; status: AttemptStatus; overallBand: number | null; startedAt: string; submittedAt: string | null } | null;
  inProgressAttemptId: string | null;
}

export const testsApi = {
  list: (category?: TestCategory, level?: string) => api.get<TestSummary[]>(`/tests?${new URLSearchParams(Object.entries({ category: category ?? "", level: level ?? "" }).filter(([, v]) => v)).toString()}`),
  get: (id: string) => api.get<TestDetail>(`/tests/${id}`),
  start: (id: string, mode: AttemptMode = "Exam") => api.post<Attempt>(`/tests/${id}/attempts?mode=${mode}`),
  attempt: (id: string) => api.get<Attempt>(`/tests/attempts/${id}`),
  save: (id: string, body: { answers: { questionId: string; value?: string | null; isFlagged?: boolean }[]; currentQuestionId?: string; elapsedSeconds?: number }) =>
    api.put<Attempt>(`/tests/attempts/${id}/answers`, body),
  submit: (id: string) => api.post<TestResult>(`/tests/attempts/${id}/submit`, undefined, { timeoutMs: 60_000 }),
  abandon: (id: string) => api.post<void>(`/tests/attempts/${id}/abandon`),
  result: (id: string) => api.get<TestResult>(`/tests/attempts/${id}/result`),
  practice: (skill: "Listening" | "Reading") => api.get<PracticeSummary>(`/tests/practice/${skill}/summary`),
};

export interface TypePerformance { type: QuestionType; correct: number; total: number; percent: number }
export interface PracticeHistoryItem { attemptId: string; testId: string; title: string; level: string; mode: AttemptMode; submittedAt: string; correct: number; total: number; percent: number; band: number | null; durationSeconds: number }
export interface PracticeSummary {
  skill: Skill; availableTests: number; completedTests: number; attempts: number; practiceMinutes: number;
  latest: PracticeHistoryItem | null; latestBand: number | null; bestPercent: number | null; averageAccuracy: number | null; averageReadingWpm: number | null;
  parts: { part: string; correct: number; total: number; percent: number }[]; questionTypes: TypePerformance[]; weakTypes: TypePerformance[]; history: PracticeHistoryItem[];
}

export const QUESTION_TYPE_LABEL: Record<QuestionType, string> = {
  MultipleChoice: "Multiple choice", MultipleSelect: "Multiple select", TrueFalseNotGiven: "True / False / Not Given", YesNoNotGiven: "Yes / No / Not Given",
  MatchingHeadings: "Matching headings", MatchingInformation: "Matching information", Matching: "Matching", SentenceCompletion: "Sentence completion",
  FormCompletion: "Form completion", NoteCompletion: "Note completion", ShortAnswer: "Short answer", TableCompletion: "Table completion",
  MapLabelling: "Map labelling", MatchingFeatures: "Matching features", MatchingSentenceEndings: "Matching sentence endings",
  SummaryCompletion: "Summary completion", WritingTask: "Writing task", SpeakingPrompt: "Speaking",
};

// ---------- Onboarding ----------
export interface OnboardingState { step: "profile" | "placement" | "result" | "roadmap" | "done"; completed: boolean; placementTestId: string; placementAttemptId: string | null; placementSubmitted: boolean }
export interface SkillAnalysis { skill: Skill; status: "assessed" | "not-assessed" | "pending"; percent: number | null; label: string; comment: string }
export interface PlacementAnalysis {
  placementCompleted: boolean; level: EnglishLevel; levelLabel: string; cefrApprox: string; summary: string;
  skills: SkillAnalysis[]; strengths: string[]; weaknesses: string[]; knowledgeGaps: string[]; prioritySkills: Skill[];
  estimatedHours: number; estimatedWeeks: number; startStageOrder: number; startStageTitle: string; notes: string[];
}
export interface OnboardingProfileInput {
  selfReportedLevel: EnglishLevel; targetBand: number; examDate: string | null; dailyMinutes: number; studyDaysPerWeek: number;
  weaknesses: string[]; purpose: string | null; timeZone?: string;
}

export const onboardingApi = {
  state: () => api.get<OnboardingState>("/onboarding"),
  saveProfile: (body: OnboardingProfileInput) => api.put<OnboardingState>("/onboarding/profile", body),
  startPlacement: () => api.post<Attempt>("/onboarding/placement/start"),
  skipPlacement: () => api.post<OnboardingState>("/onboarding/placement/skip"),
  analysis: () => api.get<PlacementAnalysis>("/onboarding/analysis"),
};

// ---------- Roadmap / lessons ----------
export type StageState = "Skipped" | "Completed" | "Current" | "Locked";
export type LessonState = "Locked" | "Available" | "InProgress" | "Completed" | "NeedsReview";
export type LessonType = "Theory" | "Practice" | "Quiz" | "Review";

export interface RoadmapLesson { id: string; slug: string; title: string; summary: string; skill: Skill; type: LessonType; estimatedMinutes: number; state: LessonState; bestScore: number | null; isRecommended: boolean }
export interface RoadmapModule { id: string; order: number; title: string; description: string; skill: Skill; lessons: RoadmapLesson[] }
export interface RoadmapStage {
  id: string; order: number; code: string; title: string; subtitle: string; description: string; bandLabel: string; estimatedHours: number;
  goals: string[]; state: StageState; totalLessons: number; completedLessons: number; progressPercent: number; remainingMinutes: number;
  averageScore: number | null; modules: RoadmapModule[];
}
export interface RoadmapInfo {
  id: string; version: number; startStageOrder: number; targetStageOrder: number; prioritySkills: Skill[]; dailyMinutes: number;
  studyDaysPerWeek: number; estimatedHours: number; estimatedWeeks: number; rationale: string; warnings: string[]; confirmed: boolean; createdAt: string;
}
export interface NextLesson { id: string; slug: string; title: string; skill: Skill; estimatedMinutes: number; stageTitle: string; state: LessonState }
export interface Roadmap { roadmap: RoadmapInfo | null; stages: RoadmapStage[]; currentStageOrder: number; overallProgressPercent: number; nextLesson: NextLesson | null }

export type LessonContentKind = "Text" | "Example" | "Tip" | "Vocabulary" | "Audio" | "Passage" | "Quiz";
export interface LessonBlock { id: string; order: number; kind: LessonContentKind; bodyJson: string }
export interface LessonNav { id: string; slug: string; title: string; state: LessonState }
export interface LessonDetail {
  id: string; slug: string; title: string; summary: string; skill: Skill; type: LessonType; difficulty: Difficulty; estimatedMinutes: number;
  passScore: number; tags: string[]; isSeed: boolean; stageTitle: string; stageOrder: number; moduleTitle: string; state: LessonState;
  progress: { status: ProgressStatus; bestScore: number | null; lastScore: number | null; attempts: number; completedAt: string | null } | null;
  blocks: LessonBlock[]; previous: LessonNav | null; next: LessonNav | null;
}
export interface QuizItemResult { key: string; correct: boolean; given: string | null; answers: string[]; explanation: string }
export interface CompleteLessonResult {
  lessonId: string; status: ProgressStatus; score: number; passScore: number; passed: boolean; bestScore: number | null;
  items: QuizItemResult[]; next: LessonNav | null; message: string;
}

export const roadmapApi = {
  get: () => api.get<Roadmap>("/roadmap"),
  generate: (body: { dailyMinutes?: number; studyDaysPerWeek?: number; startStageOrder?: number }) => api.post<RoadmapInfo>("/roadmap/generate", body),
  confirm: () => api.post<RoadmapInfo>("/roadmap/confirm"),
};

export const lessonsApi = {
  get: (idOrSlug: string) => api.get<LessonDetail>(`/lessons/${encodeURIComponent(idOrSlug)}`),
  start: (id: string) => api.post<void>(`/lessons/${id}/start`),
  complete: (body: { lessonId: string; answers: Record<string, string | null>; timeSpentSeconds: number }) =>
    api.post<CompleteLessonResult>("/progress/complete-lesson", body),
};

// ---------- Daily plan / dashboard ----------
export interface DailyTask { id: string; order: number; skill: Skill; title: string; reason: string; minutes: number; status: ProgressStatus; targetType: string; lessonId: string | null; targetUrl: string | null }
export interface DailyPlan { id: string; date: string; totalMinutes: number; completedMinutes: number; completedTasks: number; tasks: DailyTask[] }
export interface SkillOverview { skill: Skill; latestBand: number | null; latestPercent: number | null; latestSource: string | null; assessedAt: string | null; trend: number | null; targetBand: number; nextLesson: NextLesson | null; assessed: boolean }
export interface StreakDay { date: string; minutes: number; studied: boolean }
export interface Streak { current: number; longest: number; weekGoalDays: number; studiedThisWeek: number; days: StreakDay[] }
export interface Weakness { tag: string; label: string; skill: Skill; errorCount: number; status: "Active" | "Improving" | "Resolved"; lastSeenAt: string; lesson: LessonRef | null }
export interface Dashboard {
  displayName: string; targetBand: number; examDate: string | null; daysToExam: number | null; currentLevel: EnglishLevel; currentLevelLabel: string;
  currentStageTitle: string; currentStageOrder: number; overallProgressPercent: number; estimatedOverallBand: number | null; estimatedOverallSource: string | null;
  daysStudied: number; totalMinutes: number; continueLesson: NextLesson | null; skills: SkillOverview[]; todayPlan: DailyPlan;
  weaknesses: Weakness[]; prioritySkills: Skill[]; streak: Streak;
}

export const planApi = {
  today: () => api.get<DailyPlan>("/plan/today"),
  regenerate: () => api.post<DailyPlan>("/plan/today/regenerate"),
  updateTask: (id: string, status: ProgressStatus) => api.patch<DailyPlan>(`/plan/tasks/${id}`, { status }),
};

export const dashboardApi = { get: () => api.get<Dashboard>("/dashboard") };
