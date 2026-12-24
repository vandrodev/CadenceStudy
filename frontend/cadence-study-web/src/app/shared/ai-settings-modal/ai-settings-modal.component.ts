import { Component, effect, inject, input, output } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  DEFAULT_AI_BASE_URL,
  DEFAULT_AI_MODEL,
} from '../../core/ai-config/ai-config.model';
import { AiConfigService } from '../../core/ai-config/ai-config.service';

@Component({
  selector: 'app-ai-settings-modal',
  imports: [ReactiveFormsModule],
  templateUrl: './ai-settings-modal.component.html',
  styleUrl: './ai-settings-modal.component.scss',
})
export class AiSettingsModalComponent {
  private readonly fb = inject(FormBuilder);
  private readonly aiConfigService = inject(AiConfigService);

  readonly isOpen = input<boolean>(false);
  readonly closed = output<void>();

  readonly isByokActive = this.aiConfigService.isByokActive;

  readonly form = this.fb.nonNullable.group({
    apiKey: [''],
    baseUrl: [DEFAULT_AI_BASE_URL, [Validators.required]],
    model: [DEFAULT_AI_MODEL, [Validators.required]],
  });

  constructor() {
    effect(() => {
      if (this.isOpen()) {
        const current = this.aiConfigService.config();
        this.form.reset({
          apiKey: current.apiKey,
          baseUrl: current.baseUrl,
          model: current.model,
        });
      }
    });
  }

  save(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const value = this.form.getRawValue();
    this.aiConfigService.saveConfig(value);
    this.closed.emit();
  }

  clearKey(): void {
    this.aiConfigService.clearApiKey();
    this.form.patchValue({ apiKey: '' });
  }

  resetDefaults(): void {
    this.aiConfigService.resetConfig();
    this.form.reset({
      apiKey: '',
      baseUrl: DEFAULT_AI_BASE_URL,
      model: DEFAULT_AI_MODEL,
    });
  }

  close(): void {
    this.closed.emit();
  }

  onBackdropClick(event: MouseEvent): void {
    if (event.target === event.currentTarget) {
      this.close();
    }
  }
}
