import { PercentPipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TodayQueueResponse, TodayService } from '../../core/api/today.service';
import { extractProblemMessage } from '../../core/models/problem-details.model';

@Component({
  selector: 'app-today',
  imports: [RouterLink, PercentPipe],
  template: `
    <div class="container stack">
      <div class="page-header">
        <div>
          <h1>Today's Queue</h1>
          @if (queue(); as q) {
            <p class="muted">
              {{ q.date }} (UTC) · {{ q.estimatedTotalMinutes }} min planned ·
              {{ q.remainingDailyMinutes }} min remaining
              @if (q.deferredReviewsCount > 0) {
                · {{ q.deferredReviewsCount }} review(s) deferred to stay within budget
              }
            </p>
          }
        </div>
        <a routerLink="/plans/new" class="btn btn-primary">New Study Plan</a>
      </div>

      @if (loading()) {
        <div class="card state-box">Loading your daily queue...</div>
      } @else if (error()) {
        <div class="alert alert-error">{{ error() }}</div>
      } @else if (queue(); as q) {
        @if (q.dueReviews.length === 0 && q.newConcepts.length === 0) {
          <div class="card state-box">
            <h2>You're all caught up for today</h2>
            <p>Create a study plan or come back tomorrow when your next spaced reviews are due.</p>
            <a routerLink="/plans" class="btn btn-secondary">View Study Plans</a>
          </div>
        } @else {
          @if (q.dueReviews.length > 0) {
            <section class="stack-sm">
              <div class="section-title">
                <h2>Due Reviews</h2>
                <span class="badge badge-warning">{{ q.totalDueReviewsCount }} total due</span>
              </div>
              <div class="card-list">
                @for (item of q.dueReviews; track item.conceptId) {
                  <article class="card queue-card">
                    <div class="queue-main">
                      <div class="meta-row">
                        <span class="badge badge-neutral">{{ item.planTitle }}</span>
                        @if (item.isMastered) {
                          <span class="badge badge-success">Mastered · Maintenance</span>
                        } @else {
                          <span class="badge badge-warning">Review Due</span>
                        }
                        <span class="muted small">{{ item.estimatedDurationMinutes }} min</span>
                      </div>
                      <h3>{{ item.title }}</h3>
                      <p class="muted">{{ item.description }}</p>
                      <div class="muted small">
                        Mastery: {{ item.masteryProbability | percent:'1.0-0' }} ·
                        Ease: {{ item.easeFactor }} ·
                        Due: {{ item.nextReviewDate }}
                      </div>
                    </div>
                    <div class="queue-actions">
                      <a [routerLink]="['/concepts', item.conceptId, 'study']" class="btn btn-primary">
                        Review Now
                      </a>
                    </div>
                  </article>
                }
              </div>
            </section>
          }

          @if (q.newConcepts.length > 0) {
            <section class="stack-sm">
              <div class="section-title">
                <h2>New Concepts (Unlocked)</h2>
                <span class="badge badge-primary">{{ q.newConcepts.length }} ready</span>
              </div>
              <div class="card-list">
                @for (item of q.newConcepts; track item.conceptId) {
                  <article class="card queue-card">
                    <div class="queue-main">
                      <div class="meta-row">
                        <span class="badge badge-neutral">{{ item.planTitle }}</span>
                        <span class="badge badge-primary">New</span>
                        @if (item.hasLesson) {
                          <span class="badge badge-success">Lesson Saved</span>
                        }
                        <span class="muted small">{{ item.estimatedDurationMinutes }} min</span>
                      </div>
                      <h3>{{ item.title }}</h3>
                      <p class="muted">{{ item.description }}</p>
                    </div>
                    <div class="queue-actions">
                      <a [routerLink]="['/concepts', item.conceptId, 'study']" class="btn btn-secondary">
                        {{ item.hasLesson ? 'Continue Study' : 'Start Lesson' }}
                      </a>
                    </div>
                  </article>
                }
              </div>
            </section>
          }
        }
      }
    </div>
  `,
  styles: `
    .stack {
      display: flex;
      flex-direction: column;
      gap: 1.5rem;
    }
    .stack-sm {
      display: flex;
      flex-direction: column;
      gap: 0.75rem;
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
    .section-title {
      display: flex;
      align-items: center;
      gap: 0.6rem;
      h2 {
        margin: 0;
        font-size: 1.15rem;
      }
    }
    .card-list {
      display: flex;
      flex-direction: column;
      gap: 0.75rem;
    }
    .queue-card {
      padding: 1.15rem 1.25rem;
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 1rem;
      flex-wrap: wrap;
      h3 {
        margin: 0.45rem 0 0.25rem;
        font-size: 1.05rem;
      }
      p {
        margin: 0 0 0.45rem;
        font-size: 0.92rem;
      }
    }
    .queue-main {
      flex: 1 1 240px;
      min-width: 0;
    }
    .meta-row {
      display: flex;
      align-items: center;
      gap: 0.45rem;
      flex-wrap: wrap;
    }
    .muted {
      color: var(--text-secondary);
    }
    .small {
      font-size: 0.82rem;
    }
  `,
})
export class TodayComponent implements OnInit {
  private readonly todayService = inject(TodayService);

  protected readonly queue = signal<TodayQueueResponse | null>(null);
  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);

  async ngOnInit(): Promise<void> {
    try {
      const data = await this.todayService.getTodayQueue();
      this.queue.set(data);
    } catch (err) {
      this.error.set(extractProblemMessage(err, 'Failed to load today queue.'));
    } finally {
      this.loading.set(false);
    }
  }
}
