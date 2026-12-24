import { DecimalPipe } from '@angular/common';
import { Component, computed, inject, OnDestroy, OnInit, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { extractProblemMessage } from '../../../core/models/problem-details.model';
import {
  DailyQueueItemResponse,
  GetDailyQueueResponse,
  QuizQuestionResponse,
  SubmitReviewResponse,
} from '../reviews.model';
import { ReviewsService } from '../reviews.service';

interface RatingOption {
  score: number;
  label: string;
  description: string;
  tone: 'bad' | 'mid' | 'good';
}

const SM2_RATING_OPTIONS: RatingOption[] = [
  { score: 0, label: 'Blackout', description: 'Complete failure', tone: 'bad' },
  { score: 1, label: 'Incorrect', description: 'Remembered after hint', tone: 'bad' },
  { score: 2, label: 'Hard Miss', description: 'Almost recalled', tone: 'bad' },
  { score: 3, label: 'Difficult', description: 'Recalled with effort', tone: 'mid' },
  { score: 4, label: 'Good', description: 'Recalled correctly', tone: 'good' },
  { score: 5, label: 'Perfect', description: 'Instant recall', tone: 'good' },
];

@Component({
  selector: 'app-review-session',
  imports: [RouterLink, DecimalPipe],
  templateUrl: './review-session.component.html',
  styleUrl: './review-session.component.scss',
})
export class ReviewSessionComponent implements OnInit, OnDestroy {
  private readonly route = inject(ActivatedRoute);
  private readonly reviewsService = inject(ReviewsService);

  readonly ratingOptions = SM2_RATING_OPTIONS;

  readonly isLoading = signal(true);
  readonly errorMessage = signal<string | null>(null);
  readonly queue = signal<GetDailyQueueResponse | null>(null);
  readonly currentIndex = signal(0);

  readonly quizQuestions = signal<QuizQuestionResponse[]>([]);
  readonly isGeneratingQuiz = signal(false);
  readonly quizError = signal<string | null>(null);
  readonly selectedAnswers = signal<Record<number, number>>({});

  readonly isSubmittingReview = signal(false);
  readonly reviewError = signal<string | null>(null);
  readonly lastFeedback = signal<SubmitReviewResponse | null>(null);

  private advanceTimer: ReturnType<typeof setTimeout> | null = null;

  readonly currentTopic = computed<DailyQueueItemResponse | null>(() => {
    const items = this.queue()?.items ?? [];
    const index = this.currentIndex();
    return index < items.length ? items[index] : null;
  });

  readonly isQueueComplete = computed(() => {
    const q = this.queue();
    return q !== null && q.items.length > 0 && this.currentIndex() >= q.items.length;
  });

  readonly progressLabel = computed(() => {
    const total = this.queue()?.items.length ?? 0;
    const current = Math.min(this.currentIndex() + 1, total);
    return `${current} of ${total}`;
  });

  readonly progressPercent = computed(() => {
    const total = this.queue()?.items.length ?? 0;
    if (total === 0) {
      return 0;
    }
    return Math.round((Math.min(this.currentIndex(), total) / total) * 100);
  });

  ngOnInit(): void {
    const planId = this.route.snapshot.paramMap.get('planId');
    if (!planId) {
      this.errorMessage.set('Missing study plan identifier.');
      this.isLoading.set(false);
      return;
    }

    this.loadQueue(planId);
  }

  ngOnDestroy(): void {
    this.clearAdvanceTimer();
  }

  loadQueue(planId: string): void {
    this.clearAdvanceTimer();
    this.isLoading.set(true);
    this.errorMessage.set(null);
    this.currentIndex.set(0);
    this.lastFeedback.set(null);
    this.resetQuizState();

    this.reviewsService.getDailyQueue(planId).subscribe({
      next: (response) => {
        this.queue.set(response);
        this.isLoading.set(false);
      },
      error: (err: unknown) => {
        this.errorMessage.set(extractProblemMessage(err, 'Failed to load daily review queue.'));
        this.isLoading.set(false);
      },
    });
  }

  retryLoad(): void {
    const planId = this.route.snapshot.paramMap.get('planId');
    if (planId) {
      this.loadQueue(planId);
    }
  }

  generateQuiz(): void {
    const topic = this.currentTopic();
    if (!topic) {
      return;
    }

    this.isGeneratingQuiz.set(true);
    this.quizError.set(null);
    this.selectedAnswers.set({});

    this.reviewsService.generateTopicQuiz(topic.id).subscribe({
      next: (response) => {
        this.quizQuestions.set(response.questions);
        this.isGeneratingQuiz.set(false);
      },
      error: (err: unknown) => {
        this.quizError.set(extractProblemMessage(err, 'Failed to generate practice quiz.'));
        this.isGeneratingQuiz.set(false);
      },
    });
  }

  selectOption(questionIndex: number, optionIndex: number): void {
    this.selectedAnswers.update((current) => ({
      ...current,
      [questionIndex]: optionIndex,
    }));
  }

  getSelectedOption(questionIndex: number): number | undefined {
    return this.selectedAnswers()[questionIndex];
  }

  rateTopic(qualityScore: number): void {
    const topic = this.currentTopic();
    if (!topic || this.isSubmittingReview()) {
      return;
    }

    this.clearAdvanceTimer();
    this.isSubmittingReview.set(true);
    this.reviewError.set(null);

    this.reviewsService.submitReview(topic.id, qualityScore).subscribe({
      next: (response) => {
        this.isSubmittingReview.set(false);
        this.lastFeedback.set(response);
        this.advanceTimer = setTimeout(() => {
          this.advanceToNextTopic();
        }, 1600);
      },
      error: (err: unknown) => {
        this.isSubmittingReview.set(false);
        this.reviewError.set(extractProblemMessage(err, 'Failed to submit review.'));
      },
    });
  }

  advanceToNextTopic(): void {
    this.clearAdvanceTimer();
    this.resetQuizState();
    this.reviewError.set(null);
    this.currentIndex.update((index) => index + 1);
  }

  private resetQuizState(): void {
    this.quizQuestions.set([]);
    this.quizError.set(null);
    this.selectedAnswers.set({});
    this.isGeneratingQuiz.set(false);
  }

  private clearAdvanceTimer(): void {
    if (this.advanceTimer !== null) {
      clearTimeout(this.advanceTimer);
      this.advanceTimer = null;
    }
  }
}
