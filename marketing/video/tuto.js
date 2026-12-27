// Tutoriel de la page Télécharger. Usage : node marketing/video/tuto.js [images <dossier> t1 t2…]
const ouvre = require('./navigateur.js'), fs = require('fs'), path = require('path'), ici = n => path.join(__dirname, n), IPS = 30;
const b64 = f => 'data:image/png;base64,' + fs.readFileSync(f).toString('base64');
const sources = { icone: b64(ici('../site/icone.png')) }; for (const n of ['simple', 'detail', 'expert', 'sante']) sources[n] = b64(ici('captures/' + n + '.png'));
const [, , mode, dossier, ...ts] = process.argv;
ouvre(['plan-tuto.js', 'mp4.js'], async page => {
  page.setDefaultTimeout(0);
  const d = await page.evaluate(async s => { window.c = document.createElement('canvas'); c.width = 1280; c.height = 720; await TUTO.charge(c, s); return TUTO.duree; }, sources);
  console.log('durée', d, 's');
  if (mode === 'images') { for (const t of ts) fs.writeFileSync(path.join(dossier, 't' + t + '.png'), Buffer.from((await page.evaluate(t => { TUTO.image(t); return c.toDataURL('image/png'); }, +t)).split(',')[1], 'base64')); return; }
  const o = await page.evaluate(async ({ n, ips }) => { const o = await filme(c, n, ips, 1.6, i => TUTO.image(i / ips)); let s = ''; for (let i = 0; i < o.length; i += 32768) s += String.fromCharCode.apply(null, o.subarray(i, i + 32768)); return btoa(s); }, { n: Math.round(d * IPS), ips: IPS });
  const f = ici('../site/video/prise-en-main.mp4'); fs.writeFileSync(f, Buffer.from(o, 'base64')); console.log(path.basename(f), Math.round(fs.statSync(f).size / 1024), 'Ko');
}).catch(e => { console.error(e.message); process.exit(1); });
