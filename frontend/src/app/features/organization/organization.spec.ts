import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';

import { ApiService } from '../../core/api/api.service';
import { Department } from '../../core/api/models';
import { AuthService } from '../../core/auth/auth.service';
import { Organization } from './organization';

const it5: Department = { departmentID: 5, companyID: 1, branchID: 1, parentDepartmentID: null, departmentName: 'IT', description: null };

describe('Organization', () => {
  const create = vi.fn(() => of(it5));
  const update = vi.fn(() => of(it5));

  function setup() {
    create.mockClear(); update.mockClear();
    TestBed.configureTestingModule({
      providers: [
        { provide: AuthService, useValue: { hasPermission: () => true } },
        { provide: ApiService, useValue: { departments: () => of([it5]), costCenters: () => of([]), createDepartment: create, updateDepartment: update } },
      ],
    });
    return TestBed.createComponent(Organization).componentInstance;
  }

  it('creates a department with a trimmed name and no id', () => {
    const page = setup();
    page.startNew();
    page.form.departmentName = '  Legal ';
    page.save();
    expect(create).toHaveBeenCalledTimes(1);
    expect((create.mock.calls[0] as unknown as [{ departmentName: string }])[0].departmentName).toBe('Legal');
  });

  it('keeps the branch when editing and refuses to make a department its own parent', () => {
    const page = setup();
    page.edit(it5);
    page.form.parentDepartmentID = 5;
    page.save();
    expect(page.error()).toContain('own parent');
    expect(update).not.toHaveBeenCalled();

    page.form.parentDepartmentID = null;
    page.save();
    const [id, body] = update.mock.calls[0] as unknown as [number, { branchID: number }];
    expect(id).toBe(5);
    expect(body.branchID).toBe(1);
  });

  it('requires a name', () => {
    const page = setup();
    page.startNew();
    page.save();
    expect(page.error()).toContain('name');
    expect(create).not.toHaveBeenCalled();
  });
});
