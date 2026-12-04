import { Component, ElementRef, inject, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';

import { ApiService } from '../../../core/api/api.service';
import { errorMessage } from '../../../core/api/error';

interface ChatLine { from: 'user' | 'bot'; text: string; sources?: string[]; failed?: boolean; }

const MAX_LENGTH = 2000;

/**
 * Help assistant. History lives only in this component (session only, nothing is stored) and the assistant
 * only explains how to use NUVANTA: it cannot act on data.
 */
@Component({
  selector: 'app-chat-panel',
  standalone: true,
  imports: [FormsModule],
  templateUrl: './chat-panel.html',
})
export class ChatPanel {
  private readonly api = inject(ApiService);
  private readonly list = viewChild<ElementRef<HTMLElement>>('list');

  readonly open = signal(false);
  readonly busy = signal(false);
  readonly lines = signal<ChatLine[]>([]);
  readonly maxLength = MAX_LENGTH;
  text = '';
  private conversationId: string | null = null;
  private lastQuestion = '';

  toggle(): void {
    this.open.update((v) => !v);
    if (this.open() && this.lines().length === 0) {
      this.lines.set([{ from: 'bot', text: 'Hi! I can explain how to use NUVANTA: signing in, budgets, purchase requests, approvals, orders, invoices, payments and more. I cannot make changes or look up records for you.' }]);
    }
  }

  send(): void {
    const question = this.text.trim();
    if (!question || this.busy()) return;
    this.text = '';
    this.lines.update((l) => [...l, { from: 'user', text: question }]);
    this.ask(question);
  }

  retry(): void {
    if (this.busy() || !this.lastQuestion) return;
    this.lines.update((l) => l.filter((x) => !x.failed));
    this.ask(this.lastQuestion);
  }

  clear(): void {
    this.lines.set([]);
    this.conversationId = null;
    this.lastQuestion = '';
    this.open.set(false);
    this.toggle();
  }

  private ask(question: string): void {
    this.lastQuestion = question;
    this.busy.set(true);
    this.api.chat(question, this.conversationId).subscribe({
      next: (r) => {
        this.conversationId = r.conversationId;
        this.lines.update((l) => [...l, { from: 'bot', text: r.reply, sources: r.sources }]);
        this.busy.set(false);
        this.scroll();
      },
      error: (e) => {
        this.lines.update((l) => [...l, { from: 'bot', text: errorMessage(e), failed: true }]);
        this.busy.set(false);
        this.scroll();
      },
    });
    this.scroll();
  }

  private scroll(): void {
    setTimeout(() => { const el = this.list()?.nativeElement; if (el) el.scrollTop = el.scrollHeight; });
  }
}
