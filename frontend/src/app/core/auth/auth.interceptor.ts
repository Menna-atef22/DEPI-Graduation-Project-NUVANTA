import { HttpErrorResponse, HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, switchMap, throwError } from 'rxjs';

import { environment } from '../config/environment';
import { AuthService } from './auth.service';

const isAuthCall = (url: string) => /\/auth\/(login|refresh|register|forgot-password|reset-password)$/.test(url);
const isOurApi = (url: string) => url.startsWith(environment.apiBaseUrl);

const withToken = (req: HttpRequest<unknown>, token: string | null) =>
  token ? req.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : req;

/** Adds the bearer token to API calls; on a 401 it refreshes once and replays the request. */
export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const auth = inject(AuthService);
  if (!isOurApi(req.url) || isAuthCall(req.url)) return next(req);

  return next(withToken(req, auth.accessToken())).pipe(
    catchError((error: unknown) => {
      if (!(error instanceof HttpErrorResponse) || error.status !== 401 || !auth.isAuthenticated()) {
        return throwError(() => error);
      }
      return auth.refresh().pipe(
        switchMap((r) => next(withToken(req, r.accessToken))),
        catchError((refreshError: unknown) => {
          auth.expire();
          return throwError(() => refreshError);
        }),
      );
    }),
  );
};
