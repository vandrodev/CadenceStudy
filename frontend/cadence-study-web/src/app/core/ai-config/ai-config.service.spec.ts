import { TestBed } from '@angular/core/testing';
import {
  AI_CONFIG_STORAGE_KEY,
  DEFAULT_AI_BASE_URL,
  DEFAULT_AI_MODEL,
} from './ai-config.model';
import { AiConfigService } from './ai-config.service';

describe('AiConfigService', () => {
  beforeEach(() => {
    localStorage.removeItem(AI_CONFIG_STORAGE_KEY);
    TestBed.configureTestingModule({});
  });

  it('initializes with default baseUrl and model and BYOK inactive', () => {
    const service = TestBed.inject(AiConfigService);
    expect(service.isByokActive()).toBe(false);
    expect(service.config().baseUrl).toBe(DEFAULT_AI_BASE_URL);
    expect(service.config().model).toBe(DEFAULT_AI_MODEL);
  });

  it('persists config and activates BYOK when apiKey is set', () => {
    const service = TestBed.inject(AiConfigService);
    service.saveConfig({ apiKey: '  nvapi-test-key  ' });

    expect(service.isByokActive()).toBe(true);
    expect(service.config().apiKey).toBe('nvapi-test-key');

    const stored = JSON.parse(localStorage.getItem(AI_CONFIG_STORAGE_KEY) ?? '{}');
    expect(stored.apiKey).toBe('nvapi-test-key');
  });

  it('clears apiKey and resets defaults', () => {
    const service = TestBed.inject(AiConfigService);
    service.saveConfig({ apiKey: 'nvapi-123', model: 'custom/model' });
    service.clearApiKey();
    expect(service.isByokActive()).toBe(false);
    expect(service.config().model).toBe('custom/model');

    service.resetConfig();
    expect(service.config().model).toBe(DEFAULT_AI_MODEL);
  });
});
