import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { product } from './product-config';

interface Field { key: string; label: string; type: string; source?: string; values?: string[]; optional?: boolean; hint?: string; }
interface Action { action: string; label: string; fields: Field[]; editable?: boolean; dynamic?: boolean; }
interface Page { id: string; label: string; icon: string; table: string; columns: string[]; forms: Action[]; export?: boolean; kanban?: boolean; task?: boolean; }
export interface ProductConfig { name: string; tagline: string; summary: string; chart: string; chartsPage: string; accent: string; pages: Page[]; }
interface Row { id: string; values: Record<string, string>; }
interface Option { value: string; label: string; }
interface Dashboard {
  metrics: { label: string; value: string; note: string; }[];
  chart: { label: string; value: number; }[];
  tables: Record<string, Row[]>;
  options: Record<string, Option[]>;
  fields: Record<string, { key: string; label: string; type: string; required: boolean; }[]>;
}

@Component({ selector: 'inventory-app', imports: [FormsModule], templateUrl: './product.html' })
export class ProductApp {
  private readonly http = inject(HttpClient);
  protected readonly product = product;
  protected readonly data = signal<Dashboard | null>(null);
  protected readonly page = signal('overview');
  protected readonly loading = signal(true);
  protected readonly busy = signal(false);
  protected readonly error = signal('');
  protected readonly notice = signal('');
  protected readonly dark = signal(localStorage.getItem(product.accent + '-theme') === 'dark');
  protected readonly sidebar = signal(false);
  protected readonly collapsed = signal(false);
  protected readonly query = signal('');
  protected readonly filter = signal('');
  protected readonly pageIndex = signal(0);
  protected readonly resetPending = signal(false);
  protected readonly current = computed(() => product.pages.find(item => item.id === this.page()));
  protected readonly rows = computed(() => {
    const rows = this.data()?.tables[this.current()?.table ?? ''] ?? [];
    const query = this.query().trim().toLowerCase();
    return rows.filter(row => (!this.filter() || Object.values(row.values).includes(this.filter())) &&
      Object.values(row.values).some(value => value.toLowerCase().includes(query)));
  });
  protected readonly visibleRows = computed(() => this.rows().slice(this.pageIndex() * 10, (this.pageIndex() + 1) * 10));
  protected readonly filters = computed(() => {
    const key = this.current()?.columns.find(column => ['segment', 'status', 'stage'].includes(column));
    const rows = this.data()?.tables[this.current()?.table ?? ''] ?? [];
    return key ? [...new Set(rows.map(row => row.values[key]).filter(Boolean))].sort() : [];
  });
  protected readonly chartMax = computed(() => Math.max(1, ...(this.data()?.chart.map(item => item.value) ?? [])));
  protected values: Record<string, Record<string, string>> = {};
  protected activeForm = signal(0);
  protected dragged?: string;

  constructor() { void this.restore(); }

  private async restore(): Promise<void> {
    try { this.data.set(await firstValueFrom(this.http.get<Dashboard>('/api/dashboard'))); }
    catch (error) {
      if (!(error instanceof HttpErrorResponse && error.status === 401)) this.error.set('The workspace could not be loaded.');
    } finally { this.loading.set(false); }
  }

  protected select(id: string, filter = ''): void {
    this.page.set(id);
    this.activeForm.set(0);
    this.sidebar.set(false);
    this.query.set('');
    this.filter.set(filter);
    this.pageIndex.set(0);
    this.values = {};
    this.notice.set('');
    this.error.set('');
  }

  protected theme(): void {
    this.dark.update(value => !value);
    localStorage.setItem(product.accent + '-theme', this.dark() ? 'dark' : 'light');
  }

  protected fields(form: Action): Field[] {
    if (!form.dynamic) return form.fields;
    const selected = this.values[form.action]?.['workflow'];
    return [...form.fields, ...(this.data()?.fields[selected] ?? []).map(field => ({ ...field, optional: !field.required }))];
  }

  protected options(field: Field): Option[] {
    return field.source ? this.data()?.options[field.source] ?? []
      : field.values?.map(value => ({ value, label: value })) ?? [];
  }

  protected setField(action: string, key: string, value: string | number | null): void {
    const values = this.values[action] ??= {};
    if (key === 'workflow') {
      for (const field of this.data()?.fields[values['workflow']] ?? []) delete values[field.key];
    }
    values[key] = value == null ? '' : String(value);
  }

  protected edit(row: Row, form: Action): void {
    this.values[form.action] = { id: row.id, ...Object.fromEntries(form.fields.map(field => [field.key, row.values[field.key] ?? ''])) };
    this.activeForm.set(this.current()?.forms.indexOf(form) ?? 0);
  }

  protected label(key: string): string {
    return key === 'closeDate' ? 'Close date' : key === 'weighted' ? 'Weighted value (USD)' : key === 'value' ? 'Value (USD)' :
      key.charAt(0).toUpperCase() + key.slice(1);
  }

  protected async submit(form: Action): Promise<void> {
    if (await this.write('actions/' + form.action, this.values[form.action] ?? {}, 'Workspace updated.'))
      delete this.values[form.action];
  }

  protected start(): Promise<boolean> { return this.write('demo', {}, 'Your isolated demo workspace is ready.'); }
  protected stage(id: string, stage: string): Promise<boolean> { return this.write('actions/stage', { id, stage }, 'Opportunity moved.'); }
  protected complete(id: string): Promise<boolean> { return this.write('actions/complete', { id }, 'Task updated.'); }
  protected async loadCsv(event: Event): Promise<void> {
    const input = event.target as HTMLInputElement;
    const file = input.files?.item(0);
    if (!file) return;
    if (file.size > 25000) { this.error.set('Choose a CSV file smaller than 25 KB.'); return; }
    this.setField('import', 'csv', await file.text());
  }

  protected async reset(): Promise<void> {
    if (await this.write('demo/reset', {}, 'The sample workspace was restored.')) {
      this.values = {};
      this.query.set('');
      this.filter.set('');
      this.pageIndex.set(0);
    }
    this.resetPending.set(false);
  }

  protected drop(event: DragEvent, stage: string): void {
    event.preventDefault();
    if (this.dragged) void this.stage(this.dragged, stage);
    this.dragged = undefined;
  }

  private async write(path: string, body: object, notice: string): Promise<boolean> {
    if (this.busy()) return false;
    this.busy.set(true);
    this.error.set('');
    this.notice.set('');
    try {
      this.data.set(await firstValueFrom(this.http.post<Dashboard>('/api/' + path, body, { headers: { 'X-Product-Request': '1' } })));
      this.notice.set(notice);
      return true;
    } catch (error) {
      if (error instanceof HttpErrorResponse && error.status === 401) {
        this.data.set(null);
        this.error.set('The demo expired. Start a new workspace to continue.');
      } else this.error.set(error instanceof HttpErrorResponse ? error.error?.detail ?? 'The request could not be completed.' : 'The request could not be completed.');
      return false;
    } finally { this.busy.set(false); }
  }
}
