export type UserRole = 'Learner' | 'Admin';

export interface CurrentUser {
  id: string;
  displayName: string;
  email: string;
  role: UserRole;
}

export interface AuthConfig {
  googleConfigured: boolean;
  devLoginEnabled: boolean;
}
