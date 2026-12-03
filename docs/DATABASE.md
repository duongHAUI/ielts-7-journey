# Database (PostgreSQL · EF Core)

Migrations: `backend/src/Ielts.Infrastructure/Persistence/Migrations` (áp dụng tự động khi khởi động nếu `Database:MigrateOnStartup=true`).
Quy ước: khóa chính Guid v7 sinh phía client, timestamp UTC (`CreatedAt/UpdatedAt` tự gán), enum lưu chuỗi, dữ liệu người dùng cascade khi xóa tài khoản, kết quả lưu lịch sử (append-only).

| Nhóm | Bảng | Ghi chú |
|---|---|---|
| Users | AspNetUsers (Identity), UserProfiles, UserPreferences | Preferences: timezone, ngôn ngữ giải thích, nhắc học, mục tiêu tuần, `DailyNewWords` |
| Learning | LearningStages, LearningModules, Lessons, LessonContents, LessonProgress, UserRoadmaps, DailyStudyPlans, DailyStudyTasks, StudySessions | Roadmap versioned; plan duy nhất theo (UserId, Date) |
| Vocabulary | VocabularyItems (+synonyms, antonyms, IsAcademic, OwnerUserId), VocabularyExamples, UserVocabulary (SRS state, favorite, counters), VocabularyReviews (rating, source), VocabularyQuizAttempts (answer key jsonb) | Unique (Word, PartOfSpeech, OwnerUserId) NULLS NOT DISTINCT |
| Tests | Tests (+Level, Format, ScoringConfigJson), TestSections, Questions (+Evidence, Tags), QuestionOptions, TestAttempts (+Mode), TestAnswers, TestResults | Dùng chung cho Placement / Listening / Reading / Mock |
| Writing | WritingPrompts, WritingSubmissions, WritingRevisions, WritingEvaluations, WritingCorrections | PHASE 2 |
| Speaking | SpeakingQuestions, SpeakingSessions, SpeakingTurns, SpeakingTranscripts, SpeakingEvaluations | PHASE 3 |
| Analytics | SkillAssessments, LearningEvents, UserWeaknesses, Recommendations | |
