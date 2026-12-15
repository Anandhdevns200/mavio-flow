import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';

interface StaffAccount { id: string; email: string; role: 'StaffAdmin' | 'StaffAuditor'; enabled: boolean; }

@Component({
  selector: 'inventory-app',
  imports: [FormsModule],
  template: `
    <div class="app"><main class="staff">
      <a href="/">Return to Inventory</a>
      <h1>Inventory staff access</h1>
      @if (error()) { <p class="error" role="alert">{{ error() }}</p> }
      @if (profile(); as account) {
        <p>{{ account.email }} · {{ account.role === 'StaffAdmin' ? 'Administrator' : 'Auditor' }}</p>
        <button class="secondary" type="button" (click)="logout()">Sign out</button>
        <section class="panel"><h2>Staff accounts</h2>
          @for (entry of accounts(); track entry.id) {
            <div class="alert-row"><div><strong>{{ entry.email }}</strong><small>{{ entry.role === 'StaffAdmin' ? 'Administrator' : 'Auditor' }} · {{ entry.enabled ? 'Enabled' : 'Disabled' }}</small></div>
              @if (account.role === 'StaffAdmin' && account.id !== entry.id) {
                <button class="secondary" type="button" (click)="toggle(entry)">{{ entry.enabled ? 'Disable' : 'Enable' }}</button>
              }
            </div>
          }
        </section>
        @if (account.role === 'StaffAdmin') {
          <form class="panel" (ngSubmit)="create()"><h2>Add staff account</h2>
            <label>Email <input type="email" name="email" [(ngModel)]="newAccount.email" required></label>
            <label>Initial password <input type="password" minlength="12" maxlength="128" name="password" [(ngModel)]="newAccount.password" autocomplete="new-password" required></label>
            <label>Role <select name="role" [(ngModel)]="newAccount.role"><option value="StaffAuditor">Auditor</option><option value="StaffAdmin">Administrator</option></select></label>
            <button class="primary" type="submit" [disabled]="busy()">Create account</button>
          </form>
        }
      } @else if (available()) {
        <form class="panel" (ngSubmit)="login()">
          <label>Email <input type="email" name="email" [(ngModel)]="credentials.email" autocomplete="username" required></label>
          <label>Password <input type="password" name="password" [(ngModel)]="credentials.password" autocomplete="current-password" required></label>
          <button class="primary" type="submit" [disabled]="busy()">Sign in</button>
        </form>
      } @else { <p>Staff sign-in is disabled for the public demo.</p> }
    </main></div>
  `
})
export class StaffApp {
  private readonly http = inject(HttpClient);
  protected readonly available = signal(false);
  protected readonly busy = signal(false);
  protected readonly error = signal('');
  protected readonly profile = signal<StaffAccount | null>(null);
  protected readonly accounts = signal<StaffAccount[]>([]);
  protected credentials = { email: '', password: '' };
  protected newAccount = { email: '', password: '', role: 'StaffAuditor' };
  constructor() { void this.restore(); }

  private async restore(): Promise<void> {
    try {
      const config = await firstValueFrom(this.http.get<{ enabled: boolean }>('/api/staff/available'));
      this.available.set(config.enabled);
      if (config.enabled) {
        this.profile.set(await firstValueFrom(this.http.get<StaffAccount>('/api/staff/session')));
        await this.load();
      }
    } catch (error) {
      if (!(error instanceof HttpErrorResponse && [401, 403].includes(error.status))) this.error.set('Staff access could not be loaded.');
    }
  }

  protected async login(): Promise<void> {
    await this.perform(async () => {
      this.profile.set(await this.write<StaffAccount>('POST', '/api/staff/login', this.credentials));
      this.credentials.password = '';
      await this.load();
    });
  }

  protected async logout(): Promise<void> {
    await this.perform(async () => {
      await this.write('POST', '/api/staff/logout', {});
      this.profile.set(null);
      this.accounts.set([]);
    });
  }

  protected async create(): Promise<void> {
    await this.perform(async () => {
      await this.write('POST', '/api/staff/accounts', this.newAccount);
      this.newAccount = { email: '', password: '', role: 'StaffAuditor' };
      await this.load();
    });
  }

  protected async toggle(account: StaffAccount): Promise<void> {
    await this.perform(async () => {
      await this.write('PUT', '/api/staff/accounts/' + account.id, { enabled: !account.enabled });
      await this.load();
    });
  }

  private async load(): Promise<void> {
    this.accounts.set(await firstValueFrom(this.http.get<StaffAccount[]>('/api/staff/accounts')));
  }

  private write<T>(method: string, path: string, body: object): Promise<T> {
    return firstValueFrom(this.http.request<T>(method, path, { body, headers: { 'X-Product-Request': '1' } }));
  }

  private async perform(action: () => Promise<void>): Promise<void> {
    if (this.busy()) return;
    this.busy.set(true);
    this.error.set('');
    try { await action(); }
    catch (error) {
      this.error.set(error instanceof HttpErrorResponse && error.status === 401 ? 'Invalid email or password.'
        : error instanceof HttpErrorResponse ? error.error?.detail ?? 'The staff request could not be completed.'
        : 'The staff request could not be completed.');
    } finally { this.busy.set(false); }
  }
}
