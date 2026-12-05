import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';

import { ApiService } from '../../core/api/api.service';
import { ApprovalRule } from '../../core/api/models';
import { AuthService } from '../../core/auth/auth.service';
import { ApprovalRules } from './approval-rules';

const rule: ApprovalRule = {
  approvalRuleID: 1, ruleName: 'High value', entityType: 'PurchaseRequest', minAmount: 50000, maxAmount: 250000, priority: 2, isActive: true,
  steps: [
    { approvalRuleStepID: 1, stepNumber: 1, stepType: 'DirectManager', requiredRoleID: null, requiredRoleName: null, isRequired: true },
    { approvalRuleStepID: 2, stepNumber: 2, stepType: 'Role', requiredRoleID: 5, requiredRoleName: 'CFO', isRequired: true },
  ],
};

describe('ApprovalRules', () => {
  const save = vi.fn(() => of(rule));

  function setup() {
    save.mockClear();
    TestBed.configureTestingModule({
      providers: [
        { provide: AuthService, useValue: { hasPermission: () => true } },
        { provide: ApiService, useValue: { approvalRules: () => of([rule]), roles: () => of([]), saveApprovalRule: save, setApprovalRuleActive: () => of(rule) } },
      ],
    });
    return TestBed.createComponent(ApprovalRules).componentInstance;
  }

  it('describes the chain of a rule in words', () => {
    expect(setup().chain(rule)).toBe('Direct manager → CFO');
  });

  it('refuses a rule whose maximum is not above its minimum, or with a role step without a role', () => {
    const page = setup();
    page.startNew();
    page.form.ruleName = 'x'; page.form.minAmount = 100; page.form.maxAmount = 50;
    page.save();
    expect(page.error()).toContain('maximum');

    page.form.maxAmount = 500;
    page.addStep();
    page.save();
    expect(page.error()).toContain('role');
    expect(save).not.toHaveBeenCalled();
  });

  it('sends numbered steps in the order shown, and the role only for role steps', () => {
    const page = setup();
    page.startNew();
    page.form.ruleName = 'Mid'; page.form.minAmount = 0; page.form.maxAmount = 1000;
    page.addStep();
    page.steps[1].requiredRoleID = 7;
    page.move(1, -1); // role first, manager second
    page.save();

    expect(save).toHaveBeenCalledTimes(1);
    const [id, body] = save.mock.calls[0] as unknown as [number | null, { steps: { stepNumber: number; stepType: string; requiredRoleID: number | null }[] }];
    expect(id).toBeNull();
    expect(body.steps).toEqual([
      { stepNumber: 1, stepType: 'Role', requiredRoleID: 7, isRequired: true },
      { stepNumber: 2, stepType: 'DirectManager', requiredRoleID: null, isRequired: true },
    ]);
  });

  it('editing an existing rule updates it by id', () => {
    const page = setup();
    page.edit(rule);
    page.save();
    expect((save.mock.calls[0] as unknown as [number])[0]).toBe(1);
  });
});
