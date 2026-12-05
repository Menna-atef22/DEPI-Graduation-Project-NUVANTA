import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';

import { errorMessage } from '../../../core/api/error';
import { AuthService } from '../../../core/auth/auth.service';

/** Opened from the link in the reset email: /reset-password?email=...&token=... */
@Component({
  selector: 'app-reset-password',
  standalone: true,
  imports: [FormsModule, RouterLink],
  templateUrl: './reset-password.html',
})
export class ResetPassword {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly query = inject(ActivatedRoute).snapshot.queryParamMap;

  readonly email = this.query.get('email') ?? '';
  private readonly token = this.query.get('token') ?? '';
  /** Without both parts the link is incomplete: say so instead of showing a form that cannot work. */
  readonly validLink = !!this.email && !!this.token;

  password = '';
  confirm = '';
  readonly busy = signal(false);
  readonly error = signal('');

  /** The same rules the API enforces: 8+ characters with upper case, lower case, a digit and a symbol. */
  static weak(password: string): boolean {
    return password.length < 8 || !/[A-Z]/.test(password) || !/[a-z]/.test(password) || !/\d/.test(password) || !/[^A-Za-z0-9]/.test(password);
  }

  submit(): void {
    if (ResetPassword.weak(this.password)) { this.error.set('Use at least 8 characters with upper case, lower case, a digit and a symbol.'); return; }
    if (this.password !== this.confirm) { this.error.set('The two passwords do not match.'); return; }
    this.error.set(''); this.busy.set(true);
    this.auth.resetPassword(this.email, this.token, this.password).subscribe({
      next: () => void this.router.navigate(['/login'], { queryParams: { reset: 1 } }),
      error: (e) => { this.busy.set(false); this.error.set(errorMessage(e)); },
    });
  }
}
