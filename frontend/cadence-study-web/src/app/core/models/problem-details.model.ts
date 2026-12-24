import { HttpErrorResponse } from '@angular/common/http';

export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  instance?: string;
  errors?: Record<string, string[]>;
}

export function isProblemDetails(value: unknown): value is ProblemDetails {
  return (
    typeof value === 'object' &&
    value !== null &&
    ('title' in value || 'detail' in value || 'errors' in value || 'status' in value)
  );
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
