import { HttpErrorResponse, HttpHeaders } from '@angular/common/http';
import { extractProblemMessage, extractRateLimitInfo, isAccountBlockedError } from '../models/problem-details.model';

describe('MVP ProblemDetails helpers', () => {
  it('detects account_blocked 403 errors', () => {
    const blocked = new HttpErrorResponse({
      status: 403,
      error: { status: 403, title: 'Forbidden', code: 'account_blocked' },
    });
    const other403 = new HttpErrorResponse({
      status: 403,
      error: { status: 403, title: 'Forbidden' },
    });

    expect(isAccountBlockedError(blocked)).toBe(true);
    expect(isAccountBlockedError(other403)).toBe(false);
  });

  it('extracts Retry-After and limitType metadata from 429 responses', () => {
    const rateLimited = new HttpErrorResponse({
      status: 429,
      headers: new HttpHeaders({ 'Retry-After': '15' }),
      error: {
        status: 429,
        title: 'Rate or quota limit exceeded',
        detail: 'Daily AI request quota reached.',
        retryAfterSeconds: 15,
        limitType: 'user_daily_requests',
      },
    });

    const info = extractRateLimitInfo(rateLimited);
    expect(info).not.toBeNull();
    expect(info?.retryAfterSeconds).toBe(15);
    expect(info?.limitType).toBe('user_daily_requests');
    expect(extractProblemMessage(rateLimited)).toContain('Daily AI request quota reached.');
  });
});
