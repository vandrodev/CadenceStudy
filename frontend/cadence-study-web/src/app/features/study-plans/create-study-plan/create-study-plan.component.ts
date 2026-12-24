import { Component, inject, signal } from '@angular/core';
import { FormArray, FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { extractProblemMessages } from '../../../core/models/problem-details.model';
import { CreateStudyPlanRequest } from '../study-plans.model';
import { StudyPlansService } from '../study-plans.service';

@Component({
  selector: 'app-create-study-plan',
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './create-study-plan.component.html',
  styleUrl: './create-study-plan.component.scss',
})
export class CreateStudyPlanComponent {
  private readonly fb = inject(FormBuilder);
  private readonly router = inject(Router);
  private readonly studyPlansService = inject(StudyPlansService);

  readonly useManualTopics = signal(false);
  readonly isSubmitting = signal(false);
  readonly errorMessages = signal<string[]>([]);

  readonly form = this.fb.nonNullable.group({
    title: ['', [Validators.required, Validators.maxLength(160)]],
    subjectPrompt: ['', [Validators.required, Validators.maxLength(1000)]],
    targetDeadline: [this.defaultDeadlineDate(14), [Validators.required]],
    dailyReviewCap: [10, [Validators.required, Validators.min(1), Validators.max(100)]],
    maxTopics: [8, [Validators.required, Validators.min(1), Validators.max(30)]],
    manualTopics: this.fb.array([this.createTopicGroup()]),
  });

  get manualTopicsArray(): FormArray {
    return this.form.controls.manualTopics;
  }

  toggleManualTopics(enabled: boolean): void {
    this.useManualTopics.set(enabled);
    if (enabled && this.manualTopicsArray.length === 0) {
      this.addManualTopic();
    }
  }

  addManualTopic(): void {
    this.manualTopicsArray.push(this.createTopicGroup());
  }

  removeManualTopic(index: number): void {
    if (this.manualTopicsArray.length > 1) {
      this.manualTopicsArray.removeAt(index);
    }
  }

  submit(): void {
    this.errorMessages.set([]);

    const { title, subjectPrompt, targetDeadline, dailyReviewCap, maxTopics } =
      this.form.getRawValue();

    if (
      this.form.controls.title.invalid ||
      this.form.controls.subjectPrompt.invalid ||
      this.form.controls.targetDeadline.invalid ||
      this.form.controls.dailyReviewCap.invalid ||
      this.form.controls.maxTopics.invalid
    ) {
      this.form.markAllAsTouched();
      return;
    }

    let manualTopics: { title: string; summary: string }[] | null = null;
    if (this.useManualTopics()) {
      const entries = this.form.controls.manualTopics.getRawValue().map((topic) => ({
        title: topic.title.trim(),
        summary: topic.summary.trim(),
      }));

      const hasInvalidTopic = entries.some((topic) => !topic.title || !topic.summary);
      if (entries.length === 0 || hasInvalidTopic) {
        this.manualTopicsArray.markAllAsTouched();
        this.errorMessages.set(['Each manual topic must include both a title and a summary.']);
        return;
      }

      manualTopics = entries;
    }

    const request: CreateStudyPlanRequest = {
      title: title.trim(),
      subjectPrompt: subjectPrompt.trim(),
      targetDeadline,
      dailyReviewCap: Number(dailyReviewCap),
      maxTopics: Number(maxTopics),
      manualTopics,
    };

    this.isSubmitting.set(true);
    this.studyPlansService.createStudyPlan(request).subscribe({
      next: () => {
        this.isSubmitting.set(false);
        this.router.navigateByUrl('/');
      },
      error: (err: unknown) => {
        this.isSubmitting.set(false);
        this.errorMessages.set(extractProblemMessages(err, 'Failed to create study plan.'));
      },
    });
  }

  private createTopicGroup() {
    return this.fb.nonNullable.group({
      title: ['', [Validators.required, Validators.maxLength(160)]],
      summary: ['', [Validators.required, Validators.maxLength(600)]],
    });
  }

  private defaultDeadlineDate(daysAhead: number): string {
    const date = new Date();
    date.setDate(date.getDate() + daysAhead);
    const year = date.getFullYear();
    const month = String(date.getMonth() + 1).padStart(2, '0');
    const day = String(date.getDate()).padStart(2, '0');
    return `${year}-${month}-${day}`;
  }
}
