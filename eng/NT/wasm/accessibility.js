// Copyright (c) Ice Tea Group LLC.
// Licensed under the MIT license.
//
// Assistive technologies in the page (docs/ACCESSIBILITY.md, "Browser") on samples/MauiNtGallery.Browser, with and without
// JavaScript Promise Integration: the button that turns the elements on, the roles, names, values and states Chromium
// computes from them (what a screen reader gets), the focus that follows MAUI's, typing through the text field that stands
// for an Entry, the click and the focus of an assistive technology, a picker's list, an alert, a grid's cells, and turning
// it off again. Needs Playwright.
//
//   node eng/NT/wasm/accessibility.js <published wwwroot> [screenshot folder]
//
// Exit code: the number of failed checks.
'use strict';

const path = require('path');
const { serve } = require('./serve.js');

async function run(page, name, url, shots) {
  let failed = 0;
  const check = (ok, text) => {
    console.log(`${ok ? 'PASS' : 'FAIL'} ${name}: ${text}`);
    failed += ok ? 0 : 1;
  };
  const until = async (test, text) => {
    for (let i = 0; i < 60; i++) {
      if (await test().catch(() => false)) {
        check(true, text);
        return;
      }

      await page.waitForTimeout(50);
    }

    check(false, text);
  };
  // As a screen reader clicks: a click event without a pointer.
  const press = (role, label) => page.getByRole(role, { name: label, exact: true }).first().evaluate((el) => el.click(), undefined, { timeout: 5000 });
  const focused = (label, role) => until(() => page.evaluate(([n, r]) => {
    const el = document.activeElement;
    return el.getAttribute('aria-label') === n && (!r || el.getAttribute('role') === r);
  }, [label, role]), `the focus is on "${label}"`);
  const client = await page.context().newCDPSession(page);
  /** The accessibility properties Chromium gives to assistive technologies. */
  const ax = async (role, label) => {
    const { nodes } = await client.send('Accessibility.getFullAXTree');
    const node = nodes.find((n) => !n.ignored && n.role?.value === role && n.name?.value === label);
    return node && { value: node.value?.value, ...Object.fromEntries((node.properties ?? []).map((p) => [p.name, p.value.value])) };
  };
  const open = async (gallery) => {
    await page.goto(`${url}?env.MAUINT_GALLERY_PAGE=${encodeURIComponent(gallery)}`);
    await page.locator('#maui-nt-a11y-button').waitFor({ state: 'attached', timeout: 60000 });
  };

  await open('Standard controls');
  check(await page.locator('[data-a11y-node]').count() === 0, 'no element before accessibility is turned on');
  check(/screen reader/.test(await page.locator('#maui-nt-input').getAttribute('aria-label')), 'the text field says how to turn it on');
  await press('button', 'Turn on accessibility');
  await until(async () => await page.getByRole('button', { name: 'Delete file...' }).count() === 1, 'the elements are there');

  // Roles, names, values, states.
  const tree = {
    'region/MAUI NT Gallery': {}, 'button/Accent': {}, 'button/Disabled': { disabled: true }, 'textbox/Name': {}, 'textbox/Notes': { multiline: true },
    'combobox/Country': { expanded: false }, 'checkbox/Checked': { checked: 'true' }, 'switch/Switched on': { checked: 'true' }, 'radio/One': { checked: 'true' }, 'radio/Two': { checked: 'false' },
    'slider/Slider': { value: 0.4, valuemax: 1 }, 'progressbar/Progress': { value: 0.65 }, 'spinbutton/Stepper': { value: 3 },
  };
  for (const [key, expected] of Object.entries(tree)) {
    const [role, label] = [key.slice(0, key.indexOf('/')), key.slice(key.indexOf('/') + 1)];
    const node = await ax(role, label);
    const wrong = node ? Object.entries(expected).filter(([k, v]) => typeof v === 'number' ? !(Math.abs(node[k] - v) < 1e-6) : node[k] !== v).map(([k]) => `${k}=${node[k]}`) : ['missing'];
    check(wrong.length === 0, `${key} ${wrong.join(' ')}`);
  }

  check(await page.getByText('No dialog yet').count() === 1, 'static text');

  // Typing in an Entry: the page's text field has its text and caret.
  await press('textbox', 'Name');
  await focused('Name');
  await page.keyboard.type('Ada');
  await until(() => page.evaluate(() => document.activeElement.value === 'Ada'), 'the text of the field');
  await page.keyboard.press('ArrowLeft');
  await until(() => page.evaluate(() => document.activeElement.selectionStart === 2), 'the caret follows the arrow key');
  await page.keyboard.press('Backspace');
  await until(() => page.evaluate(() => document.activeElement.value === 'Aa'), 'the edit');
  await page.keyboard.press('Tab');
  await focused('Password');
  await until(() => page.evaluate(() => document.activeElement.type === 'password'), 'a password field for a password');
  await page.keyboard.type('x1y2');
  await page.waitForTimeout(300);
  check(!(await page.content()).includes('x1y2'), 'the password is not in the page');
  await until(async () => await page.locator('[role=textbox][aria-label=Name]').textContent() === 'Aa', 'the text of a field without the focus');

  // What an assistive technology does.
  const box = page.getByRole('checkbox').nth(1);
  await box.evaluate((el) => el.click());
  await until(async () => await box.getAttribute('aria-checked') === 'true', 'a click checks the check box');
  await until(() => box.evaluate((el) => el === document.activeElement), 'the check box has the focus');
  await page.keyboard.press('Space');
  await until(async () => await box.getAttribute('aria-checked') === 'false', 'the space bar unchecks it');
  // The mouse works as before, on the canvas under the elements, which are where the controls are drawn.
  const place = await box.boundingBox();
  await page.mouse.click(place.x + place.width / 2, place.y + place.height / 2);
  await until(async () => await box.getAttribute('aria-checked') === 'true', 'a click of the mouse checks it');
  // (The click events that follow a pointer are the application's already: for a second, none counts as a screen reader's.)
  await page.waitForTimeout(1100);
  check(await box.getAttribute('aria-checked') === 'true', 'and only once');
  await press('radio', 'Two');
  await until(async () => (await ax('radio', 'Two'))?.checked === 'true' && (await ax('radio', 'One'))?.checked === 'false', 'the radio buttons');
  const slider = page.getByRole('slider');
  await slider.evaluate((el) => el.focus());
  await page.keyboard.press('ArrowRight');
  await until(async () => Number(await slider.getAttribute('aria-valuenow')) > 0.4, 'the arrow key moves the slider');

  // A picker's list.
  const themes = page.getByRole('combobox').first();
  await themes.evaluate((el) => el.click());
  const item = page.locator('[data-a11y-node][aria-label=Material]');
  await until(async () => await item.count() === 1, 'the list of the picker is open');
  await item.evaluate((el) => el.click(), undefined, { timeout: 5000 });
  await until(async () => await themes.textContent() === 'Material', 'the value of the picker');

  // An alert: a dialog, and nothing else.
  await press('button', 'Delete file...');
  await until(async () => (await ax('dialog', 'Delete file'))?.modal === true, 'the alert is a modal dialog');
  await until(async () => !(await ax('button', 'Accent')), 'the page behind it is hidden');
  if (shots) {
    await page.screenshot({ path: path.join(shots, `accessibility-${name}.png`) });
  }

  await press('button', 'Delete');
  await until(async () => await page.getByText('report.pdf deleted').count() === 1, 'the button of the alert');

  // The choice is remembered. A grid: rows and cells.
  await open('Inputs');
  await until(async () => await page.getByRole('gridcell').count() > 27, 'the days of a calendar are cells, without turning it on again');
  check(await page.getByRole('row').evaluateAll((rows) => rows.every((r) => r.querySelectorAll('[role=gridcell]').length <= 7)), 'a week has seven days');

  // The self-drawn modern controls: their parts.
  await press('radio', 'Dark');
  await until(async () => (await ax('radio', 'Dark'))?.checked === 'true' && (await ax('radio', 'System'))?.checked === 'false', 'the segments of a segmented button');
  const hue = page.getByRole('slider', { name: 'Hue' });
  const before = Number(await hue.getAttribute('aria-valuenow'));
  check(before > 0 && /°/.test(await hue.getAttribute('aria-valuetext')), 'the hue of a color picker is a slider');
  await press('button', 'Increase');
  await until(async () => await page.locator('[role=textbox][aria-label=Quantity]').textContent() === '4', 'the button of a number box');
  await press('button', 'Turn off accessibility');
  await until(async () => await page.locator('[data-a11y-node]').count() === 0, 'turned off again');
  return failed;
}

(async () => {
  const [root, shots] = process.argv.slice(2);
  if (!root) {
    console.error('usage: node accessibility.js <published wwwroot> [screenshot folder]');
    process.exit(2);
  }

  const { chromium } = require('playwright');
  const server = await serve(root);
  const browser = await chromium.launch();
  const results = await Promise.all(['jspi', 'no-jspi'].map(async (name) => {
    const context = await browser.newContext({ viewport: { width: 1280, height: 1100 } });
    const page = await context.newPage();
    if (name === 'no-jspi') {
      await page.addInitScript(() => {
        delete WebAssembly.Suspending;
        delete WebAssembly.promising;
      });
    }

    const errors = [];
    page.on('pageerror', (error) => errors.push(error.message));
    let failed;
    try {
      failed = await run(page, name, `http://127.0.0.1:${server.address().port}/`, shots);
    } catch (error) {
      console.log(`FAIL ${name}: ${error.message}`);
      failed = 1;
    }

    errors.forEach((error) => console.log(`FAIL ${name}: page error: ${error}`));
    return failed + errors.length;
  }));
  await browser.close();
  server.close();
  const failed = results.reduce((sum, n) => sum + n, 0);
  console.log(failed === 0 ? 'Accessibility test passed.' : `Accessibility test: ${failed} failed.`);
  process.exit(failed);
})().catch((error) => {
  console.error(error);
  process.exit(1);
});
