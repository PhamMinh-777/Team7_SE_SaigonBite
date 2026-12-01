
const { defineConfig } = require('@playwright/test');
const path = require('node:path');

const root = path.resolve(__dirname, '../..');

if (
  !process.env.UC3_E2E_RUN ||
  !process.env.UC3_SQL_INSTANCE ||
  !process.env.UC3_E2E_OUTPUT
) {
  throw new Error(
    'Run Run-UC3E2E.ps1 instead of npm test directly.'
  );
}

const out = process.env.UC3_E2E_OUTPUT;
const url = 'http://localhost:5114';

module.exports = defineConfig({
  testDir: './specs',

  workers: 1,
  fullyParallel: false,
  retries: 0,

  timeout: 60000,
  globalTimeout: 900000,

  expect: {
    timeout: 10000
  },

  outputDir: path.join(out, 'test-results'),

  reporter: [
    ['list'],
    ['html', {
      outputFolder: path.join(out, 'html-report'),
      open: 'never'
    }],
    ['json', {
      outputFile: path.join(out, 'results.json')
    }],
    ['junit', {
      outputFile: path.join(out, 'junit.xml')
    }]
  ],

  use: {
    channel: 'chrome',
    browserName: 'chromium',
    baseURL: url,

    headless: process.env.UC3_HEADED !== '1',

    viewport: {
      width: 1440,
      height: 900
    },

    screenshot: 'only-on-failure',
    trace: 'retain-on-failure',
    video: 'off',

    actionTimeout: 10000,
    navigationTimeout: 20000
  },

  webServer: {
    command:
      'dotnet run --project SaigonBite/SaigonBite.csproj --no-build --no-launch-profile --urls http://localhost:5114',

    cwd: root,
    url: url + '/health/db',

    reuseExistingServer: false,
    timeout: 90000,

    stdout: 'ignore',
    stderr: 'pipe',

    env: {
      ASPNETCORE_ENVIRONMENT: 'Development',
      DOTNET_ENVIRONMENT: 'Development',

      Logging__LogLevel__Default: 'Warning',
      Logging__LogLevel__Microsoft: 'Warning',
      Logging__LogLevel__Microsoft__EntityFrameworkCore__Database__Command: 'Warning',

      ConnectionStrings__DefaultConnection:
        `Server=${process.env.UC3_SQL_INSTANCE};Database=SaigonBiteUC3Dev;Trusted_Connection=True;TrustServerCertificate=True;Encrypt=False`
    }
  }
});
