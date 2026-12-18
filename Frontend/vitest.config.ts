import { defineConfig } from 'vitest/config';
import react from '@vitejs/plugin-react';
import { appVersionDefine } from './scripts/app-version.mjs';

export default defineConfig({
  plugins: [react()],
  define: appVersionDefine({ requireCommit: false }),
  test: {
    environment: 'jsdom',
    coverage: {
      provider: 'v8',
      include: ['src/**/*.{ts,tsx}'],
      exclude: ['src/**/*.d.ts'],
      reporter: ['text', 'lcov', 'html'],
      reportsDirectory: 'coverage',
      thresholds: {
        lines: 80,
        statements: 80,
      },
    },
  },
});
