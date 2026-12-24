import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import {
  CreateStudyPlanRequest,
  CreateStudyPlanResponse,
  ListStudyPlansResponse,
} from './study-plans.model';

@Injectable({
  providedIn: 'root',
})
export class StudyPlansService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiBaseUrl}/api/study-plans`;

  listStudyPlans(): Observable<ListStudyPlansResponse> {
    return this.http.get<ListStudyPlansResponse>(this.baseUrl);
  }

  createStudyPlan(request: CreateStudyPlanRequest): Observable<CreateStudyPlanResponse> {
    return this.http.post<CreateStudyPlanResponse>(this.baseUrl, request);
  }
}
