import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { StudyPlansService } from '../../core/api/study-plans.service';
import { extractProblemMessage } from '../../core/models/problem-details.model';

@Component({
  selector: 'app-plan-create',
  imports: [FormsModule, RouterLink],
  template: `
    <div class="container narrow">
      <a routerLink="/plans" class="back-link">&larr; Back to Plans</a>
      <div class="card form-card">
        <h1>Create Study Plan</h1>
        <p class="muted">
          AI generates an editable, prerequisite-ordered plan in the same language as your input.
        </p>

        @if (error()) {
          <div class="alert alert-error">{{ error() }}</div>
        }

        <form class="stack" (ngSubmit)="submit()">
          <div class="form-field">
            <label for="subject">Subject</label>
            <input
              id="subject"
              name="subject"
              type="text"
              required
              maxlength="200"
              [(ngModel)]="subject"
              placeholder="e.g., Distributed Systems, TypeScript Generics, Cálculo I"
            />
          </div>

          <div class="form-field">
            <label for="goal">Learning Goal</label>
            <textarea
              id="goal"
              name="goal"
              required
              rows="3"
              maxlength="500"
              [(ngModel)]="goal"
              placeholder="Describe what you want to understand or achieve."
            ></textarea>
          </div>

          <div class="form-field">
            <label for="title">Plan Title (optional)</label>
            <input
              id="title"
              name="title"
              type="text"
              maxlength="120"
              [(ngModel)]="title"
              placeholder="Leave blank to derive from subject"
            />
          </div>

          <div class="form-field">
            <label for="dailyMinutes">Daily Study Minutes (10–240)</label>
            <input
              id="dailyMinutes"
              name="dailyMinutes"
              type="number"
              min="10"
              max="240"
              required
              [(ngModel)]="dailyMinutes"
            />
          </div>

          <div class="actions">
            <button type="submit" class="btn btn-primary" [disabled]="submitting()">
              {{ submitting() ? 'Generating plan...' : 'Generate Plan' }}
            </button>
            <a routerLink="/plans" class="btn btn-secondary">Cancel</a>
          </div>
        </form>
      </div>
    </div>
  `,
  styles: `
    .narrow {
      max-width: 680px;
      display: flex;
      flex-direction: column;
      gap: 0.9rem;
    }
    .form-card {
      padding: 1.75rem;
      h1 {
        margin: 0;
        font-size: 1.5rem;
      }
      p {
        margin: 0.25rem 0 1.25rem;
      }
    }
    .stack {
      display: flex;
      flex-direction: column;
      gap: 1rem;
    }
    .actions {
      display: flex;
      gap: 0.6rem;
      margin-top: 0.5rem;
    }
    .muted {
      color: var(--text-secondary);
    }
  `,
})
export class PlanCreateComponent {
  private readonly plansService = inject(StudyPlansService);
  private readonly router = inject(Router);

  protected subject = '';
  protected goal = '';
  protected title = '';
  protected dailyMinutes = 30;
  protected readonly submitting = signal(false);
  protected readonly error = signal<string | null>(null);

  async submit(): Promise<void> {
    this.error.set(null);
    this.submitting.set(true);
    try {
      const created = await this.plansService.create({
        subject: this.subject.trim(),
        goal: this.goal.trim(),
        dailyMinutes: this.dailyMinutes,
        title: this.title.trim() || null,
      });
      await this.router.navigate(['/plans', created.id, 'edit']);
    } catch (err) {
      this.error.set(extractProblemMessage(err, 'Failed to create study plan.'));
    } finally {
      this.submitting.set(false);
    }
  }
}
