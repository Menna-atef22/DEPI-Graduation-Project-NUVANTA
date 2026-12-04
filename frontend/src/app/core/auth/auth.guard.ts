import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';

import { AuthService } from './auth.service';

/** Signed-in users only. */
export const authGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  return auth.isAuthenticated() ? true : inject(Router).createUrlTree(['/login']);
};

/** The login page is for signed-out users. */
export const guestGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  return auth.isAuthenticated() ? inject(Router).createUrlTree(['/dashboard']) : true;
};

/** Route data: `{ permissions: ['Budget.View'] }`. Any one of them is enough. */
export const permissionGuard: CanActivateFn = (route) => {
  const auth = inject(AuthService);
  const required = (route.data['permissions'] as string[] | undefined) ?? [];
  return auth.hasPermission(...required) ? true : inject(Router).createUrlTree(['/dashboard']);
};
