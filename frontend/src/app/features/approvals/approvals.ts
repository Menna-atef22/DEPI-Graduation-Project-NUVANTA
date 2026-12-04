import { DecimalPipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';

import { ApiService } from '../../core/api/api.service';
import { errorMessage } from '../../core/api/error';
import { ApprovalInboxItem, PurchaseRequestDetail } from '../../core/api/models';
import { Alert } from '../../shared/components/alert/alert';
import { PageHeader } from '../../shared/components/page-header/page-header';
import { Pager } from '../../shared/components/pager/pager';

@Component({
  selector: 'app-approvals',
  standalone: true,
  imports: [FormsModule, DecimalPipe, Alert, PageHeader, Pager],
  templateUrl: './approvals.html',
  styleUrl: './approvals.css'
})
export class Approvals {
  private readonly api = inject(ApiService);

  readonly items = signal<ApprovalInboxItem[]>([]);
  readonly total = signal(0);
  readonly page = signal(1);
  readonly pageSize = 15;
  readonly loading = signal(true);
  readonly error = signal('');
  readonly notice = signal('');

  readonly selected = signal<PurchaseRequestDetail | null>(null);
  comment = '';

  constructor() { this.load(); }

  load(page = this.page()): void {
    this.page.set(page);
    this.loading.set(true);
    this.api.approvalInbox(page, this.pageSize).subscribe({
      next: (r) => { this.items.set(r.items); this.total.set(r.totalCount); this.loading.set(false); },
      error: (e) => { this.error.set(errorMessage(e)); this.loading.set(false); },
    });
  }

  open(item: ApprovalInboxItem): void {
    this.error.set(''); this.comment = '';
    this.api.purchaseRequest(item.purchaseRequestID).subscribe({ next: (d) => this.selected.set(d), error: (e) => this.error.set(errorMessage(e)) });
  }

  decide(kind: 'approve' | 'reject' | 'return'): void {
    const d = this.selected();
    if (!d) return;
    const id = d.request.purchaseRequestID;
    const text = this.comment.trim();
    if (kind !== 'approve' && !text) { this.error.set('A reason is required to reject or return a request.'); return; }
    this.error.set(''); this.notice.set('');
    const call = kind === 'approve' ? this.api.approvePurchaseRequest(id, text || null)
      : kind === 'reject' ? this.api.rejectPurchaseRequest(id, text) : this.api.returnPurchaseRequest(id, text);
    call.subscribe({
      next: () => { this.notice.set(`Request #${id}: ${kind === 'approve' ? 'approved' : kind === 'reject' ? 'rejected' : 'returned to the requester'}.`); this.selected.set(null); this.comment = ''; this.load(); },
      error: (e) => this.error.set(errorMessage(e)),
    });
  }
}
