import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';

import { errorMessage } from '../../core/api/error';
import { AuthService } from '../../core/auth/auth.service';
import { Alert } from '../../shared/components/alert/alert';
import { PageHeader } from '../../shared/components/page-header/page-header';

@Component({
  selector: 'app-settings',
  standalone: true,
  imports: [FormsModule, Alert, PageHeader],
  templateUrl: './settings.html',
  styleUrl: './settings.css'
})
export class Settings {
  private readonly auth = inject(AuthService);

  readonly user = this.auth.user;
  readonly permissionCount = computed(() => this.user()?.permissions.length ?? 0);
  readonly error = signal('');
  readonly notice = signal('');
  readonly busy = signal(false);
  form = { current: '', next: '', confirm: '' };

  changePassword(): void {
    this.error.set(''); this.notice.set('');
    const f = this.form;
    if (!f.current || !f.next) { this.error.set('Enter your current and your new password.'); return; }
    if (f.next !== f.confirm) { this.error.set('The new passwords do not match.'); return; }
    this.busy.set(true);
    this.auth.changePassword(f.current, f.next).subscribe({
      next: () => { this.busy.set(false); this.form = { current: '', next: '', confirm: '' }; this.notice.set('Password changed.'); },
      error: (e) => { this.busy.set(false); this.error.set(errorMessage(e)); },
    });
  }
}
