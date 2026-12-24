import { Component, inject, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { extractProblemMessage } from '../../../core/models/problem-details.model';
import { StudyPlanSummaryResponse } from '../study-plans.model';
import { StudyPlansService } from '../study-plans.service';

@Component({
  selector: 'app-study-plans-dashboard',
  imports: [RouterLink],
  templateUrl: './study-plans-dashboard.component.html',
  styleUrl: './study-plans-dashboard.component.scss',
})
export class StudyPlansDashboardComponent implements OnInit {
  private readonly studyPlansService = inject(StudyPlansService);

  readonly plans = signal<StudyPlanSummaryResponse[]>([]);
  readonly isLoading = signal(true);
  readonly errorMessage = signal<string | null>(null);

  ngOnInit(): void {
    this.loadPlans();
  }

  loadPlans(): void {
    this.isLoading.set(true);
    this.errorMessage.set(null);

    this.studyPlansService.listStudyPlans().subscribe({
      next: (response) => {
        this.plans.set(response.items);
        this.isLoading.set(false);
      },
      error: (err: unknown) => {
        this.errorMessage.set(extractProblemMessage(err, 'Failed to load study plans.'));
        this.isLoading.set(false);
      },
    });
  }
}
