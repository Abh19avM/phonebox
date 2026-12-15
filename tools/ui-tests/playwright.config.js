// Runs the UI tests against the web demo: python3 tools/pages/build.py builds it, a static server serves it.
const { defineConfig } = require('@playwright/test');
const path = require('path');

const root = path.resolve(__dirname, '..', '..');
const site = path.join(root, '.ui-site');
const python = process.platform === 'win32' ? 'python' : 'python3';

module.exports = defineConfig({
  testDir: __dirname,
  timeout: 30_000,
  retries: process.env.CI ? 1 : 0,
  forbidOnly: !!process.env.CI,
  reporter: process.env.CI ? [
    ['list'],
    ['html', { open: 'never', outputFolder: path.join(root, 'ui-test-report') }],
    ...(process.env.UI_TEST_MANIFEST ? [['./shard-manifest.js']] : []),
  ] : 'list',
  use: {
    baseURL: 'http://127.0.0.1:8781/',
    viewport: { width: 780, height: 360 },
    trace: 'retain-on-failure',
  },
  webServer: {
    command: `${python} "${path.join(root, 'tools', 'pages', 'build.py')}" "${site}" && ${python} "${path.join(__dirname, 'serve.py')}" "${site}" 8781`,
    url: 'http://127.0.0.1:8781/panel/',
    reuseExistingServer: !process.env.CI,
    timeout: 60_000,
  },
});
