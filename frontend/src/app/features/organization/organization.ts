import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';

import { ApiService } from '../../core/api/api.service';
import { errorMessage } from '../../core/api/error';
import { CostCenter, Department } from '../../core/api/models';
import { AuthService } from '../../core/auth/auth.service';
import { Alert } from '../../shared/components/alert/alert';
import { PageHeader } from '../../shared/components/page-header/page-header';

@Component({
  selector: 'app-organization',
  standalone: true,
  imports: [FormsModule, Alert, PageHeader],
  templateUrl: './organization.html',
})
export class Organization {
  private readonly api = inject(ApiService);
  private readonly auth = inject(AuthService);

  readonly departments = signal<Department[]>([]);
  readonly costCenters = signal<CostCenter[]>([]);
  readonly error = signal('');
  readonly notice = signal('');
  readonly canManage = computed(() => this.auth.hasPermission('Organization.Manage'));

  readonly editing = signal(false);
  private editId: number | null = null;
  form = { departmentName: '', description: '', parentDepartmentID: null as number | null };

  constructor() { this.load(); }

  load(): void {
    this.api.departments().subscribe({ next: (d) => this.departments.set(Array.isArray(d) ? d : d.items), error: (e) => this.error.set(errorMessage(e)) });
    this.api.costCenters().subscribe({ next: (c) => this.costCenters.set(c), error: () => undefined });
  }

  parentName(id: number | null): string { return this.departments().find((d) => d.departmentID === id)?.departmentName ?? '—'; }

  startNew(): void {
    this.editId = null;
    this.form = { departmentName: '', description: '', parentDepartmentID: null };
    this.editing.set(true);
  }

  edit(d: Department): void {
    this.editId = d.departmentID;
    this.form = { departmentName: d.departmentName, description: d.description ?? '', parentDepartmentID: d.parentDepartmentID };
    this.editing.set(true);
  }

  save(): void {
    this.error.set(''); this.notice.set('');
    const f = this.form;
    if (!f.departmentName.trim()) { this.error.set('Department name is required.'); return; }
    if (this.editId !== null && f.parentDepartmentID === this.editId) { this.error.set('A department cannot be its own parent.'); return; }
    const current = this.departments().find((d) => d.departmentID === this.editId);
    const body = { branchID: current?.branchID ?? null, parentDepartmentID: f.parentDepartmentID, departmentName: f.departmentName.trim(), description: f.description.trim() || null };
    (this.editId === null ? this.api.createDepartment(body) : this.api.updateDepartment(this.editId, body)).subscribe({
      next: () => { this.editing.set(false); this.notice.set('Department saved.'); this.load(); },
      error: (e) => this.error.set(errorMessage(e)),
    });
  }
}
