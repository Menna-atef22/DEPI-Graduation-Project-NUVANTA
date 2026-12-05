import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';

import { ApiService } from '../../core/api/api.service';
import { errorMessage } from '../../core/api/error';
import { FinancialPeriod, ReportInfo, ReportResult } from '../../core/api/models';
import { AuthService } from '../../core/auth/auth.service';
import { Alert } from '../../shared/components/alert/alert';
import { PageHeader } from '../../shared/components/page-header/page-header';

@Component({
  selector: 'app-reports',
  standalone: true,
  imports: [FormsModule, DecimalPipe, DatePipe, Alert, PageHeader],
  templateUrl: './reports.html',
})
export class Reports {
  private readonly api = inject(ApiService);
  private readonly auth = inject(AuthService);

  readonly catalogue = signal<ReportInfo[]>([]);
  readonly periods = signal<FinancialPeriod[]>([]);
  readonly selected = signal<ReportInfo | null>(null);
  readonly result = signal<ReportResult | null>(null);
  readonly busy = signal(false);
  readonly error = signal('');
  readonly canExport = computed(() => this.auth.hasPermission('Report.Export'));
  values: Record<string, string | number | null> = {};

  constructor() {
    this.api.reportCatalogue().subscribe({ next: (c) => this.catalogue.set(c), error: (e) => this.error.set(errorMessage(e)) });
    if (this.auth.hasPermission('Budget.View')) this.api.periods().subscribe({ next: (p) => this.periods.set(p), error: () => undefined });
  }

  choose(report: ReportInfo): void {
    this.selected.set(report);
    this.result.set(null);
    this.error.set('');
    this.values = {};
  }

  /** Only the parameters the report declares are sent, and empty ones are left out. */
  query(): Record<string, string | number> {
    const q: Record<string, string | number> = {};
    for (const p of this.selected()?.parameters ?? []) {
      const v = this.values[p.key];
      if (v !== null && v !== undefined && v !== '') q[p.key] = v;
    }
    return q;
  }

  run(): void {
    const report = this.selected();
    if (!report) return;
    this.busy.set(true); this.error.set('');
    this.api.runReport(report.id, this.query()).subscribe({
      next: (r) => { this.result.set(r); this.busy.set(false); },
      error: (e) => { this.error.set(errorMessage(e)); this.busy.set(false); },
    });
  }

  exportCsv(): void {
    const report = this.selected();
    if (!report) return;
    this.error.set('');
    this.api.exportReport(report.id, this.query()).subscribe({
      next: (response) => {
        const blob = response.body;
        if (!blob) return;
        const name = /filename="?([^";]+)"?/i.exec(response.headers.get('Content-Disposition') ?? '')?.[1] ?? `${report.id}.csv`;
        const url = URL.createObjectURL(blob);
        const link = document.createElement('a');
        link.href = url; link.download = name;
        link.click();
        URL.revokeObjectURL(url);
      },
      error: async (e) => {
        // a failed download arrives as a Blob: read the problem details out of it
        const text = e?.error instanceof Blob ? await e.error.text() : '';
        try { const body = JSON.parse(text); this.error.set(body.detail ?? body.title ?? 'The export failed.'); }
        catch { this.error.set(errorMessage(e)); }
      },
    });
  }

  cell(row: Record<string, string | number | null>, key: string): string | number | null { return row[key] ?? null; }
}
