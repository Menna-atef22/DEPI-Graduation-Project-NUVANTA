import { Component, computed, input, output } from '@angular/core';

@Component({
  selector: 'app-pager',
  template: `
    @if (pages() > 1) {
      <div class="mt-4 flex items-center justify-between text-sm text-slate-600">
        <span>Page {{ page() }} of {{ pages() }} · {{ total() }} records</span>
        <div class="flex gap-2">
          <button type="button" class="rounded-lg border border-slate-200 px-3 py-1.5 hover:bg-slate-50 disabled:opacity-40"
                  [disabled]="page() <= 1" (click)="pageChange.emit(page() - 1)">Previous</button>
          <button type="button" class="rounded-lg border border-slate-200 px-3 py-1.5 hover:bg-slate-50 disabled:opacity-40"
                  [disabled]="page() >= pages()" (click)="pageChange.emit(page() + 1)">Next</button>
        </div>
      </div>
    }
  `,
})
export class Pager {
  page = input.required<number>();
  pageSize = input.required<number>();
  total = input.required<number>();
  pageChange = output<number>();

  pages = computed(() => Math.max(1, Math.ceil(this.total() / this.pageSize())));
}
