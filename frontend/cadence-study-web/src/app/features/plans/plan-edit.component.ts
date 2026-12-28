import { PercentPipe } from '@angular/common';
import { Component, OnInit, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import {
  StudyPlanDetail,
  StudyPlansService,
} from '../../core/api/study-plans.service';
import { extractProblemMessage } from '../../core/models/problem-details.model';

interface EditableConcept {
  id: string | null;
  title: string;
  description: string;
  orderIndex: number;
  estimatedMinutes: number;
  prerequisiteConceptIds: string[];
  masteryProbability: number;
  isMastered: boolean;
  hasLesson: boolean;
}

@Component({
  selector: 'app-plan-edit',
  imports: [FormsModule, RouterLink, PercentPipe],
  template: `
    <div class="container stack">
      <a routerLink="/plans" class="back-link">&larr; Back to Plans</a>

      @if (loading()) {
        <div class="card state-box">Loading plan...</div>
      } @else if (error() && !plan()) {
        <div class="alert alert-error">{{ error() }}</div>
      } @else if (plan()) {
        <div class="page-header">
          <div>
            <h1>Edit Study Plan</h1>
            <p class="muted">
              Update titles, goals, daily minutes, ordering, or concepts. Existing progress and saved
              lessons on retained concepts are preserved.
            </p>
          </div>
          <button type="button" class="btn btn-danger-outline" (click)="deletePlan()">
            Delete Plan
          </button>
        </div>

        @if (error()) {
          <div class="alert alert-error">{{ error() }}</div>
        }
        @if (success()) {
          <div class="alert alert-success">{{ success() }}</div>
        }

        <div class="card section-card stack">
          <div class="grid-2">
            <div class="form-field">
              <label for="title">Title</label>
              <input id="title" type="text" [(ngModel)]="title" maxlength="120" />
            </div>
            <div class="form-field">
              <label for="dailyMinutes">Daily Minutes (10–240)</label>
              <input id="dailyMinutes" type="number" [(ngModel)]="dailyMinutes" min="10" max="240" />
            </div>
          </div>
          <div class="form-field">
            <label for="goal">Goal</label>
            <textarea id="goal" rows="2" [(ngModel)]="goal" maxlength="500"></textarea>
          </div>
        </div>

        <section class="stack-sm">
          <div class="section-header">
            <h2>Concepts ({{ concepts().length }}/20)</h2>
            <button
              type="button"
              class="btn btn-secondary"
              [disabled]="concepts().length >= 20"
              (click)="addConcept()"
            >
              + Add Concept
            </button>
          </div>

          @for (c of concepts(); track $index; let i = $index) {
            <div class="card concept-card stack-sm">
              <div class="concept-top">
                <div class="meta-row">
                  <span class="badge badge-neutral">#{{ i + 1 }}</span>
                  @if (c.isMastered) {
                    <span class="badge badge-success">Mastered</span>
                  } @else if (c.id) {
                    <span class="badge badge-primary">
                      Mastery {{ c.masteryProbability | percent:'1.0-0' }}
                    </span>
                  }
                  @if (c.hasLesson) {
                    <span class="badge badge-success">Lesson Saved</span>
                  }
                </div>
                <div class="concept-controls">
                  @if (c.id) {
                    <a [routerLink]="['/concepts', c.id, 'study']" class="btn btn-ghost">Study</a>
                  }
                  <button type="button" class="btn btn-ghost" [disabled]="i === 0" (click)="moveUp(i)">
                    ↑
                  </button>
                  <button
                    type="button"
                    class="btn btn-ghost"
                    [disabled]="i === concepts().length - 1"
                    (click)="moveDown(i)"
                  >
                    ↓
                  </button>
                  <button
                    type="button"
                    class="btn btn-danger-outline"
                    [disabled]="concepts().length <= 1"
                    (click)="removeConcept(i)"
                  >
                    Remove
                  </button>
                </div>
              </div>

              <div class="grid-3">
                <div class="form-field col-2">
                  <label [for]="'c-title-' + i">Title</label>
                  <input [id]="'c-title-' + i" type="text" [(ngModel)]="c.title" maxlength="150" />
                </div>
                <div class="form-field">
                  <label [for]="'c-min-' + i">Est. Minutes (5–60)</label>
                  <input
                    [id]="'c-min-' + i"
                    type="number"
                    [(ngModel)]="c.estimatedMinutes"
                    min="5"
                    max="60"
                  />
                </div>
              </div>

              <div class="form-field">
                <label [for]="'c-desc-' + i">Description</label>
                <textarea
                  [id]="'c-desc-' + i"
                  rows="2"
                  [(ngModel)]="c.description"
                  maxlength="500"
                ></textarea>
              </div>
            </div>
          }
        </section>

        <div class="actions">
          <button type="button" class="btn btn-primary" [disabled]="saving()" (click)="save()">
            {{ saving() ? 'Saving...' : 'Save Changes' }}
          </button>
          <a routerLink="/plans" class="btn btn-secondary">Done</a>
        </div>
      }
    </div>
  `,
  styles: `
    .stack {
      display: flex;
      flex-direction: column;
      gap: 1.15rem;
    }
    .stack-sm {
      display: flex;
      flex-direction: column;
      gap: 0.75rem;
    }
    .page-header,
    .section-header {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 1rem;
      flex-wrap: wrap;
      h1 {
        margin: 0;
        font-size: 1.55rem;
      }
      h2 {
        margin: 0;
        font-size: 1.15rem;
      }
      p {
        margin: 0.25rem 0 0;
      }
    }
    .section-card,
    .concept-card {
      padding: 1.2rem;
    }
    .grid-2 {
      display: grid;
      grid-template-columns: 2fr 1fr;
      gap: 0.9rem;
    }
    .grid-3 {
      display: grid;
      grid-template-columns: 2fr 1fr;
      gap: 0.9rem;
    }
    .concept-top {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 0.75rem;
      flex-wrap: wrap;
    }
    .meta-row,
    .concept-controls,
    .actions {
      display: flex;
      align-items: center;
      gap: 0.45rem;
      flex-wrap: wrap;
    }
    .muted {
      color: var(--text-secondary);
    }
    @media (max-width: 640px) {
      .grid-2,
      .grid-3 {
        grid-template-columns: 1fr;
      }
    }
  `,
})
export class PlanEditComponent implements OnInit {
  private readonly plansService = inject(StudyPlansService);
  private readonly router = inject(Router);

  readonly planId = input.required<string>();

  protected readonly plan = signal<StudyPlanDetail | null>(null);
  protected readonly concepts = signal<EditableConcept[]>([]);
  protected readonly loading = signal(true);
  protected readonly saving = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly success = signal<string | null>(null);

  protected title = '';
  protected goal = '';
  protected dailyMinutes = 30;

  async ngOnInit(): Promise<void> {
    await this.load();
  }

  private async load(): Promise<void> {
    this.loading.set(true);
    this.error.set(null);
    try {
      const detail = await this.plansService.getById(this.planId());
      this.plan.set(detail);
      this.title = detail.title;
      this.goal = detail.goal;
      this.dailyMinutes = detail.dailyMinutes;
      this.concepts.set(
        detail.concepts.map((c) => ({
          id: c.id,
          title: c.title,
          description: c.description,
          orderIndex: c.orderIndex,
          estimatedMinutes: c.estimatedMinutes,
          prerequisiteConceptIds: [...c.prerequisiteConceptIds],
          masteryProbability: c.masteryProbability,
          isMastered: c.isMastered,
          hasLesson: c.hasLesson,
        }))
      );
    } catch (err) {
      this.error.set(extractProblemMessage(err, 'Failed to load study plan.'));
    } finally {
      this.loading.set(false);
    }
  }

  protected addConcept(): void {
    this.concepts.update((list) => [
      ...list,
      {
        id: null,
        title: '',
        description: '',
        orderIndex: list.length + 1,
        estimatedMinutes: 15,
        prerequisiteConceptIds: [],
        masteryProbability: 0.5,
        isMastered: false,
        hasLesson: false,
      },
    ]);
  }

  protected removeConcept(index: number): void {
    this.concepts.update((list) => list.filter((_, i) => i !== index));
  }

  protected moveUp(index: number): void {
    if (index <= 0) return;
    this.concepts.update((list) => {
      const copy = [...list];
      [copy[index - 1], copy[index]] = [copy[index], copy[index - 1]];
      return copy;
    });
  }

  protected moveDown(index: number): void {
    this.concepts.update((list) => {
      if (index >= list.length - 1) return list;
      const copy = [...list];
      [copy[index], copy[index + 1]] = [copy[index + 1], copy[index]];
      return copy;
    });
  }

  protected async save(): Promise<void> {
    this.error.set(null);
    this.success.set(null);
    this.saving.set(true);
    try {
      const updated = await this.plansService.update(this.planId(), {
        title: this.title.trim(),
        goal: this.goal.trim(),
        dailyMinutes: this.dailyMinutes,
        concepts: this.concepts().map((c, idx) => ({
          id: c.id,
          title: c.title.trim(),
          description: c.description.trim(),
          orderIndex: idx + 1,
          estimatedMinutes: c.estimatedMinutes,
          prerequisiteConceptIds: c.prerequisiteConceptIds,
        })),
      });
      this.plan.set(updated);
      this.concepts.set(
        updated.concepts.map((c) => ({
          id: c.id,
          title: c.title,
          description: c.description,
          orderIndex: c.orderIndex,
          estimatedMinutes: c.estimatedMinutes,
          prerequisiteConceptIds: [...c.prerequisiteConceptIds],
          masteryProbability: c.masteryProbability,
          isMastered: c.isMastered,
          hasLesson: c.hasLesson,
        }))
      );
      this.success.set('Study plan saved.');
    } catch (err) {
      this.error.set(extractProblemMessage(err, 'Failed to save changes. Check prerequisite ordering.'));
    } finally {
      this.saving.set(false);
    }
  }

  protected async deletePlan(): Promise<void> {
    if (!confirm('Delete this study plan and all its concepts, lessons, and quiz history?')) {
      return;
    }
    try {
      await this.plansService.delete(this.planId());
      await this.router.navigate(['/plans']);
    } catch (err) {
      this.error.set(extractProblemMessage(err, 'Failed to delete study plan.'));
    }
  }
}
