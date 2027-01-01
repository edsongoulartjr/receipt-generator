import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth.service';

export const authGuard: CanActivateFn = () => {
  const authService = inject(AuthService);
  const router = inject(Router);

  if (authService.isAuthenticated()) {
    return true;
  }

  return router.createUrlTree(['/login']);
};

// Quem já tem sessão vai direto para os recibos, sem passar pelo login
export const guestGuard: CanActivateFn = () => {
  return inject(AuthService).canResumeSession()
    ? inject(Router).createUrlTree(['/receipts'])
    : true;
};

export const adminGuard: CanActivateFn = () => {
  const authService = inject(AuthService);
  const router = inject(Router);

  if (!authService.isAuthenticated()) {
    return router.createUrlTree(['/login']);
  }

  if (authService.isAdminOrAbove()) {
    return true;
  }

  return router.createUrlTree(['/receipts']);
};
