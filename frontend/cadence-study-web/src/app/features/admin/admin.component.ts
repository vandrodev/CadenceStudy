import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  AdminAuditLogItem,
  AdminService,
  AdminUsageSummary,
  AdminUserItem,
  BetaInviteItem,
} from '../../core/api/admin.service';
import { extractProblemMessage } from '../../core/models/problem-details.model';

@Component({
  selector: 'app-admin',
  imports: [FormsModule, CurrencyPipe, DatePipe],
  template: `
    <div class="container stack">
      <h1>Admin Governance</h1>

      @if (error()) {
        <div class="alert alert-error">{{ error() }}</div>
      }
      @if (success()) {
        <div class="alert alert-success">{{ success() }}</div>
      }

      @if (loading()) {
        <div class="card state-box">Loading admin dashboard...</div>
      } @else {
        @if (usage(); as u) {
          <section class="card panel stack">
            <div class="row-between">
              <h2>AI Usage & Kill Switch ({{ u.utcDate }})</h2>
              <button
                type="button"
                class="btn"
                [class.btn-primary]="u.isAiGenerationPaused"
                [class.btn-danger-outline]="!u.isAiGenerationPaused"
                (click)="toggleAiPause(u.isAiGenerationPaused)"
              >
                {{ u.isAiGenerationPaused ? 'Resume AI Generation' : 'Pause AI Generation' }}
              </button>
            </div>
            @if (u.isAiGenerationPaused) {
              <div class="alert alert-warning">
                AI generation is currently paused{{ u.aiPauseReason ? ': ' + u.aiPauseReason : '.' }}
              </div>
            }
            <div class="stats-grid">
              <div><strong>{{ u.totalCalls }}</strong><span>Calls Today</span></div>
              <div><strong>{{ u.totalInputTokens + u.totalOutputTokens }}</strong><span>Tokens Used</span></div>
              <div><strong>{{ u.estimatedSpendUsd | currency:'USD':'symbol':'1.2-4' }}</strong><span>Estimated Spend</span></div>
              <div><strong>{{ u.remainingDailySpendCapUsd | currency:'USD':'symbol':'1.2-4' }}</strong><span>Remaining Cap</span></div>
            </div>
          </section>
        }

        <section class="card panel stack">
          <h2>Beta Invites</h2>
          <form class="inline-form" (ngSubmit)="createInvite()">
            <input type="email" name="inviteEmail" required [(ngModel)]="inviteEmail" placeholder="learner@example.com" />
            <button type="submit" class="btn btn-primary">Send Invite</button>
          </form>
          <div class="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Email</th>
                  <th>Status</th>
                  <th>Created</th>
                  <th>Action</th>
                </tr>
              </thead>
              <tbody>
                @for (invite of invites(); track invite.id) {
                  <tr>
                    <td>{{ invite.normalizedEmail }}</td>
                    <td><span class="badge badge-neutral">{{ invite.status }}</span></td>
                    <td>{{ invite.createdAt | date:'short' }}</td>
                    <td>
                      @if (invite.status === 'Pending') {
                        <button type="button" class="btn btn-danger-outline" (click)="revokeInvite(invite.id)">
                          Revoke
                        </button>
                      }
                    </td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        </section>

        <section class="card panel stack">
          <h2>Users</h2>
          <div class="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Email</th>
                  <th>Role</th>
                  <th>Status</th>
                  <th>Last Login</th>
                  <th>Action</th>
                </tr>
              </thead>
              <tbody>
                @for (user of users(); track user.id) {
                  <tr>
                    <td>{{ user.email }}</td>
                    <td><span class="badge badge-neutral">{{ user.role }}</span></td>
                    <td>
                      <span class="badge" [class.badge-warning]="user.isBlocked" [class.badge-success]="!user.isBlocked">
                        {{ user.isBlocked ? 'Blocked' : 'Active' }}
                      </span>
                    </td>
                    <td>{{ user.lastLoginAt | date:'short' }}</td>
                    <td>
                      @if (user.isBlocked) {
                        <button type="button" class="btn btn-secondary" (click)="unblockUser(user.id)">
                          Unblock
                        </button>
                      } @else {
                        <button type="button" class="btn btn-danger-outline" (click)="blockUser(user.id)">
                          Block
                        </button>
                      }
                    </td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        </section>

        <section class="card panel stack">
          <h2>Recent Audit Logs</h2>
          <div class="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>When</th>
                  <th>Action</th>
                  <th>Target</th>
                </tr>
              </thead>
              <tbody>
                @for (log of auditLogs(); track log.id) {
                  <tr>
                    <td>{{ log.createdAt | date:'short' }}</td>
                    <td><strong>{{ log.action }}</strong></td>
                    <td class="small muted">{{ log.targetType }} ({{ log.targetId }})</td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        </section>
      }
    </div>
  `,
  styles: `
    .stack {
      display: flex;
      flex-direction: column;
      gap: 1.25rem;
    }
    h1 {
      margin: 0;
      font-size: 1.65rem;
    }
    h2 {
      margin: 0;
      font-size: 1.12rem;
    }
    .panel {
      padding: 1.35rem;
    }
    .row-between {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 1rem;
      flex-wrap: wrap;
    }
    .stats-grid {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(150px, 1fr));
      gap: 0.75rem;
      div {
        background: var(--bg-subtle);
        padding: 0.85rem;
        border-radius: var(--radius-md);
        display: flex;
        flex-direction: column;
      }
      strong {
        font-size: 1.25rem;
      }
      span {
        font-size: 0.82rem;
        color: var(--text-secondary);
      }
    }
    .inline-form {
      display: flex;
      gap: 0.6rem;
      flex-wrap: wrap;
      input {
        flex: 1;
        min-width: 220px;
        padding: 0.55rem 0.75rem;
        border: 1px solid var(--border-strong);
        border-radius: var(--radius-sm);
      }
    }
    .table-wrap {
      overflow-x: auto;
    }
    table {
      width: 100%;
      border-collapse: collapse;
      font-size: 0.9rem;
      th, td {
        text-align: left;
        padding: 0.55rem 0.6rem;
        border-bottom: 1px solid var(--border-color);
      }
      th {
        color: var(--text-secondary);
        font-weight: 600;
      }
    }
    .muted {
      color: var(--text-secondary);
    }
    .small {
      font-size: 0.82rem;
    }
  `,
})
export class AdminComponent implements OnInit {
  private readonly admin = inject(AdminService);

  protected readonly users = signal<AdminUserItem[]>([]);
  protected readonly invites = signal<BetaInviteItem[]>([]);
  protected readonly usage = signal<AdminUsageSummary | null>(null);
  protected readonly auditLogs = signal<AdminAuditLogItem[]>([]);
  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);
  protected readonly success = signal<string | null>(null);

  protected inviteEmail = '';

  async ngOnInit(): Promise<void> {
    await this.reload();
  }

  private async reload(): Promise<void> {
    this.loading.set(true);
    this.error.set(null);
    try {
      const [users, invites, usage, logs] = await Promise.all([
        this.admin.listUsers(),
        this.admin.listInvites(),
        this.admin.getUsage(),
        this.admin.listAuditLogs(),
      ]);
      this.users.set(users.items);
      this.invites.set(invites.items);
      this.usage.set(usage);
      this.auditLogs.set(logs.items);
    } catch (err) {
      this.error.set(extractProblemMessage(err, 'Failed to load admin data.'));
    } finally {
      this.loading.set(false);
    }
  }

  protected async createInvite(): Promise<void> {
    if (!this.inviteEmail.trim()) return;
    this.error.set(null);
    this.success.set(null);
    try {
      await this.admin.createInvite(this.inviteEmail.trim());
      this.inviteEmail = '';
      this.success.set('Beta invite created.');
      await this.reload();
    } catch (err) {
      this.error.set(extractProblemMessage(err, 'Failed to create invite.'));
    }
  }

  protected async revokeInvite(id: string): Promise<void> {
    this.error.set(null);
    this.success.set(null);
    try {
      await this.admin.revokeInvite(id);
      this.success.set('Invite revoked.');
      await this.reload();
    } catch (err) {
      this.error.set(extractProblemMessage(err, 'Failed to revoke invite.'));
    }
  }

  protected async blockUser(id: string): Promise<void> {
    this.error.set(null);
    this.success.set(null);
    try {
      await this.admin.blockUser(id, 'Blocked by administrator');
      this.success.set('User blocked.');
      await this.reload();
    } catch (err) {
      this.error.set(extractProblemMessage(err, 'Failed to block user.'));
    }
  }

  protected async unblockUser(id: string): Promise<void> {
    this.error.set(null);
    this.success.set(null);
    try {
      await this.admin.unblockUser(id);
      this.success.set('User unblocked.');
      await this.reload();
    } catch (err) {
      this.error.set(extractProblemMessage(err, 'Failed to unblock user.'));
    }
  }

  protected async toggleAiPause(currentlyPaused: boolean): Promise<void> {
    this.error.set(null);
    this.success.set(null);
    try {
      await this.admin.setAiGenerationStatus(
        !currentlyPaused,
        !currentlyPaused ? 'Paused by administrator' : undefined
      );
      this.success.set(!currentlyPaused ? 'AI generation paused.' : 'AI generation resumed.');
      await this.reload();
    } catch (err) {
      this.error.set(extractProblemMessage(err, 'Failed to update AI generation status.'));
    }
  }
}
