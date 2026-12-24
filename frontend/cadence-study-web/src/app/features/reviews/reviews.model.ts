export interface DailyQueueItemResponse {
  id: string;
  studyPlanId: string;
  title: string;
  summary: string;
  orderIndex: number;
  repetitions: number;
  intervalDays: number;
  easeFactor: number;
  nextReviewDate: string;
  lastReviewedAt: string | null;
}

export interface GetDailyQueueResponse {
  studyPlanId: string;
  planTitle: string;
  targetDeadline: string;
  dailyReviewCap: number;
  totalDueCount: number;
  deferredCount: number;
  items: DailyQueueItemResponse[];
}

export interface GenerateTopicQuizRequest {
  questionCount?: number | null;
}

export interface QuizQuestionResponse {
  question: string;
  options: string[];
  correctOptionIndex: number;
  explanation: string;
}

export interface GenerateTopicQuizResponse {
  topicId: string;
  topicTitle: string;
  questions: QuizQuestionResponse[];
}

export interface SubmitReviewRequest {
  qualityScore: number;
}

export interface SubmitReviewResponse {
  topicId: string;
  studyPlanId: string;
  reviewLogId: string;
  qualityScore: number;
  repetitions: number;
  intervalDays: number;
  easeFactor: number;
  nextReviewDate: string;
  reviewedAt: string;
  wasClampedToDeadline: boolean;
}
