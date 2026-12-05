import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';

import { ApiService } from '../../core/api/api.service';
import { Audit } from './audit';

describe('Audit', () => {
  const auditLogs = vi.fn((_query: Record<string, unknown>) => of({ page: 1, pageSize: 25, totalCount: 0, items: [] }));

  function setup() {
    auditLogs.mockClear();
    TestBed.configureTestingModule({ providers: [{ provide: ApiService, useValue: { auditLogs } }] });
    return TestBed.createComponent(Audit).componentInstance;
  }

  it('loads on open and sends only the filters that are filled in', () => {
    const page = setup();
    expect(auditLogs).toHaveBeenCalledTimes(1);
    page.filter.entityType = ' Budgets ';
    page.load(1);
    const query = auditLogs.mock.calls.at(-1)![0];
    expect(query['entityType']).toBe('Budgets');
    expect(query['userId']).toBeNull();
  });

  it('reset clears the filters and reloads', () => {
    const page = setup();
    page.filter.actionType = 'Payments.Confirm';
    page.reset();
    expect(page.filter.actionType).toBe('');
    expect(auditLogs).toHaveBeenCalledTimes(2);
  });

  it('pretty-prints stored JSON and leaves other text alone', () => {
    const page = setup();
    expect(page.pretty('{"a":1}')).toBe('{\n  "a": 1\n}');
    expect(page.pretty('not json')).toBe('not json');
    expect(page.pretty(null)).toBe('');
  });
});
