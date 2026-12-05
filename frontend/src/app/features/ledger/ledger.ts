import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';

import { ApiService } from '../../core/api/api.service';
import { errorMessage } from '../../core/api/error';
import { CashAccount, CashTransaction, JournalEntry, JournalEntryDetail, LedgerAccount } from '../../core/api/models';
import { AuthService } from '../../core/auth/auth.service';
import { Alert } from '../../shared/components/alert/alert';
import { PageHeader } from '../../shared/components/page-header/page-header';
import { Pager } from '../../shared/components/pager/pager';

@Component({
  selector: 'app-ledger',
  standalone: true,
  imports: [FormsModule, DecimalPipe, DatePipe, Alert, PageHeader, Pager],
  templateUrl: './ledger.html',
})
export class Ledger {
  private readonly api = inject(ApiService);
  private readonly auth = inject(AuthService);

  readonly tab = signal<'entries' | 'accounts' | 'cash'>('entries');
  readonly entries = signal<JournalEntry[]>([]);
  readonly total = signal(0);
  readonly page = signal(1);
  readonly pageSize = 15;
  sourceType = '';
  readonly accounts = signal<LedgerAccount[]>([]);
  readonly detail = signal<JournalEntryDetail | null>(null);
  reason = '';
  readonly error = signal('');
  readonly notice = signal('');
  readonly canReverse = computed(() => this.auth.hasPermission('Ledger.Post'));

  // cash
  readonly canViewCash = computed(() => this.auth.hasPermission('Cash.View'));
  readonly canManageCash = computed(() => this.auth.hasPermission('Cash.Manage'));
  readonly cashAccounts = signal<CashAccount[]>([]);
  readonly cashTx = signal<CashTransaction[]>([]);
  readonly cashTotal = signal(0);
  readonly cashPage = signal(1);
  readonly showCashForm = signal(false);
  cashForm = { cashAccountID: null as number | null, transactionType: 'Incoming', amount: null as number | null, counterAccountID: null as number | null, referenceNumber: '', description: '' };

  constructor() {
    this.load(1);
    this.api.ledgerAccounts().subscribe({ next: (a) => this.accounts.set(a), error: () => undefined });
    if (this.canViewCash()) { this.loadCash(1); this.api.cashAccounts().subscribe({ next: (a) => this.cashAccounts.set(a), error: () => undefined }); }
  }

  loadCash(page = this.cashPage()): void {
    this.cashPage.set(page);
    this.api.cashTransactions({ page, pageSize: this.pageSize }).subscribe({
      next: (r) => { this.cashTx.set(r.items); this.cashTotal.set(r.totalCount); },
      error: (e) => this.error.set(errorMessage(e)),
    });
  }

  saveCash(): void {
    this.error.set(''); this.notice.set('');
    const f = this.cashForm;
    if (!f.cashAccountID || !f.counterAccountID || !f.amount || f.amount <= 0) { this.error.set('Choose the cash account, the other ledger account and an amount above zero.'); return; }
    this.api.createCashTransaction({
      cashAccountID: f.cashAccountID, transactionType: f.transactionType, amount: f.amount, counterAccountID: f.counterAccountID,
      referenceNumber: f.referenceNumber.trim() || null, description: f.description.trim() || null, transactionDate: null,
    }).subscribe({
      next: () => {
        this.showCashForm.set(false);
        this.cashForm = { cashAccountID: null, transactionType: 'Incoming', amount: null, counterAccountID: null, referenceNumber: '', description: '' };
        this.notice.set('Cash transaction recorded and a balanced journal entry was posted.');
        this.loadCash(1); this.load(1);
        this.api.cashAccounts().subscribe({ next: (a) => this.cashAccounts.set(a) });
      },
      error: (e) => this.error.set(errorMessage(e)),
    });
  }

  load(page = this.page()): void {
    this.page.set(page);
    this.api.journalEntries({ sourceType: this.sourceType, page, pageSize: this.pageSize }).subscribe({
      next: (r) => { this.entries.set(r.items); this.total.set(r.totalCount); },
      error: (e) => this.error.set(errorMessage(e)),
    });
  }

  open(e: JournalEntry): void {
    this.error.set('');
    this.api.journalEntry(e.ledgerEntryID).subscribe({ next: (d) => this.detail.set(d), error: (err) => this.error.set(errorMessage(err)) });
  }

  reverse(): void {
    const d = this.detail();
    if (!d) return;
    if (!this.reason.trim()) { this.error.set('Enter the reason for the reversal.'); return; }
    this.error.set(''); this.notice.set('');
    this.api.reverseJournalEntry(d.entry.ledgerEntryID, this.reason.trim()).subscribe({
      next: (res) => { this.notice.set(`Entry reversed by new entry #${res.entry.ledgerEntryID}. The original is unchanged.`); this.reason = ''; this.load(); this.open(d.entry); },
      error: (e) => this.error.set(errorMessage(e)),
    });
  }
}
