import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth.service';

export const authGuard: CanActivateFn = async (_route, state) => {
  const auth = inject(AuthService);
  const router = inject(Router);

  await auth.ensureSessionLoaded();

  if (auth.isBlocked()) {
    return router.createUrlTree(['/login'], { queryParams: { error: 'account_blocked' } });
  }

  if (!auth.isAuthenticated()) {
    return router.createUrlTree(['/login'], {
      queryParams: state.url && state.url !== '/login' ? { returnUrl: state.url } : {},
    });
  }

  return true;
};

export const adminGuard: CanActivateFn = async (_route, state) => {
  const auth = inject(AuthService);
  const router = inject(Router);

  await auth.ensureSessionLoaded();

  if (auth.isBlocked()) {
    return router.createUrlTree(['/login'], { queryParams: { error: 'account_blocked' } });
  }

  if (!auth.isAuthenticated()) {
    return router.createUrlTree(['/login'], { queryParams: { returnUrl: state.url } });
  }

  if (!auth.isAdmin()) {
    return router.createUrlTree(['/today']);
  }

  return true;
};
