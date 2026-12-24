import { HttpErrorResponse } from '@angular/common/http';
import { extractProblemMessage, extractProblemMessages } from './problem-details.model';

describe('problem-details helpers', () => {
  it('extracts validation error messages when present', () => {
    const err = new HttpErrorResponse({
      status: 400,
      error: {
        title: 'One or more validation errors occurred.',
        errors: {
          Title: ['Title is required.'],
          TargetDeadline: ['Deadline must be in the future.'],
        },
      },
    });

    expect(extractProblemMessages(err)).toEqual([
      'Title is required.',
      'Deadline must be in the future.',
    ]);
  });

  it('extracts detail message when errors dictionary is absent', () => {
    const err = new HttpErrorResponse({
      status: 404,
      error: {
        title: 'Not Found',
        detail: 'Study plan was not found.',
      },
    });

    expect(extractProblemMessage(err)).toBe('Study plan was not found.');
  });
});
