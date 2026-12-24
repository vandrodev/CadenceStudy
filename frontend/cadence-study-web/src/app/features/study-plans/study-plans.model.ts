export interface StudyPlanSummaryResponse {
  id: string;
  title: string;
  subjectPrompt: string;
  targetDeadline: string;
  dailyReviewCap: number;
  createdAt: string;
  totalTopics: number;
  dueTodayCount: number;
}

export interface ListStudyPlansResponse {
  items: StudyPlanSummaryResponse[];
}

export interface ManualTopicRequest {
  title: string;
  summary: string;
}

export interface CreateStudyPlanRequest {
  title: string;
  subjectPrompt: string;
  targetDeadline: string;
  dailyReviewCap: number;
  maxTopics: number;
  manualTopics?: ManualTopicRequest[] | null;
}

export interface CreatedStudyTopicResponse {
  id: string;
  title: string;
  summary: string;
  orderIndex: number;
  repetitions: number;
  intervalDays: number;
  easeFactor: number;
  nextReviewDate: string;
}

export interface CreateStudyPlanResponse {
  id: string;
  title: string;
  subjectPrompt: string;
  targetDeadline: string;
  dailyReviewCap: number;
  createdAt: string;
  topics: CreatedStudyTopicResponse[];
}
