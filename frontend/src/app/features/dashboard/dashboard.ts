import { DecimalPipe } from '@angular/common';
import { Component, ElementRef, OnDestroy, computed, effect, inject, signal, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import Chart from 'chart.js/auto';
import { catchError, forkJoin, of } from 'rxjs';

import { ApiService } from '../../core/api/api.service';
import { errorMessage } from '../../core/api/error';
import { DashboardBudget, DashboardCashFlow, DashboardOverview } from '../../core/api/models';
import { AuthService } from '../../core/auth/auth.service';
import { Alert } from '../../shared/components/alert/alert';
import { LAYOUTS, dashboardProfile } from './dashboard-profile';

@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [RouterLink, DecimalPipe, Alert],
  templateUrl: './dashboard.html',
  styleUrl: './dashboard.css'
})
export class Dashboard implements OnDestroy {
  private readonly api = inject(ApiService);
  readonly auth = inject(AuthService);

  readonly loading = signal(true);
  readonly error = signal('');
  readonly overview = signal<DashboardOverview | null>(null);
  readonly budget = signal<DashboardBudget | null>(null);
  readonly cash = signal<DashboardCashFlow | null>(null);

  private readonly canvas = viewChild<ElementRef<HTMLCanvasElement>>('departmentChart');
  private chart?: Chart;

  /** Share of the approved budget already committed or spent. */
  readonly utilization = computed(() => {
    const b = this.budget();
    if (!b || b.approvedAmount <= 0) return { committed: 0, spent: 0, used: 0 };
    const committed = (b.committedAmount / b.approvedAmount) * 100;
    const spent = (b.spentAmount / b.approvedAmount) * 100;
    return { committed, spent, used: Math.min(100, committed + spent) };
  });

  /** The layout of this user's role (blocks, order, shortcuts). */
  readonly layout = computed(() => LAYOUTS[dashboardProfile(this.auth.user()?.roles ?? [], (...names) => this.auth.hasPermission(...names))]);
  readonly actions = computed(() => this.layout().actions.filter((a) => !a.permission || this.auth.hasPermission(a.permission)));

  readonly requestTotal = computed(() => (this.overview()?.purchaseRequests ?? []).reduce((n, s) => n + s.count, 0));

  constructor() {
    const canBudget = this.auth.hasPermission('Budget.View');
    const canCash = this.auth.hasPermission('Cash.View');

    forkJoin({
      overview: this.api.dashboardOverview().pipe(catchError((e) => { this.error.set(errorMessage(e)); return of(null); })),
      budget: canBudget ? this.api.dashboardBudget().pipe(catchError(() => of(null))) : of(null),
      cash: canCash ? this.api.dashboardCashFlow().pipe(catchError(() => of(null))) : of(null),
    }).subscribe((r) => {
      this.overview.set(r.overview);
      this.budget.set(r.budget);
      this.cash.set(r.cash);
      this.loading.set(false);
    });

    // draw the chart once both the canvas and the data exist
    effect(() => {
      const canvas = this.canvas()?.nativeElement;
      const departments = this.budget()?.departments ?? [];
      if (!canvas) return;
      this.chart?.destroy();
      this.chart = new Chart(canvas, {
        type: 'bar',
        data: {
          labels: departments.map((d) => d.departmentName),
          datasets: [
            { label: 'Approved', data: departments.map((d) => d.approverdAmount), backgroundColor: '#cbd5e1', borderRadius: 6 },
            { label: 'Committed', data: departments.map((d) => d.commitedAmount), backgroundColor: '#38bdf8', borderRadius: 6 },
            { label: 'Spent', data: departments.map((d) => d.spentAmount), backgroundColor: '#0d9488', borderRadius: 6 },
          ],
        },
        options: { responsive: true, maintainAspectRatio: false, plugins: { legend: { position: 'bottom' } } },
      });
    });
  }

  ngOnDestroy(): void {
    this.chart?.destroy();
  }
}
