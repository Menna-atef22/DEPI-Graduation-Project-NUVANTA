import { DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';

import { ApiService } from '../../core/api/api.service';
import { errorMessage } from '../../core/api/error';
import { Department, RoleDetail, UserListItem } from '../../core/api/models';
import { AuthService } from '../../core/auth/auth.service';
import { Alert } from '../../shared/components/alert/alert';
import { PageHeader } from '../../shared/components/page-header/page-header';
import { Pager } from '../../shared/components/pager/pager';
import { StatusBadge } from '../../shared/components/status-badge/status-badge';

@Component({
  selector: 'app-users',
  standalone: true,
  imports: [FormsModule, DatePipe, Alert, PageHeader, Pager, StatusBadge],
  templateUrl: './users.html',
  styleUrl: './users.css'
})
export class Users {
  private readonly api = inject(ApiService);
  readonly auth = inject(AuthService);

  readonly users = signal<UserListItem[]>([]);
  readonly total = signal(0);
  readonly page = signal(1);
  readonly pageSize = 15;
  search = '';
  readonly loading = signal(true);
  readonly error = signal('');
  readonly notice = signal('');

  readonly roles = signal<RoleDetail[]>([]);
  readonly departments = signal<Department[]>([]);
  readonly showCreate = signal(false);
  form = { firstName: '', lastName: '', email: '', password: '', departmentID: null as number | null, managerUserID: null as number | null, roleId: null as number | null };

  readonly canManage = computed(() => this.auth.hasPermission('Users.Manage'));

  constructor() {
    this.load();
    this.api.departments().subscribe({ next: (d) => this.departments.set(Array.isArray(d) ? d : d.items), error: () => undefined });
    if (this.auth.hasPermission('Roles.View')) this.api.roles().subscribe({ next: (r) => this.roles.set(r), error: () => undefined });
  }

  load(page = this.page()): void {
    this.page.set(page);
    this.loading.set(true);
    this.api.users({ search: this.search, page, pageSize: this.pageSize }).subscribe({
      next: (r) => { this.users.set(r.items); this.total.set(r.totalCount); this.loading.set(false); },
      error: (e) => { this.error.set(errorMessage(e)); this.loading.set(false); },
    });
  }

  create(): void {
    this.error.set(''); this.notice.set('');
    const f = this.form;
    if (!f.firstName.trim() || !f.lastName.trim() || !f.email.trim() || !f.password || !f.roleId) { this.error.set('Name, email, password and a role are required.'); return; }
    this.api.createUser({
      branchID: null, departmentID: f.departmentID, managerUserID: f.managerUserID,
      firstName: f.firstName.trim(), lastName: f.lastName.trim(), email: f.email.trim(), password: f.password, roleIds: [f.roleId],
    }).subscribe({
      next: () => {
        this.showCreate.set(false);
        this.form = { firstName: '', lastName: '', email: '', password: '', departmentID: null, managerUserID: null, roleId: null };
        this.notice.set('User created.');
        this.load(1);
      },
      error: (e) => this.error.set(errorMessage(e)),
    });
  }

  toggle(u: UserListItem): void {
    this.error.set(''); this.notice.set('');
    this.api.setUserActive(u.userID, !u.isActive).subscribe({
      next: () => { this.notice.set(`${u.firstName} ${u.lastName} ${u.isActive ? 'deactivated' : 'activated'}.`); this.load(); },
      error: (e) => this.error.set(errorMessage(e)),
    });
  }
}
