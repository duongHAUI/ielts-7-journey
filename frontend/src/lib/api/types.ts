// Shapes returned by the ASP.NET Core API (camelCase JSON, enums as strings).

export type Skill =
  | "Vocabulary" | "Grammar" | "Listening" | "Reading" | "Writing" | "Speaking" | "Pronunciation" | "Strategy";

export type EnglishLevel =
  | "Beginner" | "Elementary" | "PreIntermediate" | "Intermediate" | "UpperIntermediate" | "Advanced" | "Unknown";

export type ExplanationLanguage = "Auto" | "Vietnamese" | "English";

export type ProgressStatus = "NotStarted" | "InProgress" | "Completed" | "NeedsReview";

export interface SessionUser {
  id: string;
  email: string;
  displayName: string;
  onboardingStep: "profile" | "placement" | "result" | "roadmap" | "done";
  onboardingCompleted: boolean;
}

export interface Preferences {
  timeZone: string;
  explanationLanguage: ExplanationLanguage;
  dailyReminder: boolean;
  reminderTime: string | null;
  weeklyGoalDays: number;
}

export interface Profile {
  userId: string;
  email: string;
  displayName: string;
  selfReportedLevel: EnglishLevel;
  assessedLevel: EnglishLevel | null;
  targetBand: number;
  examDate: string | null;
  dailyMinutes: number;
  studyDaysPerWeek: number;
  selfReportedWeaknesses: string[];
  purpose: string | null;
  onboardingStep: SessionUser["onboardingStep"];
  onboardingCompleted: boolean;
  preferences: Preferences;
  createdAt: string;
}

export interface Paged<T> {
  items: T[];
  page: number;
  pageSize: number;
  total: number;
}
