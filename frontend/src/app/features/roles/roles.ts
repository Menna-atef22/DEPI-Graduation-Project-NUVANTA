import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';

import { ApiService } from '../../core/api/api.service';
import { errorMessage } from '../../core/api/error';
import { Permission, RoleDetail } from '../../core/api/models';
import { AuthService } from '../../core/auth/auth.service';
import { Alert } from '../../shared/components/alert/alert';
import { PageHeader } from '../../shared/components/page-header/page-header';

interface PermissionGroup { area: string; items: Permission[]; }

@Component({
  selector: 'app-roles',
  standalone: true,
  imports: [FormsModule, Alert, PageHeader],
  templateUrl: './roles.html',
})
export class Roles {
  private readonly api = inject(ApiService);
  private readonly auth = inject(AuthService);

  readonly roles = signal<RoleDetail[]>([]);
  readonly permissions = signal<Permission[]>([]);
  readonly error = signal('');
  readonly notice = signal('');
  readonly canManage = computed(() => this.auth.hasPermission('Roles.Manage'));
  readonly scopes = ['All', 'Company', 'Department', 'Warehouse', 'Own'];

  /** Permissions grouped by area ("Budget.View" -> Budget) for a readable matrix. */
  readonly groups = computed<PermissionGroup[]>(() => {
    const map = new Map<string, Permission[]>();
    for (const p of this.permissions()) {
      const area = p.permissionName.includes('.') ? p.permissionName.split('.')[0] : 'Other';
      map.set(area, [...(map.get(area) ?? []), p]);
    }
    return [...map.entries()].map(([area, items]) => ({ area, items }));
  });

  readonly selected = signal<RoleDetail | null>(null);
  granted = new Set<string>();

  readonly showCreate = signal(false);
  form = { roleName: '', description: '', hierarchyLevel: 5 as number | null, dataScope: 'Own', reportsToRoleID: null as number | null };

  constructor() {
    this.load();
    this.api.permissions().subscribe({ next: (p) => this.permissions.set(p), error: (e) => this.error.set(errorMessage(e)) });
  }

  load(): void {
    this.api.roles().subscribe({ next: (r) => this.roles.set(r), error: (e) => this.error.set(errorMessage(e)) });
  }

  /** Global (company-less) roles are shared and cannot be edited from a company. */
  editable(role: RoleDetail): boolean { return this.canManage() && role.companyID !== null; }

  /** You can only switch ON a permission you hold yourself; you may always switch one off. */
  canGrant(name: string): boolean { return this.auth.hasPermission(name); }

  open(role: RoleDetail): void {
    this.error.set(''); this.notice.set('');
    this.selected.set(role);
    this.granted = new Set(role.permissions);
  }

  isOn(name: string): boolean { return this.granted.has(name); }

  toggle(name: string, on: boolean): void {
    const next = new Set(this.granted);
    if (on) next.add(name); else next.delete(name);
    this.granted = next;
  }

  savePermissions(): void {
    const role = this.selected();
    if (!role) return;
    this.error.set(''); this.notice.set('');
    const ids = this.permissions().filter((p) => this.granted.has(p.permissionName)).map((p) => p.permissionID);
    this.api.setRolePermissions(role.roleID, ids).subscribe({
      next: (updated) => { this.selected.set(updated); this.notice.set('Permissions saved. People with this role get them the next time they sign in.'); this.load(); },
      error: (e) => this.error.set(errorMessage(e)),
    });
  }

  create(): void {
    this.error.set(''); this.notice.set('');
    const f = this.form;
    if (!f.roleName.trim()) { this.error.set('Role name is required.'); return; }
    if (f.hierarchyLevel === null || f.hierarchyLevel < 0 || f.hierarchyLevel > 5) { this.error.set('The level must be between 0 and 5.'); return; }
    this.api.saveRole(null, {
      roleName: f.roleName.trim(), description: f.description.trim() || null, hierarchyLevel: f.hierarchyLevel,
      reportsToRoleID: f.reportsToRoleID, isTechnicalOnly: false, dataScope: f.dataScope, permissionIds: [],
    }).subscribe({
      next: (r) => { this.showCreate.set(false); this.form = { roleName: '', description: '', hierarchyLevel: 5, dataScope: 'Own', reportsToRoleID: null }; this.notice.set(`Role "${r.roleName}" created without permissions. Open it to choose what it can do.`); this.load(); this.open(r); },
      error: (e) => this.error.set(errorMessage(e)),
    });
  }
}
