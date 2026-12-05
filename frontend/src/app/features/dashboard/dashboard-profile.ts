/**
 * Role-based dashboards (FR-SYS-001). The figures themselves are still limited server-side by the user's scope and permissions;
 * this decides which blocks a role gets, in which order, and which shortcuts sit on top.
 */
export type DashboardProfile = 'admin' | 'executive' | 'finance' | 'procurement' | 'warehouse' | 'manager' | 'employee';

export interface QuickAction { label: string; link: string; permission?: string; }

export interface DashboardLayout {
  profile: DashboardProfile;
  eyebrow: string;
  title: string;
  hint: string;
  /** Blocks. `order` puts them in sequence (lower first). */
  budget: boolean; chart: boolean; cash: boolean; requests: boolean; orders: boolean;
  /** Tiles of the operations row. */
  approvals: boolean; invoices: boolean; payments: boolean; stock: boolean;
  order: { cash: number; budget: number; operations: number; lists: number };
  actions: QuickAction[];
}

const BY_ROLE: [DashboardProfile, string[]][] = [
  ['admin', ['Platform Administrator']],
  ['executive', ['CEO', 'Operations Director', 'Internal Audit Manager', 'Auditor']],
  ['finance', ['CFO', 'Finance Manager', 'Accountant']],
  ['procurement', ['Procurement Manager', 'Procurement Officer']],
  ['warehouse', ['Warehouse Manager', 'Warehouse Officer']],
  ['manager', ['IT Manager']],
  ['employee', ['Employee', 'Requester']],
];

/** The profile of a user: the first matching role wins (order above), then the permissions of a custom role decide. */
export function dashboardProfile(roles: readonly string[], hasPermission: (...names: string[]) => boolean): DashboardProfile {
  const held = new Set(roles.map((r) => r.toLowerCase()));
  for (const [profile, names] of BY_ROLE) {
    if (names.some((n) => held.has(n.toLowerCase()))) return profile;
  }
  if (roles.some((r) => r.toLowerCase().includes('manager'))) return 'manager';
  if (hasPermission('Report.View') && hasPermission('Cash.View')) return 'executive';
  if (hasPermission('Payment.View', 'Invoice.Manage')) return 'finance';
  if (hasPermission('PO.Manage')) return 'procurement';
  if (hasPermission('Receipt.Record', 'Inventory.Manage')) return 'warehouse';
  return 'employee';
}

const NONE = { budget: false, chart: false, cash: false, requests: false, orders: false, approvals: false, invoices: false, payments: false, stock: false };

export const LAYOUTS: Record<DashboardProfile, DashboardLayout> = {
  executive: {
    profile: 'executive', eyebrow: 'COMPANY OVERVIEW', title: 'Executive dashboard', hint: 'Budget, cash and the whole purchasing pipeline in one place.',
    ...NONE, budget: true, chart: true, cash: true, requests: true, orders: true, approvals: true, invoices: true, payments: true, stock: true,
    order: { budget: 1, cash: 2, operations: 3, lists: 4 },
    actions: [{ label: 'Approvals', link: '/approvals', permission: 'Approval.View' }, { label: 'Reports', link: '/reports', permission: 'Report.View' }, { label: 'Insights', link: '/insights', permission: 'AI.View' }],
  },
  finance: {
    profile: 'finance', eyebrow: 'FINANCE', title: 'Finance dashboard', hint: 'Cash position first, then what is owed and what is paid.',
    ...NONE, budget: true, cash: true, requests: false, orders: false, approvals: true, invoices: true, payments: true,
    order: { cash: 1, operations: 2, budget: 3, lists: 4 },
    actions: [{ label: 'Invoices', link: '/invoices', permission: 'Invoice.View' }, { label: 'Payments', link: '/payments', permission: 'Payment.View' }, { label: 'Ledger', link: '/ledger', permission: 'Ledger.View' }],
  },
  procurement: {
    profile: 'procurement', eyebrow: 'PROCUREMENT', title: 'Procurement dashboard', hint: 'Approved requests waiting to become orders, and the orders in flight.',
    ...NONE, budget: true, requests: true, orders: true, approvals: true, invoices: true, stock: true,
    order: { operations: 1, lists: 2, budget: 3, cash: 4 },
    actions: [{ label: 'Purchase requests', link: '/purchase-requests', permission: 'Request.View' }, { label: 'Suppliers & orders', link: '/suppliers', permission: 'PO.View' }, { label: 'Invoices', link: '/invoices', permission: 'Invoice.View' }],
  },
  warehouse: {
    profile: 'warehouse', eyebrow: 'WAREHOUSE', title: 'Warehouse dashboard', hint: 'Stock levels and the orders that are due to arrive.',
    ...NONE, orders: true, stock: true,
    order: { operations: 1, lists: 2, budget: 3, cash: 4 },
    actions: [{ label: 'Inventory', link: '/inventory', permission: 'Inventory.View' }, { label: 'Receive goods', link: '/suppliers', permission: 'Receipt.Record' }],
  },
  manager: {
    profile: 'manager', eyebrow: 'MY DEPARTMENT', title: 'Department dashboard', hint: 'Your department\'s budget, its requests, and what is waiting for your decision.',
    ...NONE, budget: true, chart: true, requests: true, approvals: true,
    order: { operations: 1, budget: 2, lists: 3, cash: 4 },
    actions: [{ label: 'Approvals', link: '/approvals', permission: 'Approval.View' }, { label: 'New request', link: '/purchase-requests', permission: 'Request.Create' }, { label: 'Budget', link: '/budget', permission: 'Budget.View' }],
  },
  employee: {
    profile: 'employee', eyebrow: 'MY WORK', title: 'My dashboard', hint: 'Your purchase requests and where they stand.',
    ...NONE, budget: true, requests: true,
    order: { lists: 1, operations: 2, budget: 3, cash: 4 },
    actions: [{ label: 'New request', link: '/purchase-requests', permission: 'Request.Create' }, { label: 'Notifications', link: '/notifications' }],
  },
  admin: {
    profile: 'admin', eyebrow: 'PLATFORM', title: 'Administration dashboard', hint: 'Users, roles and the audit trail. Business figures are left to the business roles.',
    ...NONE, requests: true,
    order: { lists: 2, operations: 3, budget: 4, cash: 5 },
    actions: [{ label: 'Users', link: '/users', permission: 'Users.View' }, { label: 'Roles', link: '/roles', permission: 'Roles.View' }, { label: 'Audit log', link: '/audit', permission: 'Audit.View' }, { label: 'Setup', link: '/setup' }],
  },
};
