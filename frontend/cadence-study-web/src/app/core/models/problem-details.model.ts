import { HttpErrorResponse } from '@angular/common/http';

export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  instance?: string;
  code?: string;
  retryAfterSeconds?: number;
  retryAt?: string;
  limitType?: string;
  errors?: Record<string, string[]>;
}

export interface RateLimitInfo {
  retryAfterSeconds: number;
  retryAt?: string;
  limitType?: string;
  message: string;
}

export function isProblemDetails(value: unknown): value is ProblemDetails {
  return (
    typeof value === 'object' &&
    value !== null &&
    ('title' in value ||
      'detail' in value ||
      'errors' in value ||
      'status' in value ||
      'code' in value ||
      'limitType' in value)
  );
}

export function isAccountBlockedError(error: unknown): boolean {
  return (
    error instanceof HttpErrorResponse &&
    error.status === 403 &&
    isProblemDetails(error.error) &&
    error.error.code === 'account_blocked'
  );
}

export function extractRateLimitInfo(error: unknown): RateLimitInfo | null {
  if (!(error instanceof HttpErrorResponse) || error.status !== 429) {
    return null;
  }

  const headerValue = error.headers?.get('Retry-After');
  const headerSeconds = headerValue ? Number.parseInt(headerValue, 10) : Number.NaN;
  const problem = isProblemDetails(error.error) ? error.error : undefined;

  const retryAfterSeconds =
    typeof problem?.retryAfterSeconds === 'number' && problem.retryAfterSeconds > 0
      ? problem.retryAfterSeconds
      : Number.isFinite(headerSeconds) && headerSeconds > 0
        ? headerSeconds
        : 60;

  const baseMessage =
    problem?.detail?.trim() ||
    problem?.title?.trim() ||
    'Rate or quota limit exceeded. Please try again shortly.';

  const retrySuffix = problem?.retryAt
    ? ` Try again after ${new Date(problem.retryAt).toLocaleTimeString()}.`
    : ` Try again in ${retryAfterSeconds}s.`;

  return {
    retryAfterSeconds,
    retryAt: problem?.retryAt,
    limitType: problem?.limitType,
    message: `${baseMessage}${retrySuffix}`,
  };
}

export function extractValidationErrors(error: unknown): Record<string, string[]> {
  if (error instanceof HttpErrorResponse && isProblemDetails(error.error) && error.error.errors) {
    return error.error.errors;
  }

  return {};
}

export function extractProblemMessages(
  error: unknown,
  fallback = 'An unexpected error occurred. Please try again.'
): string[] {
  if (!(error instanceof HttpErrorResponse)) {
    return [fallback];
  }

  const rateLimit = extractRateLimitInfo(error);
  if (rateLimit) {
    return [rateLimit.message];
  }

  if (error.status === 0) {
    return ['Unable to reach the backend API. Make sure the server is running and try again.'];
  }

  if (isProblemDetails(error.error)) {
    const problem = error.error;
    const validationMessages = problem.errors
      ? Object.values(problem.errors)
          .flat()
          .map((message) => message.trim())
          .filter((message) => message.length > 0)
      : [];

    if (validationMessages.length > 0) {
      return validationMessages;
    }

    if (problem.detail && problem.detail.trim().length > 0) {
      return [problem.detail.trim()];
    }

    if (problem.title && problem.title.trim().length > 0) {
      return [problem.title.trim()];
    }
  }

  if (typeof error.error === 'string' && error.error.trim().length > 0) {
    return [error.error.trim()];
  }

  return [fallback];
}

export function extractProblemMessage(
  error: unknown,
  fallback = 'An unexpected error occurred. Please try again.'
): string {
  return extractProblemMessages(error, fallback)[0];
}
