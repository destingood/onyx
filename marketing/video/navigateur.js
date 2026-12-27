// Ouvre le Chrome déjà installé, sans fenêtre, avec la carte graphique : c'est lui qui dessine et encode.
const path = require('path'), { execSync } = require('child_process');
const racine = execSync('npm root -g').toString().trim();
const { chromium } = require(path.join(racine, 'playwright'));
module.exports = async function (scripts, corps) {
  const nav = await chromium.launch({ channel: 'chrome', headless: true, args: ['--use-angle=d3d11', '--enable-gpu', '--ignore-gpu-blocklist', '--allow-file-access-from-files'] });
  try {
    const page = await nav.newPage();
    page.on('console', m => console.log('  page :', m.text())); page.on('pageerror', e => console.log('  ERREUR :', e.message));
    await page.goto('file:///' + path.join(__dirname, 'vide.html').replace(/\\/g, '/'));
    for (const s of scripts) await page.addScriptTag({ path: path.join(__dirname, s) });
    return await corps(page);
  } finally { await nav.close(); }
};
