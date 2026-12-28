import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';
import { AuthService } from '../auth/auth.service';
import { isAccountBlockedError } from '../models/problem-details.model';

export const credentialsInterceptor: HttpInterceptorFn = (req, next) => {
  const router = inject(Router);
  const auth = inject(AuthService);

  const cloned = req.clone({ withCredentials: true });

  return next(cloned).pipe(
    catchError((error: unknown) => {
      if (isAccountBlockedError(error)) {
        auth.markBlocked();
        if (!router.url.startsWith('/login')) {
          void router.navigate(['/login'], { queryParams: { error: 'account_blocked' } });
        }
      }
      return throwError(() => error);
    })
  );
};
