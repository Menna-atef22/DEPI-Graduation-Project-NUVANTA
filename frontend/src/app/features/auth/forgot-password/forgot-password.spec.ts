import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';

import { AuthService } from '../../../core/auth/auth.service';
import { ForgotPassword } from './forgot-password';

describe('ForgotPassword', () => {
  const forgotPassword = vi.fn((_email: string) => of({ message: 'If an account with that email exists, instructions were issued.' }));

  function setup() {
    forgotPassword.mockClear();
    TestBed.configureTestingModule({ providers: [provideRouter([]), { provide: AuthService, useValue: { forgotPassword } }] });
    return TestBed.createComponent(ForgotPassword).componentInstance;
  }

  it('needs an email before it asks the server', () => {
    const page = setup();
    page.email = '  ';
    page.submit();
    expect(forgotPassword).not.toHaveBeenCalled();
    expect(page.error()).toMatch(/email/i);
  });

  it('shows the server answer, which is the same for every address', () => {
    const page = setup();
    page.email = ' mona@x.com ';
    page.submit();
    expect(forgotPassword).toHaveBeenCalledWith('mona@x.com');
    expect(page.sent()).toContain('If an account');
    expect(page.busy()).toBe(false);
  });

  it('shows an error when the request itself fails', () => {
    const page = setup();
    forgotPassword.mockReturnValueOnce(throwError(() => new HttpErrorResponse({ status: 429, error: { title: 'Too Many Requests', detail: 'Too many requests. Please try again in a minute.' } })) as never);
    page.email = 'mona@x.com';
    page.submit();
    expect(page.error()).toContain('Too many requests');
    expect(page.sent()).toBe('');
  });
});
