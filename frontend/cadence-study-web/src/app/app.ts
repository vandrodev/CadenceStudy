import { Component, inject, signal } from '@angular/core';
import { RouterLink, RouterOutlet } from '@angular/router';
import { AiConfigService } from './core/ai-config/ai-config.service';
import { AiSettingsModalComponent } from './shared/ai-settings-modal/ai-settings-modal.component';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, AiSettingsModalComponent],
  templateUrl: './app.html',
  styleUrl: './app.scss',
})
export class App {
  private readonly aiConfigService = inject(AiConfigService);

  readonly isByokActive = this.aiConfigService.isByokActive;
  readonly isSettingsOpen = signal(false);

  openSettings(): void {
    this.isSettingsOpen.set(true);
  }

  closeSettings(): void {
    this.isSettingsOpen.set(false);
  }
}
