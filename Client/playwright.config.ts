import { defineConfig } from '@playwright/test';
export default defineConfig({
  testDir: '../Tests', testMatch: '**/*.spec.ts', workers: 1,
  use: { baseURL: process.env['PRODUCT_BASE_URL'] ?? 'http://127.0.0.1:5091' }
});
