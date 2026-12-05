import { DatePipe } from '@angular/common';
import { Component, effect, inject, input, signal } from '@angular/core';

import { ApiService } from '../../../core/api/api.service';
import { errorMessage } from '../../../core/api/error';
import { Attachment } from '../../../core/api/models';
import { AuthService } from '../../../core/auth/auth.service';

/**
 * The documents of one record (request, invoice, receipt or payment): list, download, upload, remove.
 * The server decides what is allowed (record scope, record state, file type and size, who uploaded it); this only shows
 * the controls to people who hold the permission and says why when the server refuses.
 */
@Component({
  selector: 'app-attachments',
  standalone: true,
  imports: [DatePipe],
  template: `
    @if (canView()) {
      <section class="mt-5 border-t border-slate-100 pt-4" aria-label="Documents">
        <div class="flex flex-wrap items-center justify-between gap-2">
          <h3 class="text-sm font-semibold text-slate-700">Documents</h3>
          @if (canAdd()) {
            <label class="cursor-pointer rounded-lg border border-slate-300 px-3 py-1.5 text-sm font-semibold text-slate-700 hover:bg-slate-50">
              {{ busy() ? 'Uploading…' : 'Add a document' }}
              <input type="file" class="sr-only" [disabled]="busy()" (change)="pick($event)"
                     accept=".pdf,.png,.jpg,.jpeg,.docx,.xlsx,.txt,.csv" aria-label="Choose a document to upload">
            </label>
          }
        </div>
        @if (error()) { <p class="mt-2 text-sm text-rose-600" role="alert">{{ error() }}</p> }
        <ul class="mt-2 divide-y divide-slate-100 text-sm">
          @for (a of items(); track a.attachmentID) {
            <li class="flex flex-wrap items-center justify-between gap-2 py-2">
              <button type="button" (click)="download(a)" class="text-left font-medium text-teal-700 hover:underline">{{ a.fileName }}</button>
              <span class="text-xs text-slate-500">{{ size(a.sizeBytes) }} · {{ a.uploadedByName }} · {{ a.uploadedAt | date:'medium' }}</span>
              @if (canAdd() && a.uploadedBy === me()) {
                <button type="button" (click)="remove(a)" class="text-xs font-semibold text-rose-700 hover:underline">Remove</button>
              }
            </li>
          } @empty { <li class="py-2 text-slate-500">No documents yet.</li> }
        </ul>
        <p class="mt-1 text-xs text-slate-400">PDF, images, Word, Excel, text or CSV, up to 5 MB each.</p>
      </section>
    }
  `,
})
export class Attachments {
  private readonly api = inject(ApiService);
  private readonly auth = inject(AuthService);

  /** PurchaseRequest | SupplierInvoice | GoodsReceipt | Payment */
  readonly entityType = input.required<string>();
  readonly entityId = input.required<number>();

  readonly items = signal<Attachment[]>([]);
  readonly error = signal('');
  readonly busy = signal(false);

  canView(): boolean { return this.auth.hasPermission('Attachment.View'); }
  canAdd(): boolean { return this.auth.hasPermission('Attachment.Add'); }
  me(): number | undefined { return this.auth.user()?.id; }

  constructor() {
    // reload whenever the record changes
    effect(() => { this.entityType(); this.entityId(); this.load(); });
  }

  load(): void {
    if (!this.canView()) return;
    this.api.attachments(this.entityType(), this.entityId()).subscribe({
      next: (rows) => { this.items.set(rows); this.error.set(''); },
      error: (e) => { this.items.set([]); this.error.set(errorMessage(e)); },
    });
  }

  pick(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';   // choosing the same file twice must fire again
    if (!file) return;
    if (file.size > 5 * 1024 * 1024) { this.error.set('The file is larger than 5 MB.'); return; }
    this.busy.set(true); this.error.set('');
    this.api.uploadAttachment(this.entityType(), this.entityId(), file).subscribe({
      next: () => { this.busy.set(false); this.load(); },
      error: (e) => { this.busy.set(false); this.error.set(errorMessage(e)); },
    });
  }

  remove(a: Attachment): void {
    if (!confirm(`Remove "${a.fileName}"?`)) return;
    this.api.deleteAttachment(a.attachmentID).subscribe({
      next: () => this.load(),
      error: (e) => this.error.set(errorMessage(e)),
    });
  }

  download(a: Attachment): void {
    this.api.downloadAttachment(a.attachmentID).subscribe({
      next: (blob) => {
        const url = URL.createObjectURL(blob);
        const link = document.createElement('a');
        link.href = url; link.download = a.fileName;
        link.click();
        URL.revokeObjectURL(url);
      },
      error: (e) => this.error.set(errorMessage(e)),
    });
  }

  size(bytes: number): string { return bytes < 1024 * 1024 ? `${Math.max(1, Math.round(bytes / 1024))} KB` : `${(bytes / 1024 / 1024).toFixed(1)} MB`; }
}
