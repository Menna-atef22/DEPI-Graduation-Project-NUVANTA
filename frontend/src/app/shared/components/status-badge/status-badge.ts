import { Component, input } from '@angular/core';

@Component({
  selector: 'app-status-badge',
  template: `<span class="inline-block whitespace-nowrap rounded-full px-2.5 py-1 text-xs font-medium" [class]="color()">{{ status() }}</span>`,
})
export class StatusBadge {
  status = input.required<string>();

  private static readonly green = 'bg-green-100 text-green-800';
  private static readonly yellow = 'bg-yellow-100 text-yellow-800';
  private static readonly red = 'bg-red-100 text-red-800';
  private static readonly blue = 'bg-blue-100 text-blue-800';
  private static readonly gray = 'bg-gray-100 text-gray-700';

  private readonly map: Record<string, string> = {
    Draft: StatusBadge.gray, Unpaid: StatusBadge.gray, Inactive: StatusBadge.gray, Cancelled: StatusBadge.gray,
    Submitted: StatusBadge.blue, PendingApproval: StatusBadge.yellow, Pending: StatusBadge.yellow, Returned: StatusBadge.yellow,
    PartiallyPaid: StatusBadge.yellow, Processing: StatusBadge.blue, Refunded: StatusBadge.gray, PartiallyReceived: StatusBadge.yellow, Mismatch: StatusBadge.red,
    Approved: StatusBadge.green, Matched: StatusBadge.green, Paid: StatusBadge.green, Completed: StatusBadge.green,
    Active: StatusBadge.green, Issued: StatusBadge.blue, Received: StatusBadge.green, Posted: StatusBadge.green,
    Rejected: StatusBadge.red, Failed: StatusBadge.red, Overdue: StatusBadge.red,
  };

  color(): string {
    return this.map[this.status()] ?? StatusBadge.gray;
  }
}
