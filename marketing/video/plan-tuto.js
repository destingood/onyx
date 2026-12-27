// Tutoriel muet : le texte est dans l'image. Les écrans d'ONYX sont de vraies captures ; les cartes dessinées sont des schémas.
(function () {
  var W = 1280, H = 720, OR = '#E3B75C', OR2 = '#F2CF85', TX = '#EFE8D9', DX = '#B5AC9A', VERT = '#58C592', FOND = '#0B0A09';
  var P = '"Segoe UI Variable Display","Segoe UI",system-ui,sans-serif', x, im = {}, scenes = [], total = 0;
  function born(v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
  function sortie(v) { v = born(v); return 1 - Math.pow(1 - v, 4); }
  function doux(v) { v = born(v); return v * v * v * (v * (v * 6 - 15) + 10); }
  function mel(a, b, k) { return a + (b - a) * k; }
  function rr(a, b, w, h, r) { x.beginPath(); x.roundRect(a, b, w, h, r); }
  function ecrit(s, a, b, t, c, g, al) { x.font = (g || 600) + ' ' + t + 'px ' + P; x.fillStyle = c; x.textAlign = al || 'left'; x.textBaseline = 'alphabetic'; x.fillText(s, a, b); }
  function large(s, t, g) { x.font = (g || 600) + ' ' + t + 'px ' + P; return x.measureText(s).width; }
  function apparait(k, dy, f) { k = sortie(k); if (k <= 0) return; x.save(); x.globalAlpha *= k; x.translate(0, (1 - k) * dy); f(); x.restore(); }
  function fond() { x.fillStyle = FOND; x.fillRect(0, 0, W, H); var g = x.createRadialGradient(W * .5, H * 1.1, 60, W * .5, H * 1.1, 900); g.addColorStop(0, 'rgba(227,183,92,.13)'); g.addColorStop(1, 'rgba(227,183,92,0)'); x.fillStyle = g; x.fillRect(0, 0, W, H); }
  // pts : [seconde, a, b, …] ; entre deux points, mouvement amorti.
  function suit(pts, t) { if (t <= pts[0][0]) return pts[0].slice(1); for (var i = 1; i < pts.length; i++) if (t <= pts[i][0]) { var k = doux((t - pts[i - 1][0]) / (pts[i][0] - pts[i - 1][0])); return pts[i].slice(1).map(function (v, j) { return mel(pts[i - 1][j + 1], v, k); }); } return pts[pts.length - 1].slice(1); }
  function onde(a, b, d) { if (d < 0 || d > .6) return; x.save(); x.globalAlpha *= 1 - sortie(d / .6); x.strokeStyle = OR2; x.lineWidth = 3; x.beginPath(); x.arc(a, b, 8 + 34 * sortie(d / .6), 0, 7); x.stroke(); x.restore(); }
  function pointeur(a, b, clics, t) {
    clics.forEach(function (c) { onde(a, b, t - c); });
    var e = 1; clics.forEach(function (c) { var d = Math.abs(t - c); if (d < .12) e = Math.min(e, .86 + d / .12 * .14); });
    x.save(); x.translate(a, b); x.scale(1.5 * e, 1.5 * e); x.beginPath(); [[0, 0], [0, 19], [4.6, 14.8], [7.8, 21.6], [11, 20.2], [7.9, 13.6], [14, 13.2]].forEach(function (p, i) { i ? x.lineTo(p[0], p[1]) : x.moveTo(p[0], p[1]); }); x.closePath();
    x.shadowColor = 'rgba(0,0,0,.6)'; x.shadowBlur = 8; x.shadowOffsetY = 2; x.fillStyle = TX; x.fill(); x.shadowColor = 'transparent'; x.lineWidth = 1.2; x.strokeStyle = '#17110A'; x.stroke(); x.restore();
  }
  function legende(s, t, d) {
    if (!s.dit) return; var k = sortie((t - .25) / .7) * (1 - sortie((t - d + .35) / .3)); if (k <= 0) return;
    var tt = 33, w1 = large(s.dit, tt, 650), w2 = s.sous ? large(s.sous, 23, 450) : 0, w = Math.max(w1, w2) + 68, h = s.sous ? 104 : 70, a = (W - w) / 2, b = s.haut ? 30 : H - h - 30;
    x.save(); x.globalAlpha *= k; x.translate(0, (1 - k) * 22);
    x.shadowColor = 'rgba(0,0,0,.7)'; x.shadowBlur = 40; x.shadowOffsetY = 14; rr(a, b, w, h, 18); x.fillStyle = 'rgba(20,17,13,.96)'; x.fill(); x.shadowColor = 'transparent'; x.strokeStyle = 'rgba(227,183,92,.45)'; x.lineWidth = 1.5; x.stroke();
    ecrit(s.dit, W / 2, b + 46, tt, TX, 650, 'center'); if (s.sous) ecrit(s.sous, W / 2, b + 81, 23, DX, 450, 'center'); x.restore();
  }
  // Fenêtre d'ONYX filmée : cam = [t, centre x, centre y, zoom] dans les pixels de la capture ; curseur dans le même repère.
  function fenetre(nom, cam, cur, clics) {
    return function (t) {
      var i = im[nom], c = suit(cam, t), z = c[2]; x.save(); x.translate(W / 2, H / 2); x.scale(z, z); x.translate(-c[0], -c[1]);
      x.shadowColor = 'rgba(0,0,0,.8)'; x.shadowBlur = 60; x.shadowOffsetY = 20; rr(0, 0, i.width, i.height, 12); x.fillStyle = '#111'; x.fill(); x.shadowColor = 'transparent'; x.save(); x.clip(); x.drawImage(i, 0, 0); x.restore(); rr(0, 0, i.width, i.height, 12); x.strokeStyle = 'rgba(227,183,92,.35)'; x.lineWidth = 1.5 / z; x.stroke(); x.restore();
      if (cur) { var p = suit(cur, t); pointeur((p[0] - c[0]) * z + W / 2, (p[1] - c[1]) * z + H / 2, clics || [], t); }
    };
  }
  function logo(a, b, c) { x.save(); rr(a, b, c, c, c * .24); x.clip(); x.drawImage(im.icone, a, b, c, c); x.restore(); rr(a, b, c, c, c * .24); x.strokeStyle = 'rgba(227,183,92,.4)'; x.lineWidth = 1.5; x.stroke(); }
  function carte(a, b, w, h) { x.save(); x.shadowColor = 'rgba(0,0,0,.7)'; x.shadowBlur = 50; x.shadowOffsetY = 20; rr(a, b, w, h, 20); x.fillStyle = '#16130F'; x.fill(); x.restore(); rr(a, b, w, h, 20); x.strokeStyle = '#3A342B'; x.lineWidth = 1.5; x.stroke(); }
  function bouton(s, a, b, w, h, plein, k) { rr(a, b, w, h, 11); x.fillStyle = plein ? OR : '#1F1B16'; x.fill(); x.strokeStyle = plein ? OR : '#4A4235'; x.lineWidth = 1.5; x.stroke(); ecrit(s, a + w / 2, b + h / 2 + 8, 23, plein ? '#17110A' : TX, 600, 'center'); }
  function coche(a, b, k) { k = sortie(k); if (k <= 0) return; x.save(); x.globalAlpha *= k; x.beginPath(); x.arc(a, b, 19, 0, 7); x.fillStyle = 'rgba(88,197,146,.16)'; x.fill(); x.strokeStyle = VERT; x.lineWidth = 3.4; x.lineCap = x.lineJoin = 'round'; x.setLineDash([26 * k, 40]); x.beginPath(); x.moveTo(a - 8, b + 1); x.lineTo(a - 2, b + 7); x.lineTo(a + 9, b - 6); x.stroke(); x.restore(); }

  function ajoute(d, dit, sous, dessine, haut) { scenes.push({ deb: total, d: d, dit: dit, sous: sous, dessine: dessine, haut: haut }); total += d; }
  ajoute(3.2, '', '', function (t) {
    apparait(t / .9, 26, function () { logo(W / 2 - 62, 190, 124); });
    apparait((t - .18) / .9, 26, function () { ecrit('Installer ONYX', W / 2, 412, 66, TX, 700, 'center'); });
    apparait((t - .34) / .9, 26, function () { ecrit('et faire tes premiers réglages', W / 2, 466, 34, DX, 450, 'center'); });
  });
  ajoute(4.6, 'Ouvre le fichier que tu viens de télécharger', '', function (t) {
    apparait(t / .8, 28, function () {
      carte(290, 170, 700, 270); ecrit('Téléchargements', 330, 226, 25, DX, 500);
      rr(322, 262, 636, 118, 14); x.fillStyle = t > 2.5 ? 'rgba(227,183,92,.14)' : '#1D1914'; x.fill(); x.strokeStyle = t > 2.5 ? OR : '#332D24'; x.stroke();
      logo(350, 285, 72); ecrit('ONYX-Installation.exe', 448, 330, 32, TX, 620);
    });
    var p = suit([[.6, 1040, 560], [2.3, 640, 326]], t); if (t > .5) pointeur(p[0], p[1], [2.5, 2.74], t);
  });
  ajoute(7, '« Informations complémentaires », puis « Exécuter quand même »', 'Si Windows affiche ce message, et si ton fichier vient bien du site.', function (t) {
    apparait(t / .8, 28, function () {
      carte(290, 96, 700, 400); ecrit('Windows a protégé votre ordinateur', 338, 166, 33, TX, 650);
      ecrit('ONYX n’est pas signé par un certificat payant :', 338, 226, 24, DX, 450); ecrit('Windows ne le reconnaît pas encore.', 338, 262, 24, DX, 450); ecrit('Schéma', 942, 130, 18, '#8C8373', 500, 'right');
      var k = sortie((t - 2.6) / .5);
      x.save(); x.globalAlpha *= 1 - k; ecrit('Informations complémentaires', 338, 330, 25, OR2, 600); x.fillStyle = OR2; x.fillRect(338, 337, large('Informations complémentaires', 25, 600), 1.6); x.restore();
      if (k > 0) { x.save(); x.globalAlpha *= k; ecrit('Application : ONYX-Installation.exe', 338, 330, 24, TX, 500); bouton('Exécuter quand même', 338, 398, 286, 62, true); x.restore(); }
      bouton('Ne pas exécuter', 684, 398, 256, 62, false);
    });
    var p = suit([[.5, 1060, 560], [2.1, 500, 330], [3, 500, 330], [4.5, 500, 434]], t); if (t > .4) pointeur(p[0], p[1], [2.35, 4.75], t);
  });
  ajoute(4.4, 'Accepte les droits administrateur', 'Sans eux, ONYX ne peut pas modifier tous les réglages de Windows.', function (t) {
    apparait(t / .8, 28, function () {
      carte(330, 120, 620, 340); ecrit('Autoriser cette application ?', 378, 194, 33, TX, 650); ecrit('Schéma', 902, 154, 18, '#8C8373', 500, 'right');
      logo(378, 232, 72); ecrit('ONYX', 472, 278, 30, TX, 620); bouton('Oui', 378, 356, 250, 62, true); bouton('Non', 652, 356, 250, 62, false);
    });
    var p = suit([[.5, 1040, 560], [2, 500, 392]], t); if (t > .4) pointeur(p[0], p[1], [2.3], t);
  });
  ajoute(6, 'Clique sur « Optimiser mon PC »', 'ONYX choisit ce qui convient à ton matériel.', fenetre('simple', [[0, 640, 420, .8], [1, 640, 420, .8], [3, 850, 330, 1.32]], [[1.2, 700, 620], [3.2, 1129, 188]], [3.7]));
  ajoute(6, 'Chaque réglage est relu après écriture', 'S’il n’a pas pris, ONYX le dit.', function (t) {
    var l = [['L’état d’avant est noté', 'pour pouvoir revenir en arrière'], ['Le réglage est écrit', 'un seul à la fois'], ['Windows est relu', 'seul ce qui est en place compte']];
    l.forEach(function (e, i) { apparait((t - .15 - i * .75) / .8, 28, function () { carte(320, 74 + i * 146, 640, 124); ecrit(e[0], 362, 128 + i * 146, 32, TX, 650); ecrit(e[1], 362, 166 + i * 146, 23, DX, 450); coche(900, 136 + i * 146, (t - .75 - i * .75) / .5); }); });
  });
  ajoute(5.4, '« Voir le détail » explique tout, réglage par réglage', 'Avec les mots techniques traduits.', fenetre('detail', [[0, 640, 420, .8], [.8, 640, 420, .8], [3, 480, 330, 1.22]], [[.8, 900, 600], [2.8, 430, 208]], []));
  ajoute(5.4, 'Tu connais ? Passe en vue Expert', 'Tout le catalogue, avec la clé modifiée et la contrepartie.', fenetre('expert', [[0, 640, 420, .8], [1.6, 640, 420, .8], [3.8, 480, 400, 1.22]], [[.3, 900, 500], [1.5, 951, 74], [2.4, 951, 74], [4, 420, 480]], [1.8]));
  ajoute(5.4, 'Le bilan de santé cherche ce qui cloche', 'Il montre, il ne corrige rien tout seul.', fenetre('sante', [[0, 640, 455, .74], [.8, 640, 455, .74], [3, 520, 330, 1.2]], [[.8, 1000, 700], [2.8, 292, 352]], [3.2]));
  ajoute(5.4, 'Un doute ? « Tout rétablir » défait ce qu’ONYX a posé', 'Gratuit, et jamais bloqué.', fenetre('simple', [[0, 640, 420, .8], [.8, 640, 420, .8], [3, 860, 610, 1.3]], [[.8, 700, 400], [2.8, 1192, 800]], [3.3]), true);
  ajoute(3.6, '', '', function (t) {
    apparait(t / .9, 26, function () { logo(W / 2 - 50, 176, 100); });
    apparait((t - .16) / .9, 26, function () { ecrit('À toi de jouer.', W / 2, 380, 66, TX, 700, 'center'); });
    apparait((t - .32) / .9, 26, function () { ecrit('Windows 10 et 11 · gratuit · sans compte', W / 2, 438, 30, OR2, 500, 'center'); });
  });
  window.TUTO = {
    duree: total,
    charge: function (toile, sources) { x = toile.getContext('2d', { alpha: false }); x.imageSmoothingQuality = 'high'; return Promise.all(Object.keys(sources).map(function (n) { return new Promise(function (o, k) { var i = new Image(); i.onload = function () { im[n] = i; o(); }; i.onerror = k; i.src = sources[n]; }); })); },
    image: function (t) {
      fond(); scenes.forEach(function (s) {
        var u = t - s.deb; if (u < 0 || u >= s.d) return; var entre = s.deb ? sortie(u / .45) : 1, sort = s.deb + s.d < total ? doux((u - s.d + .22) / .22) : 0;
        x.save(); x.globalAlpha = entre * (1 - sort); s.dessine(u); legende(s, u, s.d); x.restore();
      });
      var k = t / total; x.fillStyle = 'rgba(227,183,92,.16)'; x.fillRect(0, H - 4, W, 4); x.fillStyle = OR; x.fillRect(0, H - 4, W * k, 4);
    }
  };
})();
