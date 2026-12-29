import { Component, OnInit, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { StudyPlanSummary, StudyPlansService } from '../../core/api/study-plans.service';
import { extractProblemMessage } from '../../core/models/problem-details.model';

@Component({
  selector: 'app-plans-list',
  imports: [RouterLink],
  template: `
    <div class="container stack">
      <div class="page-header">
        <div>
          <h1>Study Plans</h1>
          <p class="muted">Manage your prerequisite-ordered plans and daily study budgets.</p>
        </div>
        <a routerLink="/plans/new" class="btn btn-primary">New Study Plan</a>
      </div>

      @if (loading()) {
        <div class="card state-box">Loading study plans...</div>
      } @else if (error()) {
        <div class="alert alert-error">{{ error() }}</div>
      } @else if (plans().length === 0) {
        <div class="card state-box">
          <h2>No study plans yet</h2>
          <p>Generate your first prerequisite-ordered plan to start learning.</p>
          <a routerLink="/plans/new" class="btn btn-primary">Create Plan</a>
        </div>
      } @else {
        <div class="plans-grid">
          @for (plan of plans(); track plan.id) {
            <article class="card plan-card">
              <div class="plan-top">
                <span class="badge badge-primary">{{ plan.dailyMinutes }} min/day</span>
                @if (plan.dueReviewCount > 0) {
                  <span class="badge badge-warning">{{ plan.dueReviewCount }} due</span>
                }
              </div>
              <h2>{{ plan.title }}</h2>
              <p class="muted">{{ plan.goal }}</p>
              <div class="plan-stats">
                <span><strong>{{ plan.conceptCount }}</strong> concepts</span>
                <span><strong>{{ plan.masteredCount }}</strong> mastered</span>
              </div>
              <div class="plan-actions">
                <a routerLink="/today" class="btn btn-primary">Study</a>
                <a [routerLink]="['/plans', plan.id, 'edit']" class="btn btn-secondary">Edit Plan</a>
              </div>
            </article>
          }
        </div>
      }
    </div>
  `,
  styles: `
    .stack {
      display: flex;
      flex-direction: column;
      gap: 1.5rem;
    }
    .page-header {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 1rem;
      flex-wrap: wrap;
      h1 {
        margin: 0;
        font-size: 1.65rem;
      }
      p {
        margin: 0.25rem 0 0;
      }
    }
    .plans-grid {
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(min(300px, 100%), 1fr));
      gap: 1rem;
    }
    .plan-card {
      padding: 1.25rem;
      display: flex;
      flex-direction: column;
      gap: 0.6rem;
      h2 {
        margin: 0.2rem 0 0;
        font-size: 1.15rem;
      }
      p {
        margin: 0;
        font-size: 0.9rem;
        flex: 1;
      }
    }
    .plan-top {
      display: flex;
      gap: 0.45rem;
      flex-wrap: wrap;
    }
    .plan-stats {
      display: flex;
      gap: 1rem;
      font-size: 0.85rem;
      color: var(--text-secondary);
    }
    .plan-actions {
      display: flex;
      gap: 0.5rem;
      margin-top: 0.35rem;
    }
    .muted {
      color: var(--text-secondary);
    }
  `,
})
export class PlansListComponent implements OnInit {
  private readonly plansService = inject(StudyPlansService);

  protected readonly plans = signal<StudyPlanSummary[]>([]);
  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);

  async ngOnInit(): Promise<void> {
    try {
      const result = await this.plansService.list();
      this.plans.set(result.items);
    } catch (err) {
      this.error.set(extractProblemMessage(err, 'Failed to load study plans.'));
    } finally {
      this.loading.set(false);
    }
  }
}
