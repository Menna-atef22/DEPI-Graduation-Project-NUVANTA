import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';

import { authInterceptor } from './auth.interceptor';
import { AuthResponse } from './auth.models';
import { AuthService } from './auth.service';

const response = (token: string, permissions: string[] = ['Budget.View']): AuthResponse => ({
  accessToken: token, tokenType: 'Bearer', expiresAtUtc: '', refreshToken: 'r-' + token, refreshTokenExpiresAtUtc: '',
  user: { id: 7, displayName: 'Tester', email: 't@x.com', roles: ['Accountant'], permissions, scope: { companyId: 1, branchId: null, departmentId: null } },
});

describe('auth', () => {
  let auth: AuthService;
  let http: HttpClient;
  let backend: HttpTestingController;

  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideHttpClient(withInterceptors([authInterceptor])), provideHttpClientTesting()],
    });
    auth = TestBed.inject(AuthService);
    http = TestBed.inject(HttpClient);
    backend = TestBed.inject(HttpTestingController);
  });

  afterEach(() => backend.verify());

  function signIn(token = 'a1') {
    auth.login('t@x.com', 'pw').subscribe();
    backend.expectOne('/api/v1/auth/login').flush(response(token));
  }

  it('stores the session after login and exposes the user', () => {
    signIn();
    expect(auth.isAuthenticated()).toBe(true);
    expect(auth.user()?.displayName).toBe('Tester');
    expect(sessionStorage.getItem('nuvanta.session')).toContain('a1');
  });

  it('checks permissions: any listed one is enough, none listed means any signed-in user', () => {
    expect(auth.hasPermission()).toBe(false); // signed out
    signIn();
    expect(auth.hasPermission('Budget.View')).toBe(true);
    expect(auth.hasPermission('Users.Manage', 'Budget.View')).toBe(true);
    expect(auth.hasPermission('Users.Manage')).toBe(false);
    expect(auth.hasPermission()).toBe(true);
  });

  it('sends the bearer token to the API but not to login', () => {
    signIn('a1');
    http.get('/api/v1/budgets').subscribe();
    const req = backend.expectOne('/api/v1/budgets');
    expect(req.request.headers.get('Authorization')).toBe('Bearer a1');
    req.flush({});
  });

  it('refreshes once on a 401 and replays the request with the new token', () => {
    signIn('a1');
    let result: unknown;
    http.get('/api/v1/budgets').subscribe((r) => (result = r));

    backend.expectOne('/api/v1/budgets').flush({}, { status: 401, statusText: 'Unauthorized' });
    const refresh = backend.expectOne('/api/v1/auth/refresh');
    expect(refresh.request.body).toEqual({ refreshToken: 'r-a1' });
    refresh.flush(response('a2'));

    const replay = backend.expectOne('/api/v1/budgets');
    expect(replay.request.headers.get('Authorization')).toBe('Bearer a2');
    replay.flush({ ok: true });
    expect(result).toEqual({ ok: true });
  });

  it('parallel 401s share one refresh call', () => {
    signIn('a1');
    http.get('/api/v1/budgets').subscribe();
    http.get('/api/v1/users').subscribe();

    backend.expectOne('/api/v1/budgets').flush({}, { status: 401, statusText: 'Unauthorized' });
    backend.expectOne('/api/v1/users').flush({}, { status: 401, statusText: 'Unauthorized' });
    backend.expectOne('/api/v1/auth/refresh').flush(response('a2'));

    backend.expectOne('/api/v1/budgets').flush({});
    backend.expectOne('/api/v1/users').flush({});
  });

  it('ends the session and goes to login when the refresh fails', () => {
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    signIn('a1');
    let failed = false;
    http.get('/api/v1/budgets').subscribe({ error: () => (failed = true) });

    backend.expectOne('/api/v1/budgets').flush({}, { status: 401, statusText: 'Unauthorized' });
    backend.expectOne('/api/v1/auth/refresh').flush({}, { status: 401, statusText: 'Unauthorized' });

    expect(failed).toBe(true);
    expect(auth.isAuthenticated()).toBe(false);
    expect(sessionStorage.getItem('nuvanta.session')).toBeNull();
    expect(navigate).toHaveBeenCalledWith(['/login']);
  });

  it('does not touch a 403 (permission problems are not session problems)', () => {
    signIn('a1');
    let status = 0;
    http.get('/api/v1/users').subscribe({ error: (e) => (status = e.status) });
    backend.expectOne('/api/v1/users').flush({}, { status: 403, statusText: 'Forbidden' });
    expect(status).toBe(403);
    expect(auth.isAuthenticated()).toBe(true);
  });

  it('logout clears the local session even if the server call fails', () => {
    vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    signIn('a1');
    auth.logout();
    backend.expectOne('/api/v1/auth/logout').flush({}, { status: 500, statusText: 'err' });
    expect(auth.isAuthenticated()).toBe(false);
  });
});
