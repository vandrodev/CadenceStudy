import { computed, Injectable, signal } from '@angular/core';
import {
  AI_CONFIG_STORAGE_KEY,
  AiConfig,
  DEFAULT_AI_BASE_URL,
  DEFAULT_AI_CONFIG,
  DEFAULT_AI_MODEL,
} from './ai-config.model';

@Injectable({
  providedIn: 'root',
})
export class AiConfigService {
  private readonly configState = signal<AiConfig>(this.loadFromStorage());

  readonly config = this.configState.asReadonly();
  readonly isByokActive = computed(() => this.configState().apiKey.trim().length > 0);

  saveConfig(next: Partial<AiConfig>): void {
    const normalized: AiConfig = {
      apiKey: (next.apiKey ?? this.configState().apiKey).trim(),
      baseUrl: (next.baseUrl ?? this.configState().baseUrl).trim() || DEFAULT_AI_BASE_URL,
      model: (next.model ?? this.configState().model).trim() || DEFAULT_AI_MODEL,
    };

    this.configState.set(normalized);
    this.persistToStorage(normalized);
  }

  clearApiKey(): void {
    this.saveConfig({ apiKey: '' });
  }

  resetConfig(): void {
    this.configState.set({ ...DEFAULT_AI_CONFIG });
    this.persistToStorage(DEFAULT_AI_CONFIG);
  }

  private loadFromStorage(): AiConfig {
    if (typeof localStorage === 'undefined') {
      return { ...DEFAULT_AI_CONFIG };
    }

    try {
      const raw = localStorage.getItem(AI_CONFIG_STORAGE_KEY);
      if (!raw) {
        return { ...DEFAULT_AI_CONFIG };
      }

      const parsed = JSON.parse(raw) as Partial<AiConfig>;
      return {
        apiKey: typeof parsed.apiKey === 'string' ? parsed.apiKey.trim() : '',
        baseUrl:
          typeof parsed.baseUrl === 'string' && parsed.baseUrl.trim().length > 0
            ? parsed.baseUrl.trim()
            : DEFAULT_AI_BASE_URL,
        model:
          typeof parsed.model === 'string' && parsed.model.trim().length > 0
            ? parsed.model.trim()
            : DEFAULT_AI_MODEL,
      };
    } catch {
      return { ...DEFAULT_AI_CONFIG };
    }
  }

  private persistToStorage(config: AiConfig): void {
    if (typeof localStorage === 'undefined') {
      return;
    }

    try {
      localStorage.setItem(AI_CONFIG_STORAGE_KEY, JSON.stringify(config));
    } catch {
      // Ignore storage quota or privacy mode errors.
    }
  }
}
