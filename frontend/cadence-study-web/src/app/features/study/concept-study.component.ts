import { PercentPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import {
  CompleteQuizSessionResponse,
  ConceptLesson,
  GenerateConceptQuizResponse,
  LearningService,
  QuizQuestionItem,
  SubmitQuizAnswerResponse,
} from '../../core/api/learning.service';
import { extractProblemMessage } from '../../core/models/problem-details.model';

@Component({
  selector: 'app-concept-study',
  imports: [RouterLink, FormsModule, PercentPipe],
  template: `
    <div class="container stack">
      <a routerLink="/today" class="back-link">&larr; Back to Today</a>

      @if (error()) {
        <div class="alert alert-error">{{ error() }}</div>
      }

      @if (loading()) {
        <div class="card state-box">Loading concept lesson...</div>
      } @else if (!lesson()) {
        <div class="card state-box">
          <h2>Lesson not generated yet</h2>
          <p>Generate a structured lesson grounded for this concept to start studying.</p>
          <button type="button" class="btn btn-primary" [disabled]="generatingLesson()" (click)="generateLesson(false)">
            {{ generatingLesson() ? 'Generating lesson...' : 'Generate Lesson' }}
          </button>
        </div>
      } @else if (lesson(); as l) {
        <section class="card lesson-card stack">
          <div class="lesson-header">
            <div>
              <h1>Concept Lesson</h1>
              <p class="muted small">Version {{ l.version }} · Model: {{ l.modelUsed }}</p>
            </div>
            <button
              type="button"
              class="btn btn-secondary"
              [disabled]="generatingLesson()"
              (click)="confirmRegenerateLesson()"
            >
              {{ generatingLesson() ? 'Regenerating...' : 'Regenerate Lesson' }}
            </button>
          </div>

          <div class="lesson-section">
            <h2>Explanation</h2>
            <p class="pre-wrap">{{ l.explanation }}</p>
          </div>

          <div class="lesson-section">
            <h2>Example</h2>
            <p class="pre-wrap">{{ l.example }}</p>
          </div>

          <div class="lesson-section">
            <h2>Common Mistakes</h2>
            <ul>
              @for (item of l.commonMistakes; track $index) {
                <li>{{ item }}</li>
              }
            </ul>
          </div>

          <div class="lesson-section summary-box">
            <h2>Summary</h2>
            <p class="pre-wrap">{{ l.summary }}</p>
          </div>
        </section>

        @if (!quiz()) {
          <div class="card quiz-cta">
            <div>
              <h2>Ready to test your recall?</h2>
              <p class="muted">Generate a grounded quiz from this saved lesson.</p>
            </div>
            <div class="cta-controls">
              <select [(ngModel)]="questionCount" aria-label="Question count" class="count-select">
                <option [ngValue]="1">1 question</option>
                <option [ngValue]="3">3 questions</option>
                <option [ngValue]="5">5 questions</option>
              </select>
              <button type="button" class="btn btn-primary" [disabled]="generatingQuiz()" (click)="startQuiz()">
                {{ generatingQuiz() ? 'Generating quiz...' : 'Start Quiz' }}
              </button>
            </div>
          </div>
        } @else if (completion(); as c) {
          <section class="card completion-card stack">
            <div class="badge" [class.badge-success]="c.isMastered" [class.badge-primary]="!c.isMastered">
              {{ c.isMastered ? 'Mastered' : 'Session Completed' }}
            </div>
            <h2>Quiz Summary</h2>
            <div class="summary-grid">
              <div><strong>{{ c.correctCount }}</strong><span>Correct</span></div>
              <div><strong>{{ c.incorrectCount }}</strong><span>Incorrect</span></div>
              <div><strong>{{ c.dontKnowCount }}</strong><span>I don't know</span></div>
              <div><strong>{{ c.contestedCount }}</strong><span>Contested</span></div>
            </div>
            <p class="muted">
              Mastery: <strong>{{ c.masteryProbability | percent:'1.0-1' }}</strong>
              @if (c.schedulingUpdated && c.nextReviewDate) {
                · Next review: <strong>{{ c.nextReviewDate }}</strong> (interval: {{ c.intervalDays }}d, ease: {{ c.easeFactor }})
              } @else {
                · Scheduling unchanged (all questions contested).
              }
            </p>
            <div class="actions">
              <a routerLink="/today" class="btn btn-primary">Back to Today</a>
              <button type="button" class="btn btn-secondary" (click)="resetQuiz()">New Quiz</button>
            </div>
          </section>
        } @else if (quiz(); as q) {
          <section class="stack">
            <div class="lesson-header">
              <h2>Grounded Quiz ({{ answeredCount() }}/{{ q.questions.length }})</h2>
              <span class="badge badge-neutral">Lesson v{{ q.lessonVersion }}</span>
            </div>

            @for (question of q.questions; track question.id) {
              <article class="card question-card stack-sm">
                <div class="meta-row">
                  <span class="badge badge-neutral">Question {{ question.orderIndex }}</span>
                  <span class="muted small">Grounded in {{ question.relatedSection }}</span>
                </div>
                <h3>{{ question.questionText }}</h3>

                @let feedback = answers()[question.id];
                <div class="options-list">
                  @for (opt of question.options; track $index; let optIdx = $index) {
                    <button
                      type="button"
                      class="option-btn"
                      [class.correct]="feedback && (feedback.correctOptionIndex === optIdx || (feedback.isCorrect && selected()[question.id] === optIdx))"
                      [class.incorrect]="feedback && feedback.outcome === 'Incorrect' && selected()[question.id] === optIdx"
                      [disabled]="!!feedback || submittingId() === question.id"
                      (click)="submitOption(question, optIdx)"
                    >
                      {{ opt }}
                    </button>
                  }
                </div>

                @if (!feedback) {
                  <div class="secondary-actions">
                    <button
                      type="button"
                      class="btn btn-secondary"
                      [disabled]="submittingId() === question.id"
                      (click)="submitDontKnow(question)"
                    >
                      I don't know
                    </button>
                    <button
                      type="button"
                      class="btn btn-ghost"
                      [disabled]="submittingId() === question.id"
                      (click)="toggleContest(question.id)"
                    >
                      Question has an error
                    </button>
                  </div>

                  @if (contestOpenId() === question.id) {
                    <div class="contest-box stack-sm">
                      <input
                        type="text"
                        placeholder="Optional reason (e.g., ambiguous wording)"
                        maxlength="500"
                        [(ngModel)]="contestReason"
                      />
                      <div class="actions">
                        <button
                          type="button"
                          class="btn btn-danger-outline"
                          [disabled]="submittingId() === question.id"
                          (click)="submitContested(question)"
                        >
                          Submit Flag
                        </button>
                        <button type="button" class="btn btn-ghost" (click)="contestOpenId.set(null)">
                          Cancel
                        </button>
                      </div>
                    </div>
                  }
                } @else {
                  <div
                    class="alert"
                    [class.alert-success]="feedback.outcome === 'Correct'"
                    [class.alert-warning]="feedback.outcome === 'Contested'"
                    [class.alert-error]="feedback.outcome === 'Incorrect' || feedback.outcome === 'DontKnow'"
                  >
                    <strong>
                      @switch (feedback.outcome) {
                        @case ('Correct') { Correct! }
                        @case ('Incorrect') { Incorrect }
                        @case ('DontKnow') { Noted as "I don't know" }
                        @case ('Contested') { Flagged as contested (mastery unchanged) }
                      }
                    </strong>
                    @if (feedback.explanation) {
                      <p class="feedback-text">{{ feedback.explanation }}</p>
                    }
                    <div class="small">
                      Mastery: {{ feedback.previousMastery | percent:'1.0-1' }} &rarr;
                      {{ feedback.newMastery | percent:'1.0-1' }}
                    </div>
                  </div>

                  @if ((feedback.outcome === 'Incorrect' || feedback.outcome === 'DontKnow') && feedback.relatedExcerpt) {
                    <div class="excerpt-panel">
                      <div class="excerpt-label">Related Lesson Excerpt ({{ feedback.relatedSection }})</div>
                      <p>{{ feedback.relatedExcerpt }}</p>
                    </div>
                  }
                }
              </article>
            }

            <div class="actions">
              <button
                type="button"
                class="btn btn-primary"
                [disabled]="!allAnswered() || completing()"
                (click)="completeSession()"
              >
                {{ completing() ? 'Completing...' : 'Complete Session' }}
              </button>
              @if (!allAnswered()) {
                <span class="muted small">Answer or flag all questions to finish.</span>
              }
            </div>
          </section>
        }
      }
    </div>
  `,
  styles: `
    .stack {
      display: flex;
      flex-direction: column;
      gap: 1.25rem;
    }
    .stack-sm {
      display: flex;
      flex-direction: column;
      gap: 0.65rem;
    }
    .lesson-card,
    .question-card,
    .completion-card {
      padding: 1.5rem;
    }
    .lesson-header {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 1rem;
      flex-wrap: wrap;
      h1, h2 {
        margin: 0;
      }
    }
    .lesson-section {
      h2 {
        margin: 0 0 0.35rem;
        font-size: 1.05rem;
      }
      p, ul {
        margin: 0;
        color: var(--text-primary);
      }
      ul {
        padding-left: 1.25rem;
      }
    }
    .summary-box {
      padding: 0.9rem 1rem;
      border-radius: var(--radius-md);
      background: var(--bg-subtle);
    }
    .pre-wrap {
      white-space: pre-wrap;
      overflow-wrap: anywhere;
    }
    .quiz-cta {
      padding: 1.25rem 1.5rem;
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 1rem;
      flex-wrap: wrap;
      h2 {
        margin: 0;
        font-size: 1.1rem;
      }
      p {
        margin: 0.2rem 0 0;
      }
    }
    .cta-controls,
    .secondary-actions,
    .actions,
    .meta-row {
      display: flex;
      align-items: center;
      gap: 0.6rem;
      flex-wrap: wrap;
    }
    .count-select {
      padding: 0.5rem 0.65rem;
      border: 1px solid var(--border-strong);
      border-radius: var(--radius-sm);
      background: var(--bg-surface);
    }
    .options-list {
      display: flex;
      flex-direction: column;
      gap: 0.5rem;
    }
    .option-btn {
      text-align: left;
      padding: 0.72rem 0.9rem;
      border-radius: var(--radius-sm);
      border: 1px solid var(--border-strong);
      background: var(--bg-surface);
      cursor: pointer;
      &:hover:not(:disabled) {
        background: var(--bg-subtle);
      }
      &:disabled {
        cursor: default;
      }
      &.correct {
        background: var(--success-bg);
        border-color: var(--success-border);
        color: var(--success);
      }
      &.incorrect {
        background: var(--danger-bg);
        border-color: var(--danger-border);
        color: var(--danger);
      }
    }
    .excerpt-panel {
      padding: 0.85rem 1rem;
      border-left: 3px solid var(--primary);
      background: var(--primary-soft);
      border-radius: 0 var(--radius-sm) var(--radius-sm) 0;
      p {
        margin: 0.3rem 0 0;
        font-size: 0.92rem;
      }
    }
    .excerpt-label {
      font-size: 0.78rem;
      font-weight: 700;
      text-transform: uppercase;
      color: var(--primary);
      letter-spacing: 0.03em;
    }
    .feedback-text {
      margin: 0.35rem 0;
    }
    .summary-grid {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(110px, 1fr));
      gap: 0.75rem;
      div {
        padding: 0.75rem;
        border-radius: var(--radius-md);
        background: var(--bg-subtle);
        display: flex;
        flex-direction: column;
        align-items: center;
      }
      strong {
        font-size: 1.4rem;
      }
      span {
        font-size: 0.82rem;
        color: var(--text-secondary);
      }
    }
    .muted {
      color: var(--text-secondary);
    }
    .small {
      font-size: 0.82rem;
    }
    .contest-box input {
      padding: 0.55rem 0.75rem;
      border: 1px solid var(--border-strong);
      border-radius: var(--radius-sm);
    }
  `,
})
export class ConceptStudyComponent implements OnInit {
  private readonly learning = inject(LearningService);

  readonly conceptId = input.required<string>();

  protected readonly lesson = signal<ConceptLesson | null>(null);
  protected readonly quiz = signal<GenerateConceptQuizResponse | null>(null);
  protected readonly answers = signal<Record<string, SubmitQuizAnswerResponse>>({});
  protected readonly selected = signal<Record<string, number>>({});
  protected readonly completion = signal<CompleteQuizSessionResponse | null>(null);

  protected readonly loading = signal(true);
  protected readonly generatingLesson = signal(false);
  protected readonly generatingQuiz = signal(false);
  protected readonly submittingId = signal<string | null>(null);
  protected readonly completing = signal(false);
  protected readonly contestOpenId = signal<string | null>(null);
  protected readonly error = signal<string | null>(null);

  protected questionCount = 3;
  protected contestReason = '';

  protected readonly answeredCount = computed(() => Object.keys(this.answers()).length);
  protected readonly allAnswered = computed(() => {
    const q = this.quiz();
    return !!q && q.questions.length > 0 && this.answeredCount() >= q.questions.length;
  });

  async ngOnInit(): Promise<void> {
    try {
      const existing = await this.learning.getLesson(this.conceptId());
      this.lesson.set(existing);
    } catch (err) {
      if (err instanceof HttpErrorResponse && err.status === 404) {
        this.lesson.set(null);
      } else {
        this.error.set(extractProblemMessage(err, 'Failed to load lesson.'));
      }
    } finally {
      this.loading.set(false);
    }
  }

  protected async generateLesson(regenerate: boolean): Promise<void> {
    this.error.set(null);
    this.generatingLesson.set(true);
    try {
      const saved = await this.learning.generateLesson(this.conceptId(), regenerate);
      this.lesson.set(saved);
      if (regenerate) {
        this.resetQuiz();
      }
    } catch (err) {
      this.error.set(extractProblemMessage(err, 'Failed to generate lesson.'));
    } finally {
      this.generatingLesson.set(false);
    }
  }

  protected async confirmRegenerateLesson(): Promise<void> {
    if (!confirm('Regenerate this lesson? This consumes AI quota and increments the lesson version.')) {
      return;
    }
    await this.generateLesson(true);
  }

  protected async startQuiz(): Promise<void> {
    this.error.set(null);
    this.generatingQuiz.set(true);
    try {
      const session = await this.learning.generateQuiz(this.conceptId(), this.questionCount);
      this.quiz.set(session);
      this.answers.set({});
      this.selected.set({});
      this.completion.set(null);
    } catch (err) {
      this.error.set(extractProblemMessage(err, 'Failed to generate quiz.'));
    } finally {
      this.generatingQuiz.set(false);
    }
  }

  protected async submitOption(question: QuizQuestionItem, optionIndex: number): Promise<void> {
    const session = this.quiz();
    if (!session) return;
    this.error.set(null);
    this.submittingId.set(question.id);
    try {
      const res = await this.learning.submitAnswer(this.conceptId(), session.quizSessionId, {
        quizQuestionId: question.id,
        selectedOptionIndex: optionIndex,
      });
      this.selected.update((map) => ({ ...map, [question.id]: optionIndex }));
      this.answers.update((map) => ({ ...map, [question.id]: res }));
    } catch (err) {
      this.error.set(extractProblemMessage(err, 'Failed to submit answer.'));
    } finally {
      this.submittingId.set(null);
    }
  }

  protected async submitDontKnow(question: QuizQuestionItem): Promise<void> {
    const session = this.quiz();
    if (!session) return;
    this.error.set(null);
    this.submittingId.set(question.id);
    try {
      const res = await this.learning.submitAnswer(this.conceptId(), session.quizSessionId, {
        quizQuestionId: question.id,
        dontKnow: true,
      });
      this.answers.update((map) => ({ ...map, [question.id]: res }));
    } catch (err) {
      this.error.set(extractProblemMessage(err, 'Failed to record response.'));
    } finally {
      this.submittingId.set(null);
    }
  }

  protected toggleContest(questionId: string): void {
    this.contestReason = '';
    this.contestOpenId.set(this.contestOpenId() === questionId ? null : questionId);
  }

  protected async submitContested(question: QuizQuestionItem): Promise<void> {
    const session = this.quiz();
    if (!session) return;
    this.error.set(null);
    this.submittingId.set(question.id);
    try {
      const res = await this.learning.submitAnswer(this.conceptId(), session.quizSessionId, {
        quizQuestionId: question.id,
        contested: true,
        contestedReason: this.contestReason.trim() || null,
      });
      this.answers.update((map) => ({ ...map, [question.id]: res }));
      this.contestOpenId.set(null);
    } catch (err) {
      this.error.set(extractProblemMessage(err, 'Failed to flag question.'));
    } finally {
      this.submittingId.set(null);
    }
  }

  protected async completeSession(): Promise<void> {
    const session = this.quiz();
    if (!session) return;
    this.error.set(null);
    this.completing.set(true);
    try {
      const summary = await this.learning.completeQuiz(this.conceptId(), session.quizSessionId);
      this.completion.set(summary);
    } catch (err) {
      this.error.set(extractProblemMessage(err, 'Failed to complete quiz session.'));
    } finally {
      this.completing.set(false);
    }
  }

  protected resetQuiz(): void {
    this.quiz.set(null);
    this.answers.set({});
    this.selected.set({});
    this.completion.set(null);
    this.contestOpenId.set(null);
  }
}
