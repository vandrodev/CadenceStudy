import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import {
  GenerateTopicQuizRequest,
  GenerateTopicQuizResponse,
  GetDailyQueueResponse,
  SubmitReviewRequest,
  SubmitReviewResponse,
} from './reviews.model';

@Injectable({
  providedIn: 'root',
})
export class ReviewsService {
  private readonly http = inject(HttpClient);
  private readonly apiBaseUrl = environment.apiBaseUrl;

  getDailyQueue(planId: string): Observable<GetDailyQueueResponse> {
    return this.http.get<GetDailyQueueResponse>(
      `${this.apiBaseUrl}/api/study-plans/${planId}/daily-queue`
    );
  }

  generateTopicQuiz(
    topicId: string,
    questionCount?: number
  ): Observable<GenerateTopicQuizResponse> {
    const body: GenerateTopicQuizRequest = questionCount ? { questionCount } : {};
    return this.http.post<GenerateTopicQuizResponse>(
      `${this.apiBaseUrl}/api/study-topics/${topicId}/quiz`,
      body
    );
  }

  submitReview(topicId: string, qualityScore: number): Observable<SubmitReviewResponse> {
    const body: SubmitReviewRequest = { qualityScore };
    return this.http.post<SubmitReviewResponse>(
      `${this.apiBaseUrl}/api/study-topics/${topicId}/reviews`,
      body
    );
  }
}
