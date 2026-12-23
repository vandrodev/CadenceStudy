# 02 - MVP Vertical Slices & Frontend Flows: CadenceStudy
- BYOK Optional Headers: `X-Ai-Api-Key`, `X-Ai-Base-Url`, `X-Ai-Model` (fallback to `MockAiStudyProvider` when absent).
- Backend Slices:
  1. `POST /api/study-plans` (`Features/StudyPlans/CreateStudyPlan`)
  2. `GET /api/study-plans` (`Features/StudyPlans/ListStudyPlans`)
  3. `GET /api/study-plans/{planId}/daily-queue` (`Features/Reviews/GetDailyQueue`)
  4. `POST /api/study-topics/{topicId}/quiz` (`Features/Reviews/GenerateTopicQuiz`)
  5. `POST /api/study-topics/{topicId}/reviews` (`Features/Reviews/SubmitReview`)
- Frontend Screens (Angular): Dashboard (`/`), Create Plan (`/plans/new`), Review Session (`/plans/:planId/review`) + BYOK Settings panel.
