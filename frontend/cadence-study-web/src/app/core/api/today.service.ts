import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../../environments/environment';

export interface TodayQueueItem {
  conceptId: string;
  studyPlanId: string;
  planTitle: string;
  title: string;
  description: string;
  orderIndex: number;
  estimatedDurationMinutes: number;
  isReview: boolean;
  masteryProbability: number;
  isMastered: boolean;
  nextReviewDate: string | null;
  easeFactor: number;
  hasLesson: boolean;
}

export interface TodayQueueResponse {
  date: string;
  planId: string | null;
  dueReviews: TodayQueueItem[];
  newConcepts: TodayQueueItem[];
  totalDueReviewsCount: number;
  deferredReviewsCount: number;
  estimatedTotalMinutes: number;
  remainingDailyMinutes: number;
}

@Injectable({ providedIn: 'root' })
export class TodayService {
  private readonly http = inject(HttpClient);
  private readonly apiBase = environment.apiBaseUrl;

  getTodayQueue(planId?: string): Promise<TodayQueueResponse> {
    let params = new HttpParams();
    if (planId) {
      params = params.set('planId', planId);
    }
    return firstValueFrom(
      this.http.get<TodayQueueResponse>(`${this.apiBase}/api/today`, { params })
    );
  }
}
