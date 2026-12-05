import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';

import { ApiService } from '../../core/api/api.service';
import { errorMessage } from '../../core/api/error';
import { AnomalyAlert, AnomalyList, BudgetRiskResult, CashForecastResult } from '../../core/api/models';
import { AuthService } from '../../core/auth/auth.service';
import { Alert } from '../../shared/components/alert/alert';
import { PageHeader } from '../../shared/components/page-header/page-header';

type Tab = 'alerts' | 'budget' | 'cash';

/** Rule-based insights: anomaly alerts with review, budget risk and a cash forecast. No external AI service. */
@Component({
  selector: 'app-insights',
  standalone: true,
  imports: [FormsModule, DecimalPipe, DatePipe, Alert, PageHeader],
  templateUrl: './insights.html',
})
export class Insights {
  private readonly api = inject(ApiService);
  private readonly auth = inject(AuthService);

  readonly tab = signal<Tab>('alerts');
  readonly error = signal('');
  readonly busy = signal(false);

  readonly status = signal<'Open' | 'Confirmed' | 'Dismissed' | 'All'>('Open');
  readonly anomalies = signal<AnomalyList | null>(null);
  readonly budget = signal<BudgetRiskResult | null>(null);
  readonly forecast = signal<CashForecastResult | null>(null);
  horizon = 30;

  readonly canReview = computed(() => this.auth.hasPermission('AI.Review'));
  readonly reviewing = signal<AnomalyAlert | null>(null);
  note = '';

  constructor() { this.loadAlerts(); }

  show(tab: Tab): void {
    this.tab.set(tab); this.error.set('');
    if (tab === 'alerts') this.loadAlerts();
    if (tab === 'budget' && !this.budget()) this.loadBudget();
    if (tab === 'cash' && !this.forecast()) this.loadForecast();
  }

  setStatus(status: 'Open' | 'Confirmed' | 'Dismissed' | 'All'): void { this.status.set(status); this.loadAlerts(); }

  loadAlerts(): void {
    this.api.anomalies(this.status()).subscribe({ next: (a) => this.anomalies.set(a), error: (e) => this.error.set(errorMessage(e)) });
  }
  loadBudget(): void {
    this.api.budgetRisk().subscribe({ next: (b) => this.budget.set(b), error: (e) => this.error.set(errorMessage(e)) });
  }
  loadForecast(): void {
    this.api.cashForecast(this.horizon).subscribe({ next: (f) => this.forecast.set(f), error: (e) => this.error.set(errorMessage(e)) });
  }

  /** Nobody reviews an alert about a transaction they made themselves (the API enforces it; the UI just hides the buttons). */
  canReviewAlert(a: AnomalyAlert): boolean { return this.canReview() && a.actorId !== this.auth.user()?.id; }

  startReview(a: AnomalyAlert): void { this.reviewing.set(a); this.note = a.reviewNote ?? ''; this.error.set(''); }
  cancelReview(): void { this.reviewing.set(null); this.note = ''; }

  decide(decision: 'Confirmed' | 'Dismissed'): void {
    const alert = this.reviewing();
    if (!alert) return;
    if (decision === 'Dismissed' && !this.note.trim()) { this.error.set('Write a reason to dismiss an alert.'); return; }
    this.busy.set(true); this.error.set('');
    this.api.reviewAnomaly(alert, decision, this.note.trim()).subscribe({
      next: () => { this.busy.set(false); this.cancelReview(); this.loadAlerts(); },
      error: (e) => { this.busy.set(false); this.error.set(errorMessage(e)); },
    });
  }

  levelClass(level: string): string {
    return level === 'High' ? 'bg-red-100 text-red-800' : level === 'Medium' ? 'bg-yellow-100 text-yellow-800' : 'bg-green-100 text-green-800';
  }
  statusClass(status: string): string {
    return status === 'Confirmed' ? 'bg-red-100 text-red-800' : status === 'Dismissed' ? 'bg-gray-100 text-gray-700' : 'bg-blue-100 text-blue-800';
  }
}
