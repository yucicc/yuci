const { chromium } = require('playwright');
(async () => {
  const [,, html, out, font] = process.argv;
  const browser = await chromium.launch();
  const page = await browser.newPage({ viewport: { width: 1024, height: 1024 }, deviceScaleFactor: 1 });
  await page.goto('file://' + html);
  if (font) await page.evaluate(f => document.documentElement.style.setProperty('--title-font', f), font);
  await page.evaluate(() => document.fonts.ready);
  await page.waitForTimeout(400);
  await page.locator('#poster').screenshot({ path: out });
  await browser.close();
})();
