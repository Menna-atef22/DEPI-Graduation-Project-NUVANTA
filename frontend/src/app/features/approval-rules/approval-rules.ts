import { DecimalPipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';

import { ApiService } from '../../core/api/api.service';
import { errorMessage } from '../../core/api/error';
import { ApprovalRule, RoleDetail } from '../../core/api/models';
import { AuthService } from '../../core/auth/auth.service';
import { Alert } from '../../shared/components/alert/alert';
import { PageHeader } from '../../shared/components/page-header/page-header';
import { StatusBadge } from '../../shared/components/status-badge/status-badge';

interface StepRow { stepType: 'DirectManager' | 'Role'; requiredRoleID: number | null; isRequired: boolean; }

@Component({
  selector: 'app-approval-rules',
  standalone: true,
  imports: [FormsModule, DecimalPipe, Alert, PageHeader, StatusBadge],
  templateUrl: './approval-rules.html',
})
export class ApprovalRules {
  private readonly api = inject(ApiService);
  private readonly auth = inject(AuthService);

  readonly rules = signal<ApprovalRule[]>([]);
  readonly roles = signal<RoleDetail[]>([]);
  readonly loading = signal(true);
  readonly error = signal('');
  readonly notice = signal('');
  readonly canConfigure = computed(() => this.auth.hasPermission('Approval.Configure'));

  readonly editing = signal(false);
  private editId: number | null = null;
  form = { ruleName: '', minAmount: 0 as number | null, maxAmount: null as number | null, priority: 1, isActive: true };
  steps: StepRow[] = [];

  constructor() {
    this.load();
    if (this.auth.hasPermission('Roles.View')) this.api.roles().subscribe({ next: (r) => this.roles.set(r), error: () => undefined });
  }

  load(): void {
    this.loading.set(true);
    this.api.approvalRules().subscribe({
      next: (r) => { this.rules.set(r); this.loading.set(false); },
      error: (e) => { this.error.set(errorMessage(e)); this.loading.set(false); },
    });
  }

  startNew(): void {
    this.editId = null;
    this.form = { ruleName: '', minAmount: 0, maxAmount: null, priority: this.rules().length + 1, isActive: true };
    this.steps = [{ stepType: 'DirectManager', requiredRoleID: null, isRequired: true }];
    this.editing.set(true);
  }

  edit(r: ApprovalRule): void {
    this.editId = r.approvalRuleID;
    this.form = { ruleName: r.ruleName, minAmount: r.minAmount, maxAmount: r.maxAmount, priority: r.priority, isActive: r.isActive };
    this.steps = r.steps.map((s) => ({ stepType: s.stepType as StepRow['stepType'], requiredRoleID: s.requiredRoleID, isRequired: s.isRequired }));
    this.editing.set(true);
  }

  addStep(): void { this.steps = [...this.steps, { stepType: 'Role', requiredRoleID: null, isRequired: true }]; }
  removeStep(i: number): void { this.steps = this.steps.filter((_, idx) => idx !== i); }
  move(i: number, delta: number): void {
    const j = i + delta;
    if (j < 0 || j >= this.steps.length) return;
    const copy = [...this.steps];
    [copy[i], copy[j]] = [copy[j], copy[i]];
    this.steps = copy;
  }

  save(): void {
    this.error.set(''); this.notice.set('');
    const f = this.form;
    if (!f.ruleName.trim() || f.minAmount === null || f.minAmount < 0) { this.error.set('Enter a name and a minimum amount of zero or more.'); return; }
    if (f.maxAmount !== null && f.maxAmount <= f.minAmount) { this.error.set('The maximum must be greater than the minimum (leave it empty for "no limit").'); return; }
    if (this.steps.length === 0) { this.error.set('Add at least one approval step.'); return; }
    if (this.steps.some((s) => s.stepType === 'Role' && !s.requiredRoleID)) { this.error.set('Choose a role for every role step.'); return; }

    this.api.saveApprovalRule(this.editId, {
      ruleName: f.ruleName.trim(), entityType: 'PurchaseRequest', minAmount: f.minAmount, maxAmount: f.maxAmount, priority: f.priority, isActive: f.isActive,
      steps: this.steps.map((s, i) => ({ stepNumber: i + 1, stepType: s.stepType, requiredRoleID: s.stepType === 'Role' ? s.requiredRoleID : null, isRequired: s.isRequired })),
    }).subscribe({
      next: () => { this.editing.set(false); this.notice.set('Rule saved. It applies to requests submitted from now on.'); this.load(); },
      error: (e) => this.error.set(errorMessage(e)),
    });
  }

  toggle(r: ApprovalRule): void {
    this.error.set(''); this.notice.set('');
    this.api.setApprovalRuleActive(r.approvalRuleID, !r.isActive).subscribe({
      next: () => { this.notice.set(`Rule "${r.ruleName}" ${r.isActive ? 'deactivated' : 'activated'}.`); this.load(); },
      error: (e) => this.error.set(errorMessage(e)),
    });
  }

  chain(r: ApprovalRule): string {
    return r.steps.map((s) => (s.stepType === 'DirectManager' ? 'Direct manager' : (s.requiredRoleName ?? 'Role'))).join(' → ');
  }
}
