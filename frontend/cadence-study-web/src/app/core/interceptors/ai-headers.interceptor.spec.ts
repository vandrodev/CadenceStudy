import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { environment } from '../../../environments/environment';
import { AI_CONFIG_STORAGE_KEY } from '../ai-config/ai-config.model';
import { AiConfigService } from '../ai-config/ai-config.service';
import {
  AI_API_KEY_HEADER,
  AI_BASE_URL_HEADER,
  AI_MODEL_HEADER,
  aiHeadersInterceptor,
} from './ai-headers.interceptor';

describe('aiHeadersInterceptor', () => {
  let http: HttpClient;
  let httpMock: HttpTestingController;
  let aiConfigService: AiConfigService;

  beforeEach(() => {
    localStorage.removeItem(AI_CONFIG_STORAGE_KEY);
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([aiHeadersInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpClient);
    httpMock = TestBed.inject(HttpTestingController);
    aiConfigService = TestBed.inject(AiConfigService);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('does not attach AI headers when apiKey is empty', () => {
    http.get(`${environment.apiBaseUrl}/api/study-plans`).subscribe();
    const req = httpMock.expectOne(`${environment.apiBaseUrl}/api/study-plans`);
    expect(req.request.headers.has(AI_API_KEY_HEADER)).toBe(false);
    req.flush({ items: [] });
  });

  it('attaches X-Ai-* headers to API requests when apiKey is configured', () => {
    aiConfigService.saveConfig({
      apiKey: 'nvapi-secret',
      baseUrl: 'https://integrate.api.nvidia.com/v1',
      model: 'meta/llama-3.1-8b-instruct',
    });

    http.get(`${environment.apiBaseUrl}/api/study-plans`).subscribe();
    const req = httpMock.expectOne(`${environment.apiBaseUrl}/api/study-plans`);
    expect(req.request.headers.get(AI_API_KEY_HEADER)).toBe('nvapi-secret');
    expect(req.request.headers.get(AI_BASE_URL_HEADER)).toBe('https://integrate.api.nvidia.com/v1');
    expect(req.request.headers.get(AI_MODEL_HEADER)).toBe('meta/llama-3.1-8b-instruct');
    req.flush({ items: [] });
  });
});
