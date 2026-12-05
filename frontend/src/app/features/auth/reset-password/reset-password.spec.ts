import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router, convertToParamMap, provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';

import { AuthService } from '../../../core/auth/auth.service';
import { ResetPassword } from './reset-password';

describe('ResetPassword', () => {
  const resetPassword = vi.fn((_e: string, _t: string, _p: string) => of(void 0));

  function setup(params: Record<string, string>) {
    resetPassword.mockClear();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: AuthService, useValue: { resetPassword } },
        { provide: ActivatedRoute, useValue: { snapshot: { queryParamMap: convertToParamMap(params) } } },
      ],
    });
    return TestBed.createComponent(ResetPassword).componentInstance;
  }

  it('reads the email and token from the link and flags an incomplete one', () => {
    expect(setup({ email: 'mona@x.com', token: 'abc' }).validLink).toBe(true);
  });

  it('flags a link without a token', () => {
    expect(setup({ email: 'mona@x.com' }).validLink).toBe(false);
  });

  it('applies the same password rules as the API', () => {
    expect(ResetPassword.weak('short1A!')).toBe(false);
    for (const bad of ['Sh0rt!', 'alllowercase1!', 'ALLUPPERCASE1!', 'NoDigits!!!', 'NoSymbol123A']) expect(ResetPassword.weak(bad)).toBe(true);
  });

  it('does not call the server for a weak password or a mismatch', () => {
    const page = setup({ email: 'mona@x.com', token: 'abc' });
    page.password = 'weak'; page.confirm = 'weak';
    page.submit();
    expect(page.error()).toMatch(/at least 8/i);

    page.password = 'G00d!Passw0rd'; page.confirm = 'Different1!';
    page.submit();
    expect(page.error()).toMatch(/do not match/i);
    expect(resetPassword).not.toHaveBeenCalled();
  });

  it('sends the link values with the new password and goes to sign in', () => {
    const page = setup({ email: 'mona@x.com', token: 'abc' });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    page.password = 'G00d!Passw0rd'; page.confirm = 'G00d!Passw0rd';
    page.submit();
    expect(resetPassword).toHaveBeenCalledWith('mona@x.com', 'abc', 'G00d!Passw0rd');
    expect(navigate).toHaveBeenCalledWith(['/login'], { queryParams: { reset: 1 } });
  });

  it('shows the server message when the token is expired or used', () => {
    const page = setup({ email: 'mona@x.com', token: 'abc' });
    resetPassword.mockReturnValueOnce(throwError(() => new HttpErrorResponse({ status: 400, error: { title: 'Bad Request', detail: 'Invalid or expired reset token.' } })) as never);
    page.password = 'G00d!Passw0rd'; page.confirm = 'G00d!Passw0rd';
    page.submit();
    expect(page.error()).toContain('Invalid or expired');
    expect(page.busy()).toBe(false);
  });
});
