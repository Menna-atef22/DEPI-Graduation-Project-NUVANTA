import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { catchError, of, switchMap, timer } from 'rxjs';

import { ApiService } from '../../core/api/api.service';
import { AuthService } from '../../core/auth/auth.service';
import { ChatPanel } from '../../shared/components/chat-panel/chat-panel';

interface NavLink { label: string; to: string; permissions: string[]; }

@Component({
  selector: 'app-main-layout',
  standalone: true,
  imports: [RouterOutlet, RouterLink, RouterLinkActive, ChatPanel],
  templateUrl: './main-layout.html',
  styleUrl: './main-layout.css'
})
export class MainLayout {
  private readonly auth = inject(AuthService);
  private readonly api = inject(ApiService);

  readonly open = signal(false);
  readonly unread = signal(0);
  readonly user = this.auth.user;

  private readonly allLinks: NavLink[] = [
    { label: 'Dashboard', to: '/dashboard', permissions: [] },
    { label: 'Budget', to: '/budget', permissions: ['Budget.View'] },
    { label: 'Purchase Requests', to: '/purchase-requests', permissions: ['Request.View'] },
    { label: 'Approvals', to: '/approvals', permissions: ['Approval.View'] },
    { label: 'Suppliers & Orders', to: '/suppliers', permissions: ['Supplier.View', 'PO.View'] },
    { label: 'Inventory', to: '/inventory', permissions: ['Inventory.View'] },
    { label: 'Invoices', to: '/invoices', permissions: ['Invoice.View'] },
    { label: 'Payments', to: '/payments', permissions: ['Payment.View'] },
    { label: 'Ledger', to: '/ledger', permissions: ['Ledger.View'] },
    { label: 'Reports', to: '/reports', permissions: ['Report.View'] },
    { label: 'Insights', to: '/insights', permissions: ['AI.View'] },
    { label: 'Organization', to: '/organization', permissions: ['Organization.View'] },
    { label: 'Setup', to: '/setup', permissions: ['Budget.Manage', 'Inventory.Manage', 'Cash.Manage', 'Ledger.Manage'] },
    { label: 'Approval rules', to: '/approval-rules', permissions: ['Approval.Configure', 'Approval.View'] },
    { label: 'Users', to: '/users', permissions: ['Users.View'] },
    { label: 'Roles', to: '/roles', permissions: ['Roles.View'] },
    { label: 'Audit log', to: '/audit', permissions: ['Audit.View'] },
    { label: 'Notifications', to: '/notifications', permissions: [] },
    { label: 'Settings', to: '/settings', permissions: [] },
  ];

  /** Only the pages the signed-in user can open. */
  readonly links = computed(() => this.allLinks.filter((l) => this.auth.hasPermission(...l.permissions)));

  readonly initial = computed(() => (this.user()?.displayName ?? '?').trim().charAt(0).toUpperCase());
  readonly roleLabel = computed(() => this.user()?.roles.join(', ') ?? '');

  constructor() {
    // unread badge, refreshed every minute while the layout is on screen
    timer(0, 60_000)
      .pipe(
        switchMap(() => this.api.unreadCount().pipe(catchError(() => of({ count: this.unread() })))),
        takeUntilDestroyed(inject(DestroyRef)),
      )
      .subscribe((r) => this.unread.set(r.count));
  }

  logout(): void {
    this.auth.logout();
  }
}
