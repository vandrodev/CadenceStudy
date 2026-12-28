import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../../environments/environment';

export interface ConceptLesson {
  id: string;
  studyConceptId: string;
  version: number;
  explanation: string;
  example: string;
  commonMistakes: string[];
  summary: string;
  modelUsed: string;
  generatedAt: string;
}

export interface QuizQuestionItem {
  id: string;
  orderIndex: number;
  questionText: string;
  options: string[];
  relatedSection: string;
}

export interface GenerateConceptQuizResponse {
  quizSessionId: string;
  studyConceptId: string;
  conceptLessonId: string;
  lessonVersion: number;
  status: string;
  createdAt: string;
  questions: QuizQuestionItem[];
}

export interface SubmitQuizAnswerPayload {
  quizQuestionId: string;
  selectedOptionIndex?: number | null;
  dontKnow?: boolean;
  contested?: boolean;
  contestedReason?: string | null;
}

export interface SubmitQuizAnswerResponse {
  quizSessionId: string;
  quizQuestionId: string;
  outcome: 'Correct' | 'Incorrect' | 'DontKnow' | 'Contested';
  isCorrect: boolean;
  previousMastery: number;
  newMastery: number;
  isMastered: boolean;
  correctOptionIndex: number | null;
  explanation: string | null;
  relatedSection: string | null;
  relatedExcerpt: string | null;
}

export interface CompleteQuizSessionResponse {
  quizSessionId: string;
  status: string;
  schedulingUpdated: boolean;
  masteryProbability: number;
  derivedQualityScore: number | null;
  isMastered: boolean;
  repetitions: number;
  intervalDays: number;
  easeFactor: number;
  nextReviewDate: string | null;
  totalQuestions: number;
  correctCount: number;
  incorrectCount: number;
  dontKnowCount: number;
  contestedCount: number;
  completedAt: string;
}

@Injectable({ providedIn: 'root' })
export class LearningService {
  private readonly http = inject(HttpClient);
  private readonly apiBase = environment.apiBaseUrl;

  getLesson(conceptId: string): Promise<ConceptLesson> {
    return firstValueFrom(
      this.http.get<ConceptLesson>(`${this.apiBase}/api/concepts/${conceptId}/lesson`)
    );
  }

  generateLesson(conceptId: string, regenerate = false): Promise<ConceptLesson> {
    return firstValueFrom(
      this.http.post<ConceptLesson>(`${this.apiBase}/api/concepts/${conceptId}/lesson`, {
        regenerate,
      })
    );
  }

  generateQuiz(conceptId: string, questionCount = 3): Promise<GenerateConceptQuizResponse> {
    return firstValueFrom(
      this.http.post<GenerateConceptQuizResponse>(
        `${this.apiBase}/api/concepts/${conceptId}/quiz`,
        { questionCount }
      )
    );
  }

  submitAnswer(
    conceptId: string,
    quizSessionId: string,
    payload: SubmitQuizAnswerPayload
  ): Promise<SubmitQuizAnswerResponse> {
    return firstValueFrom(
      this.http.post<SubmitQuizAnswerResponse>(
        `${this.apiBase}/api/concepts/${conceptId}/quiz/${quizSessionId}/answers`,
        payload
      )
    );
  }

  completeQuiz(
    conceptId: string,
    quizSessionId: string
  ): Promise<CompleteQuizSessionResponse> {
    return firstValueFrom(
      this.http.post<CompleteQuizSessionResponse>(
        `${this.apiBase}/api/concepts/${conceptId}/quiz/${quizSessionId}/complete`,
        {}
      )
    );
  }
}
