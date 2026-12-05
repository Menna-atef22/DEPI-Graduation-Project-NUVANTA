import { DatePipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';

import { ApiService } from '../../core/api/api.service';
import { errorMessage } from '../../core/api/error';
import { AuditLog } from '../../core/api/models';
import { Alert } from '../../shared/components/alert/alert';
import { PageHeader } from '../../shared/components/page-header/page-header';
import { Pager } from '../../shared/components/pager/pager';

@Component({
  selector: 'app-audit',
  standalone: true,
  imports: [FormsModule, DatePipe, Alert, PageHeader, Pager],
  templateUrl: './audit.html',
})
export class Audit {
  private readonly api = inject(ApiService);

  readonly logs = signal<AuditLog[]>([]);
  readonly total = signal(0);
  readonly page = signal(1);
  readonly pageSize = 25;
  readonly loading = signal(true);
  readonly error = signal('');
  readonly selected = signal<AuditLog | null>(null);
  filter = { entityType: '', actionType: '', userId: null as number | null, fromDate: '', toDate: '' };

  constructor() { this.load(1); }

  load(page = this.page()): void {
    this.page.set(page);
    this.loading.set(true);
    const f = this.filter;
    this.api.auditLogs({ entityType: f.entityType.trim(), actionType: f.actionType.trim(), userId: f.userId, fromDate: f.fromDate, toDate: f.toDate, page, pageSize: this.pageSize }).subscribe({
      next: (r) => { this.logs.set(r.items); this.total.set(r.totalCount); this.loading.set(false); },
      error: (e) => { this.error.set(errorMessage(e)); this.loading.set(false); },
    });
  }

  reset(): void {
    this.filter = { entityType: '', actionType: '', userId: null, fromDate: '', toDate: '' };
    this.load(1);
  }

  /** Pretty-print the stored JSON when it parses; show it as it is otherwise. */
  pretty(json: string | null): string {
    if (!json) return '';
    try { return JSON.stringify(JSON.parse(json), null, 2); } catch { return json; }
  }
}
