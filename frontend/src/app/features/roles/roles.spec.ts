import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';

import { ApiService } from '../../core/api/api.service';
import { Permission, RoleDetail } from '../../core/api/models';
import { AuthService } from '../../core/auth/auth.service';
import { Roles } from './roles';

const perms: Permission[] = [
  { permissionID: 1, permissionName: 'Budget.View', description: null },
  { permissionID: 2, permissionName: 'Budget.Approve', description: null },
  { permissionID: 3, permissionName: 'Users.View', description: null },
];
const role = (id: number, companyID: number | null, permissions: string[]): RoleDetail => ({
  roleID: id, companyID, roleName: 'R' + id, description: null, hierarchyLevel: 4, reportsToRoleID: null, reportsToRoleName: null, isTechnicalOnly: false, dataScope: 'Own', permissions,
});

describe('Roles', () => {
  const setRolePermissions = vi.fn((_id: number, _ids: number[]) => of(role(10, 1, [])));

  function setup(held: string[]) {
    setRolePermissions.mockClear();
    TestBed.configureTestingModule({
      providers: [
        { provide: AuthService, useValue: { hasPermission: (...n: string[]) => n.some((x) => held.includes(x)) } },
        { provide: ApiService, useValue: { roles: () => of([role(10, 1, ['Budget.View']), role(11, null, [])]), permissions: () => of(perms), setRolePermissions, saveRole: () => of(role(12, 1, [])) } },
      ],
    });
    return TestBed.createComponent(Roles).componentInstance;
  }

  it('groups permissions by area', () => {
    const page = setup(['Roles.Manage']);
    expect(page.groups().map((g) => g.area)).toEqual(['Budget', 'Users']);
    expect(page.groups()[0].items).toHaveLength(2);
  });

  it('shared (company-less) roles are read-only; company roles are editable only with Roles.Manage', () => {
    const manager = setup(['Roles.Manage']);
    expect(manager.editable(role(10, 1, []))).toBe(true);
    expect(manager.editable(role(11, null, []))).toBe(false);
  });

  it('you may only switch ON permissions you hold', () => {
    const page = setup(['Roles.Manage', 'Budget.View']);
    expect(page.canGrant('Budget.View')).toBe(true);
    expect(page.canGrant('Budget.Approve')).toBe(false);
  });

  it('saves the ids of exactly the permissions that are ticked', () => {
    const page = setup(['Roles.Manage', 'Budget.View', 'Users.View']);
    page.open(role(10, 1, ['Budget.View']));
    page.toggle('Users.View', true);
    page.toggle('Budget.View', false);
    page.savePermissions();

    expect(setRolePermissions).toHaveBeenCalledTimes(1);
    expect(setRolePermissions.mock.calls[0]).toEqual([10, [3]]);
  });

  it('refuses a new role without a name or with a level outside 0-5', () => {
    const page = setup(['Roles.Manage']);
    page.create();
    expect(page.error()).toContain('name');
    page.form.roleName = 'Clerk'; page.form.hierarchyLevel = 9;
    page.create();
    expect(page.error()).toContain('between 0 and 5');
  });
});
