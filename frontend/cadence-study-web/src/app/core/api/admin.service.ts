import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../../environments/environment';

export interface AdminUserItem {
  id: string;
  email: string;
  displayName: string;
  role: string;
  isBlocked: boolean;
  blockedReason: string | null;
  customDailyTokenLimit: number | null;
  customDailyAiRequestLimit: number | null;
  customMaxConcurrentAiCalls: number | null;
  lastLoginAt: string;
}

export interface BetaInviteItem {
  id: string;
  normalizedEmail: string;
  status: string;
  createdAt: string;
  acceptedAt: string | null;
  revokedAt: string | null;
}

export interface AdminUsageSummary {
  utcDate: string;
  isAiGenerationPaused: boolean;
  aiPauseReason: string | null;
  totalCallsToday: number;
  completedCallsToday: number;
  activeReservedCalls: number;
  inputTokensToday: number;
  outputTokensToday: number;
  estimatedSpendTodayUsd: number;
  globalDailySpendCapUsd: number;
  remainingDailySpendCapUsd: number;
}

export interface AdminAuditLogItem {
  id: string;
  adminUserId: string | null;
  action: string;
  targetType: string;
  targetId: string;
  detailsJson: string;
  createdAt: string;
}

export interface UpdateGlobalLimitsPayload {
  globalDailySpendCapUsd: number;
  defaultUserDailyTokenLimit: number;
  defaultUserDailyAiRequestLimit: number;
  defaultUserMaxConcurrentAiCalls: number;
  globalMaxConcurrentAiCalls: number;
  ipRequestsPerMinuteLimit: number;
  userRequestsPerMinuteLimit: number;
  userQuizAttemptsPerMinuteLimit: number;
}

@Injectable({ providedIn: 'root' })
export class AdminService {
  private readonly http = inject(HttpClient);
  private readonly apiBase = environment.apiBaseUrl;

  listUsers(): Promise<AdminUserItem[]> {
    return firstValueFrom(this.http.get<AdminUserItem[]>(`${this.apiBase}/api/admin/users`));
  }

  blockUser(userId: string, reason?: string): Promise<void> {
    return firstValueFrom(
      this.http.post<void>(`${this.apiBase}/api/admin/users/${userId}/block`, { reason: reason || null })
    );
  }

  unblockUser(userId: string): Promise<void> {
    return firstValueFrom(
      this.http.post<void>(`${this.apiBase}/api/admin/users/${userId}/unblock`, {})
    );
  }

  updateUserLimits(
    userId: string,
    payload: {
      customDailyTokenLimit: number | null;
      customDailyAiRequestLimit: number | null;
      customMaxConcurrentAiCalls: number | null;
    }
  ): Promise<void> {
    return firstValueFrom(
      this.http.put<void>(`${this.apiBase}/api/admin/users/${userId}/limits`, payload)
    );
  }

  listInvites(): Promise<BetaInviteItem[]> {
    return firstValueFrom(
      this.http.get<BetaInviteItem[]>(`${this.apiBase}/api/admin/invites`)
    );
  }

  createInvite(email: string): Promise<BetaInviteItem> {
    return firstValueFrom(
      this.http.post<BetaInviteItem>(`${this.apiBase}/api/admin/invites`, { email })
    );
  }

  revokeInvite(inviteId: string): Promise<void> {
    return firstValueFrom(
      this.http.delete<void>(`${this.apiBase}/api/admin/invites/${inviteId}`)
    );
  }

  getUsage(): Promise<AdminUsageSummary> {
    return firstValueFrom(
      this.http.get<AdminUsageSummary>(`${this.apiBase}/api/admin/usage`)
    );
  }

  updateGlobalLimits(payload: UpdateGlobalLimitsPayload): Promise<void> {
    return firstValueFrom(
      this.http.put<void>(`${this.apiBase}/api/admin/limits`, payload)
    );
  }

  setAiGenerationStatus(isPaused: boolean, reason?: string): Promise<void> {
    return firstValueFrom(
      this.http.put<void>(`${this.apiBase}/api/admin/ai-status`, {
        isPaused,
        reason: reason || null,
      })
    );
  }

  listAuditLogs(): Promise<AdminAuditLogItem[]> {
    return firstValueFrom(
      this.http.get<AdminAuditLogItem[]>(`${this.apiBase}/api/admin/audit-logs`)
    );
  }
}
