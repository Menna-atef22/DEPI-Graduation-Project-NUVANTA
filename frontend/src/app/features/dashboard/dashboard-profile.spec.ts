import { LAYOUTS, dashboardProfile } from './dashboard-profile';

describe('dashboardProfile', () => {
  const none = () => false;

  it.each([
    [['Platform Administrator'], 'admin'], [['CEO'], 'executive'], [['Auditor'], 'executive'], [['CFO'], 'finance'], [['Accountant'], 'finance'],
    [['Procurement Officer'], 'procurement'], [['Warehouse Manager'], 'warehouse'], [['IT Manager'], 'manager'], [['Employee'], 'employee'],
  ])('gives %j the %s layout', (roles, expected) => {
    expect(dashboardProfile(roles, none)).toBe(expected);
  });

  it('lets the first matching role win when a user holds several', () => {
    expect(dashboardProfile(['Employee', 'Finance Manager'], none)).toBe('finance');
    expect(dashboardProfile(['CEO', 'Accountant'], none)).toBe('executive');
  });

  it('places a custom role by its name or its permissions, and defaults to the employee layout', () => {
    expect(dashboardProfile(['Sales Manager'], none)).toBe('manager');
    expect(dashboardProfile(['Custom'], (...n) => n.includes('PO.Manage'))).toBe('procurement');
    expect(dashboardProfile(['Custom'], (...n) => n.some((x) => x === 'Report.View' || x === 'Cash.View'))).toBe('executive');
    expect(dashboardProfile(['Custom'], none)).toBe('employee');
    expect(dashboardProfile([], none)).toBe('employee');
  });

  it('keeps money blocks away from the roles that do not work with money', () => {
    for (const p of ['employee', 'warehouse', 'admin'] as const) {
      expect(LAYOUTS[p].cash).toBe(false);
      expect(LAYOUTS[p].invoices).toBe(false);
      expect(LAYOUTS[p].payments).toBe(false);
    }
    expect(LAYOUTS.finance.cash && LAYOUTS.finance.payments && LAYOUTS.finance.invoices).toBe(true);
    expect(LAYOUTS.warehouse.stock).toBe(true);
  });

  it('gives every layout a distinct block order starting at the most relevant block', () => {
    expect(LAYOUTS.finance.order.cash).toBeLessThan(LAYOUTS.finance.order.budget);
    expect(LAYOUTS.employee.order.lists).toBeLessThan(LAYOUTS.employee.order.budget);
    expect(LAYOUTS.warehouse.order.operations).toBeLessThan(LAYOUTS.warehouse.order.lists);
    for (const layout of Object.values(LAYOUTS)) expect(new Set(Object.values(layout.order)).size).toBe(4);
  });
});
