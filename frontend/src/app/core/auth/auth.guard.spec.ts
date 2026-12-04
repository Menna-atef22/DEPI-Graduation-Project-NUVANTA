import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, Router, UrlTree, provideRouter } from '@angular/router';

import { authGuard, guestGuard, permissionGuard } from './auth.guard';
import { AuthService } from './auth.service';

describe('guards', () => {
  const route = (permissions?: string[]) => ({ data: { permissions } }) as unknown as ActivatedRouteSnapshot;
  let signedIn = false;
  let permissions: string[] = [];

  beforeEach(() => {
    signedIn = false;
    permissions = [];
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: AuthService,
          useValue: {
            isAuthenticated: () => signedIn,
            hasPermission: (...names: string[]) => signedIn && (names.length === 0 || names.some((n) => permissions.includes(n))),
          },
        },
      ],
    });
  });

  const run = (guard: typeof authGuard, r = route()) => TestBed.runInInjectionContext(() => guard(r, {} as never));
  const target = (result: unknown) => (result instanceof UrlTree ? TestBed.inject(Router).serializeUrl(result) : result);

  it('authGuard sends signed-out users to login', () => {
    expect(target(run(authGuard))).toBe('/login');
    signedIn = true;
    expect(run(authGuard)).toBe(true);
  });

  it('guestGuard keeps signed-in users out of the login page', () => {
    expect(run(guestGuard)).toBe(true);
    signedIn = true;
    expect(target(run(guestGuard))).toBe('/dashboard');
  });

  it('permissionGuard needs one of the route permissions', () => {
    signedIn = true;
    permissions = ['Request.View'];
    expect(run(permissionGuard, route(['Budget.View']))).not.toBe(true);
    expect(run(permissionGuard, route(['Budget.View', 'Request.View']))).toBe(true);
    expect(run(permissionGuard, route(undefined))).toBe(true);
  });
});
