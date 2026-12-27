// Images d'attente : la première chose affichée, et la seule si la vidéo ne se charge pas. Usage : node marketing/video/affiches.js
const ouvre = require('./navigateur.js'), fs = require('fs'), path = require('path'), ici = n => path.join(__dirname, n);
const b64 = f => 'data:image/png;base64,' + fs.readFileSync(f).toString('base64');
const sources = { icone: b64(ici('../site/icone.png')) }; for (const n of ['simple', 'detail', 'expert', 'sante']) sources[n] = b64(ici('captures/' + n + '.png'));
ouvre(['scene.js', 'plan-tuto.js'], async page => {
  const r = await page.evaluate(async s => {
    const c = document.createElement('canvas'); c.width = 1280; c.height = 720; const o = {};
    await TUTO.charge(c, s); TUTO.image(26); o['prise-en-main.jpg'] = c.toDataURL('image/jpeg', .82);
    SCENE.prepare(2560, 1440); c.getContext('2d').drawImage(SCENE.image(0), 0, 0, 1280, 720); o['ecran.jpg'] = c.toDataURL('image/jpeg', .8);
    return o;
  }, sources);
  for (const n in r) { const f = ici('../site/video/' + n); fs.writeFileSync(f, Buffer.from(r[n].split(',')[1], 'base64')); console.log(n, Math.round(fs.statSync(f).size / 1024), 'Ko'); }
}).catch(e => { console.error(e.message); process.exit(1); });
