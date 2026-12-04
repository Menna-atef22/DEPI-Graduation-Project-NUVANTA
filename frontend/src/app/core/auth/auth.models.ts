export interface UserScope {
  companyId: number;
  branchId: number | null;
  departmentId: number | null;
}

export interface AuthUser {
  id: number;
  displayName: string;
  email: string;
  roles: string[];
  permissions: string[];
  scope: UserScope;
}

export interface AuthResponse {
  accessToken: string;
  tokenType: string;
  expiresAtUtc: string;
  refreshToken: string;
  refreshTokenExpiresAtUtc: string;
  user: AuthUser;
}

export interface Session {
  accessToken: string;
  refreshToken: string;
  user: AuthUser;
}
