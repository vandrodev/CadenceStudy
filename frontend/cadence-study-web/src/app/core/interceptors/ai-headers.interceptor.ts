import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { environment } from '../../../environments/environment';
import { AiConfigService } from '../ai-config/ai-config.service';

export const AI_API_KEY_HEADER = 'X-Ai-Api-Key';
export const AI_BASE_URL_HEADER = 'X-Ai-Base-Url';
export const AI_MODEL_HEADER = 'X-Ai-Model';

export const aiHeadersInterceptor: HttpInterceptorFn = (req, next) => {
  if (!req.url.startsWith(environment.apiBaseUrl)) {
    return next(req);
  }

  const aiConfigService = inject(AiConfigService);
  const config = aiConfigService.config();
  const apiKey = config.apiKey.trim();

  if (!apiKey) {
    return next(req);
  }

  const headers: Record<string, string> = {
    [AI_API_KEY_HEADER]: apiKey,
    [AI_BASE_URL_HEADER]: config.baseUrl.trim(),
    [AI_MODEL_HEADER]: config.model.trim(),
  };

  return next(req.clone({ setHeaders: headers }));
};
