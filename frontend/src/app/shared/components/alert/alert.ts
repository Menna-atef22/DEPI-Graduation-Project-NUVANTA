import { Component, input } from '@angular/core';

/** Inline success / error message used under page headers and inside forms. */
@Component({
  selector: 'app-alert',
  template: `
    @if (message()) {
      <div role="alert" class="mb-4 rounded-lg border px-4 py-3 text-sm"
           [class]="kind() === 'error' ? 'border-rose-200 bg-rose-50 text-rose-700' : 'border-emerald-200 bg-emerald-50 text-emerald-700'">
        {{ message() }}
      </div>
    }
  `,
})
export class Alert {
  message = input<string>('');
  kind = input<'error' | 'success'>('error');
}
