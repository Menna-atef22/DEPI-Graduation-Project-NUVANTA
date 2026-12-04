import { DatePipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';

import { ApiService } from '../../core/api/api.service';
import { errorMessage } from '../../core/api/error';
import { AppNotification } from '../../core/api/models';
import { Alert } from '../../shared/components/alert/alert';
import { PageHeader } from '../../shared/components/page-header/page-header';
import { Pager } from '../../shared/components/pager/pager';

@Component({
  selector: 'app-notifications',
  standalone: true,
  imports: [FormsModule, DatePipe, Alert, PageHeader, Pager],
  template: `
    <app-page-header title="Notifications" subtitle="Approvals, orders, receipts and payments that concern you.">
      <label class="flex items-center gap-2 text-sm text-slate-600"><input type="checkbox" [(ngModel)]="unreadOnly" (change)="load(1)"> Unread only</label>
    </app-page-header>
    <app-alert [message]="error()" />
    <ul class="divide-y divide-slate-100 overflow-hidden rounded-2xl border border-slate-200 bg-white">
      @for (n of items(); track n.notificationID) {
        <li class="flex items-start gap-3 px-4 py-3" [class.bg-teal-50]="!n.isRead">
          <span class="mt-1.5 h-2 w-2 shrink-0 rounded-full" [class]="n.isRead ? 'bg-transparent' : 'bg-teal-500'"></span>
          <div class="min-w-0 flex-1">
            <p class="text-sm font-medium text-slate-800">{{ n.title }}</p>
            <p class="text-sm text-slate-600">{{ n.message }}</p>
            <p class="mt-1 text-xs text-slate-400">{{ n.createdAt | date:'medium' }}</p>
          </div>
          @if (!n.isRead) { <button type="button" (click)="read(n)" class="shrink-0 text-xs text-teal-700 hover:underline">Mark as read</button> }
        </li>
      } @empty { <li class="px-4 py-8 text-center text-sm text-slate-500">{{ loading() ? 'Loading…' : 'No notifications.' }}</li> }
    </ul>
    <app-pager [page]="page()" [pageSize]="pageSize" [total]="total()" (pageChange)="load($event)" />
  `,
})
export class Notifications {
  private readonly api = inject(ApiService);
  readonly items = signal<AppNotification[]>([]);
  readonly total = signal(0);
  readonly page = signal(1);
  readonly pageSize = 20;
  unreadOnly = false;
  readonly loading = signal(true);
  readonly error = signal('');

  constructor() { this.load(1); }

  load(page = this.page()): void {
    this.page.set(page);
    this.loading.set(true);
    this.api.notifications({ unreadOnly: this.unreadOnly, page, pageSize: this.pageSize }).subscribe({
      next: (r) => { this.items.set(r.items); this.total.set(r.totalCount); this.loading.set(false); },
      error: (e) => { this.error.set(errorMessage(e)); this.loading.set(false); },
    });
  }

  read(n: AppNotification): void {
    this.api.markNotificationRead(n.notificationID).subscribe({
      next: () => this.items.update((list) => list.map((x) => (x.notificationID === n.notificationID ? { ...x, isRead: true } : x))),
      error: (e) => this.error.set(errorMessage(e)),
    });
  }
}
