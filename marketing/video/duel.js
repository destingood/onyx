// Les deux séquences de l'accueil : même scène, même durée, seule la fréquence d'affichage change.
// 6 s de vidéo à 60 images par seconde = 1,5 s de jeu ralentie 4 fois : 240 Hz donne 360 images, 60 Hz en garde une sur 4.
// Usage : node marketing/video/duel.js 60, puis 240   (écrit dans marketing/site/video/)
const ouvre = require('./navigateur.js'), fs = require('fs'), path = require('path');
const sortie = path.join(__dirname, '..', 'site', 'video'), N = 360;
async function film(nom, garde, mbits) {
  await ouvre(['scene.js', 'mp4.js'], async page => {
    page.setDefaultTimeout(0);
    const b64 = await page.evaluate(async ({ N, garde, mbits }) => {
      SCENE.prepare(2560, 1440);   // dessiné deux fois trop grand, puis réduit : les bords ne scintillent plus
      const c = document.createElement('canvas'); c.width = 1280; c.height = 720; const x = c.getContext('2d', { alpha: false }); x.imageSmoothingQuality = 'high';
      let vue = -1;
      const o = await filme(c, N, 60, mbits, i => { const k = Math.floor(i / garde) * garde; if (k !== vue) { x.drawImage(SCENE.image(k / N), 0, 0, 1280, 720); vue = k; } });
      let s = ''; for (let i = 0; i < o.length; i += 32768) s += String.fromCharCode.apply(null, o.subarray(i, i + 32768)); return btoa(s);
    }, { N, garde, mbits });
    fs.writeFileSync(path.join(sortie, nom), Buffer.from(b64, 'base64')); console.log(nom, Math.round(b64.length * 0.75 / 1024), 'Ko');
  });
}
fs.mkdirSync(sortie, { recursive: true });
film(...(process.argv[2] === '60' ? ['ecran-60.mp4', 4, 1.6] : ['ecran-240.mp4', 1, 2.6])).catch(e => { console.error(e.message); process.exit(1); });
