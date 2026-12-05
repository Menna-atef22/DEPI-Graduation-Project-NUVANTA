import { Routes } from '@angular/router';

import { authGuard, guestGuard, permissionGuard } from './core/auth/auth.guard';
import { MainLayout } from './layout/main-layout/main-layout';

/**
 * `permissions` in route data = at least one is required (the guard only hides pages: the API enforces them).
 * Names come from the permission catalogue seeded in database/NUVANTA_GROUP10_AUTHZ_HIERARCHY_SQLSERVER.sql.
 */
export const routes: Routes = [
  { path: '', redirectTo: 'dashboard', pathMatch: 'full' },
  {
    path: 'login',
    canActivate: [guestGuard],
    loadComponent: () => import('./features/auth/login/login').then((m) => m.Login),
  },
  {
    path: 'forgot-password',
    canActivate: [guestGuard],
    loadComponent: () => import('./features/auth/forgot-password/forgot-password').then((m) => m.ForgotPassword),
  },
  {
    path: 'reset-password',
    canActivate: [guestGuard],
    loadComponent: () => import('./features/auth/reset-password/reset-password').then((m) => m.ResetPassword),
  },
  {
    path: '',
    component: MainLayout,
    canActivate: [authGuard],
    children: [
      { path: 'dashboard', loadComponent: () => import('./features/dashboard/dashboard').then((m) => m.Dashboard) },
      {
        path: 'budget', canActivate: [permissionGuard], data: { permissions: ['Budget.View'] },
        loadComponent: () => import('./features/budget/budget').then((m) => m.Budget),
      },
      {
        path: 'purchase-requests', canActivate: [permissionGuard], data: { permissions: ['Request.View'] },
        loadComponent: () => import('./features/purchase-requests/purchase-requests').then((m) => m.PurchaseRequests),
      },
      {
        path: 'approvals', canActivate: [permissionGuard], data: { permissions: ['Approval.View'] },
        loadComponent: () => import('./features/approvals/approvals').then((m) => m.Approvals),
      },
      {
        path: 'suppliers', canActivate: [permissionGuard], data: { permissions: ['Supplier.View', 'PO.View'] },
        loadComponent: () => import('./features/suppliers/suppliers').then((m) => m.Suppliers),
      },
      {
        path: 'inventory', canActivate: [permissionGuard], data: { permissions: ['Inventory.View'] },
        loadComponent: () => import('./features/inventory/inventory').then((m) => m.Inventory),
      },
      {
        path: 'invoices', canActivate: [permissionGuard], data: { permissions: ['Invoice.View'] },
        loadComponent: () => import('./features/invoices/invoices').then((m) => m.Invoices),
      },
      {
        path: 'payments', canActivate: [permissionGuard], data: { permissions: ['Payment.View'] },
        loadComponent: () => import('./features/payments/payments').then((m) => m.Payments),
      },
      {
        path: 'reports', canActivate: [permissionGuard], data: { permissions: ['Report.View'] },
        loadComponent: () => import('./features/reports/reports').then((m) => m.Reports),
      },
      {
        path: 'setup', canActivate: [permissionGuard], data: { permissions: ['Budget.Manage', 'Inventory.Manage', 'Cash.Manage', 'Ledger.Manage'] },
        loadComponent: () => import('./features/setup/setup').then((m) => m.Setup),
      },
      {
        path: 'insights', canActivate: [permissionGuard], data: { permissions: ['AI.View'] },
        loadComponent: () => import('./features/insights/insights').then((m) => m.Insights),
      },
      {
        path: 'ledger', canActivate: [permissionGuard], data: { permissions: ['Ledger.View'] },
        loadComponent: () => import('./features/ledger/ledger').then((m) => m.Ledger),
      },
      {
        path: 'approval-rules', canActivate: [permissionGuard], data: { permissions: ['Approval.Configure', 'Approval.View'] },
        loadComponent: () => import('./features/approval-rules/approval-rules').then((m) => m.ApprovalRules),
      },
      {
        path: 'organization', canActivate: [permissionGuard], data: { permissions: ['Organization.View'] },
        loadComponent: () => import('./features/organization/organization').then((m) => m.Organization),
      },
      {
        path: 'audit', canActivate: [permissionGuard], data: { permissions: ['Audit.View'] },
        loadComponent: () => import('./features/audit/audit').then((m) => m.Audit),
      },
      {
        path: 'roles', canActivate: [permissionGuard], data: { permissions: ['Roles.View'] },
        loadComponent: () => import('./features/roles/roles').then((m) => m.Roles),
      },
      {
        path: 'users', canActivate: [permissionGuard], data: { permissions: ['Users.View'] },
        loadComponent: () => import('./features/users/users').then((m) => m.Users),
      },
      {
        path: 'notifications',
        loadComponent: () => import('./features/notifications/notifications').then((m) => m.Notifications),
      },
      {
        path: 'settings',
        loadComponent: () => import('./features/settings/settings').then((m) => m.Settings),
      },
    ],
  },
  { path: '**', redirectTo: 'dashboard' },
];
