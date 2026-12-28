import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../../environments/environment';

export interface StudyPlanSummary {
  id: string;
  title: string;
  subject: string;
  goal: string;
  dailyMinutes: number;
  conceptCount: number;
  masteredCount: number;
  dueReviewCount: number;
  createdAt: string;
  updatedAt: string;
}

export interface ListStudyPlansResponse {
  items: StudyPlanSummary[];
}

export interface StudyConceptDetail {
  id: string;
  title: string;
  description: string;
  orderIndex: number;
  estimatedMinutes: number;
  prerequisiteConceptIds: string[];
  masteryProbability: number;
  isMastered: boolean;
  repetitions: number;
  intervalDays: number;
  easeFactor: number;
  nextReviewDate: string | null;
  lastReviewedAt: string | null;
  hasLesson: boolean;
  lessonVersion: number | null;
}

export interface StudyPlanDetail {
  id: string;
  title: string;
  subject: string;
  goal: string;
  dailyMinutes: number;
  createdAt: string;
  updatedAt: string;
  concepts: StudyConceptDetail[];
}

export interface CreateStudyPlanPayload {
  subject: string;
  goal: string;
  dailyMinutes: number;
  title?: string | null;
}

export interface UpdateStudyConceptPayload {
  id?: string | null;
  title: string;
  description: string;
  orderIndex: number;
  estimatedMinutes: number;
  prerequisiteConceptIds: string[];
}

export interface UpdateStudyPlanPayload {
  title: string;
  goal: string;
  dailyMinutes: number;
  concepts: UpdateStudyConceptPayload[];
}

@Injectable({ providedIn: 'root' })
export class StudyPlansService {
  private readonly http = inject(HttpClient);
  private readonly apiBase = environment.apiBaseUrl;

  list(): Promise<ListStudyPlansResponse> {
    return firstValueFrom(
      this.http.get<ListStudyPlansResponse>(`${this.apiBase}/api/study-plans`)
    );
  }

  getById(planId: string): Promise<StudyPlanDetail> {
    return firstValueFrom(
      this.http.get<StudyPlanDetail>(`${this.apiBase}/api/study-plans/${planId}`)
    );
  }

  create(payload: CreateStudyPlanPayload): Promise<StudyPlanDetail> {
    return firstValueFrom(
      this.http.post<StudyPlanDetail>(`${this.apiBase}/api/study-plans`, payload)
    );
  }

  update(planId: string, payload: UpdateStudyPlanPayload): Promise<StudyPlanDetail> {
    return firstValueFrom(
      this.http.put<StudyPlanDetail>(`${this.apiBase}/api/study-plans/${planId}`, payload)
    );
  }

  delete(planId: string): Promise<void> {
    return firstValueFrom(
      this.http.delete<void>(`${this.apiBase}/api/study-plans/${planId}`)
    );
  }
}
