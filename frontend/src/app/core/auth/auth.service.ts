import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, catchError, finalize, map, of, shareReplay, tap, throwError } from 'rxjs';

import { environment } from '../config/environment';
import { AuthResponse, AuthUser, Session } from './auth.models';

const STORAGE_KEY = 'nuvanta.session';

/**
 * Holds the signed-in session. Tokens live in sessionStorage (cleared when the tab closes) and are only ever
 * sent to our own API by the interceptor. Permissions here only decide what the UI shows: the API enforces them.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly base = `${environment.apiBaseUrl}/auth`;

  private readonly session = signal<Session | null>(this.restore());
  private refreshInFlight$: Observable<AuthResponse> | null = null;

  readonly user = computed<AuthUser | null>(() => this.session()?.user ?? null);
  readonly isAuthenticated = computed(() => this.session() !== null);

  accessToken(): string | null {
    return this.session()?.accessToken ?? null;
  }

  login(email: string, password: string): Observable<AuthResponse> {
    return this.http.post<AuthResponse>(`${this.base}/login`, { email, password }).pipe(tap((r) => this.store(r)));
  }

  /** One refresh at a time: parallel 401s share the same request. */
  refresh(): Observable<AuthResponse> {
    const refreshToken = this.session()?.refreshToken;
    if (!refreshToken) return throwError(() => new Error('No refresh token'));

    this.refreshInFlight$ ??= this.http.post<AuthResponse>(`${this.base}/refresh`, { refreshToken }).pipe(
      tap((r) => this.store(r)),
      finalize(() => (this.refreshInFlight$ = null)),
      shareReplay(1),
    );
    return this.refreshInFlight$;
  }

  logout(redirect = true): void {
    const refreshToken = this.session()?.refreshToken;
    if (refreshToken) {
      // best effort: the local session is cleared whatever the server answers
      this.http.post(`${this.base}/logout`, { refreshToken }).pipe(catchError(() => of(null))).subscribe();
    }
    this.clear();
    if (redirect) void this.router.navigate(['/login']);
  }

  /** The session ended on the server side (refresh failed): drop it without calling the API. */
  expire(): void {
    this.clear();
    void this.router.navigate(['/login']);
  }

  /** Asks for a reset link. The answer is always the same, whether or not the address has an account. */
  forgotPassword(email: string): Observable<{ message: string; devResetToken?: string | null }> {
    return this.http.post<{ message: string; devResetToken?: string | null }>(`${this.base}/forgot-password`, { email });
  }

  resetPassword(email: string, token: string, newPassword: string): Observable<void> {
    return this.http.post(`${this.base}/reset-password`, { email, token, newPassword }).pipe(map(() => void 0));
  }

  changePassword(currentPassword: string, newPassword: string): Observable<void> {
    return this.http.post(`${this.base}/change-password`, { currentPassword, newPassword }).pipe(map(() => void 0));
  }

  /** True when the user holds at least one of the permissions (no names given = any signed-in user). */
  hasPermission(...names: string[]): boolean {
    const user = this.user();
    if (!user) return false;
    if (names.length === 0) return true;
    return names.some((n) => user.permissions.includes(n));
  }

  private store(response: AuthResponse): void {
    const session: Session = {
      accessToken: response.accessToken,
      refreshToken: response.refreshToken,
      user: response.user,
    };
    this.session.set(session);
    sessionStorage.setItem(STORAGE_KEY, JSON.stringify(session));
  }

  private clear(): void {
    this.session.set(null);
    sessionStorage.removeItem(STORAGE_KEY);
  }

  private restore(): Session | null {
    try {
      const raw = sessionStorage.getItem(STORAGE_KEY);
      return raw ? (JSON.parse(raw) as Session) : null;
    } catch {
      return null;
    }
  }
}
