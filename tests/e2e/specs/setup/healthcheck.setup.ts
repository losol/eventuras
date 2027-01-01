import { expect, test as setup } from '@playwright/test';

setup('web app is reachable', async ({ request }) => {
  const response = await request.get('/');
  expect(response.ok(), `E2E_WEB_URL (${process.env.E2E_WEB_URL}) is not reachable`).toBeTruthy();
});
