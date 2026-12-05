import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';

import { errorMessage } from '../../../core/api/error';
import { AuthService } from '../../../core/auth/auth.service';

@Component({
  selector: 'app-forgot-password',
  standalone: true,
  imports: [FormsModule, RouterLink],
  templateUrl: './forgot-password.html',
})
export class ForgotPassword {
  private readonly auth = inject(AuthService);

  email = '';
  readonly busy = signal(false);
  readonly error = signal('');
  /** The server's answer is the same for every address, so the page never says whether the account exists. */
  readonly sent = signal('');

  submit(): void {
    if (!this.email.trim()) { this.error.set('Enter your email address.'); return; }
    this.error.set(''); this.busy.set(true);
    this.auth.forgotPassword(this.email.trim()).subscribe({
      next: (r) => { this.busy.set(false); this.sent.set(r.message); },
      error: (e) => { this.busy.set(false); this.error.set(errorMessage(e)); },
    });
  }
}
