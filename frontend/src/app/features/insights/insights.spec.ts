import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';

import { ApiService } from '../../core/api/api.service';
import { AnomalyAlert, AnomalyList } from '../../core/api/models';
import { AuthService } from '../../core/auth/auth.service';
import { Insights } from './insights';

const alert: AnomalyAlert = {
  ruleCode: 'DUPLICATE_INVOICE', severity: 'High', title: 'Possible duplicate invoice', detail: 'd', sourceType: 'SupplierInvoice', sourceId: 2, amount: 4500,
  occurredAt: '2026-03-04', actorId: 7, actorName: 'Maker One', status: 'Open', reviewNote: null, reviewedBy: null, reviewedAt: null,
};
const list: AnomalyList = { openCount: 1, confirmedCount: 0, dismissedCount: 0, items: [alert], rules: [] };

describe('Insights', () => {
  const anomalies = vi.fn((_s: string) => of(list));
  const reviewAnomaly = vi.fn((_a: AnomalyAlert, _d: string, _n: string) => of(alert));

  function setup(held: string[], userId = 8) {
    anomalies.mockClear(); reviewAnomaly.mockClear();
    TestBed.configureTestingModule({
      providers: [
        { provide: AuthService, useValue: { hasPermission: (...n: string[]) => n.some((x) => held.includes(x)), user: () => ({ id: userId }) } },
        { provide: ApiService, useValue: { anomalies, reviewAnomaly, budgetRisk: () => of({ items: [] }), cashForecast: () => of({ currencies: [] }) } },
      ],
    });
    return TestBed.createComponent(Insights).componentInstance;
  }

  it('loads the open alerts first and reloads when the status filter changes', () => {
    const page = setup(['AI.View']);
    expect(anomalies).toHaveBeenCalledWith('Open');
    page.setStatus('All');
    expect(anomalies).toHaveBeenLastCalledWith('All');
  });

  it('hides review from users without AI.Review', () => {
    expect(setup(['AI.View']).canReviewAlert(alert)).toBe(false);
  });

  it('lets a different AI.Review holder review the alert', () => {
    expect(setup(['AI.View', 'AI.Review'], 8).canReviewAlert(alert)).toBe(true);
  });

  it('never offers review for a transaction the reviewer made', () => {
    expect(setup(['AI.View', 'AI.Review'], 7).canReviewAlert(alert)).toBe(false);
  });

  it('needs a reason to dismiss and does not call the API without one', () => {
    const page = setup(['AI.View', 'AI.Review']);
    page.startReview(alert); page.note = '  ';
    page.decide('Dismissed');
    expect(reviewAnomaly).not.toHaveBeenCalled();
    expect(page.error()).toMatch(/reason/i);
  });

  it('sends the decision with the trimmed note and refreshes the list', () => {
    const page = setup(['AI.View', 'AI.Review']);
    page.startReview(alert); page.note = ' checked with the supplier ';
    page.decide('Confirmed');
    expect(reviewAnomaly).toHaveBeenCalledWith(alert, 'Confirmed', 'checked with the supplier');
    expect(page.reviewing()).toBeNull();
    expect(anomalies).toHaveBeenCalledTimes(2);
  });

  it('shows the server error when a review is refused', () => {
    const page = setup(['AI.View', 'AI.Review']);
    reviewAnomaly.mockReturnValueOnce(throwError(() => new HttpErrorResponse({ status: 403, error: { title: 'Forbidden', detail: 'You cannot review an alert about a transaction you made yourself.' } })) as never);
    page.startReview(alert); page.note = 'x';
    page.decide('Confirmed');
    expect(page.error()).toContain('cannot review');
    expect(page.busy()).toBe(false);
  });
});
