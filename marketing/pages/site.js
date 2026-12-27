/* Outils des pages ONYX. Tout reste dans ce navigateur : aucune requête, aucun suivi. */
(function () {
  'use strict';
  var d = document, page = d.body.dataset.page;
  function tous(s, r) { return [].slice.call((r || d).querySelectorAll(s)); }
  function un(s) { return d.querySelector(s); }

  // ---- mémoire : écrite seulement quand le visiteur coche ou choisit quelque chose
  var CLE = 'onyx';
  function lit() { try { return JSON.parse(localStorage.getItem(CLE)) || {}; } catch (e) { return {}; } }
  function garde(nom, v) { var m = lit(); if (v === null) delete m[nom]; else m[nom] = v; try { localStorage.setItem(CLE, JSON.stringify(m)); } catch (e) { /* navigation privée : l'outil marche, sans mémoire */ } }
  function ensemble(nom) { var v = lit()[nom]; return Array.isArray(v) ? v : []; }
  function bascule(nom, id, oui) { var l = ensemble(nom).filter(function (x) { return x !== id; }); if (oui) l.push(id); garde(nom, l.length ? l : null); return l; }

  function copie(b, texte) {
    var avant = b.textContent;
    function dit(t) { b.textContent = t; setTimeout(function () { b.textContent = avant; }, 1800); }
    if (!navigator.clipboard) { dit('Copie impossible ici'); return; }
    navigator.clipboard.writeText(texte).then(function () { dit('Copié'); }, function () { dit('Copie impossible ici'); });
  }

  // ---- barre, entrées, menu
  var barre = un('.barre');
  function pose() { barre.classList.toggle('posee', scrollY > 8); }
  addEventListener('scroll', pose, { passive: true }); pose();
  var vus = tous('[data-vue]');
  if (!('IntersectionObserver' in window)) vus.forEach(function (e) { e.classList.add('vu'); });
  else {
    var io = new IntersectionObserver(function (l) { l.forEach(function (x) { if (x.isIntersecting) { x.target.classList.add('vu'); io.unobserve(x.target); } }); }, { rootMargin: '0px 0px -8% 0px' });
    vus.forEach(function (e) { io.observe(e); });
  }
  var menu = un('.menu');
  if (menu) d.addEventListener('click', function (e) { if (menu.open && !menu.contains(e.target)) menu.open = false; });
  d.addEventListener('keydown', function (e) { if (e.key === 'Escape' && menu && menu.open) { menu.open = false; menu.firstElementChild.focus(); } });

  // ---- point « nouveau » : seulement pour qui a demandé à être prévenu sur ce navigateur
  var suivi = lit().suivi, version = d.body.dataset.version;
  if (suivi && suivi !== version && page !== 'nouveautes') tous('[data-suivi]').forEach(function (a) { a.setAttribute('data-nouveau', ''); a.setAttribute('aria-label', 'Nouveautés, une nouvelle version'); });

  // ---- sommaire : partie en cours
  var liens = tous('.sommaire a');
  if (liens.length && 'IntersectionObserver' in window) {
    var so = new IntersectionObserver(function (l) {
      l.forEach(function (x) { if (x.isIntersecting) liens.forEach(function (a) { if (a.hash === '#' + x.target.id) a.setAttribute('aria-current', 'true'); else a.removeAttribute('aria-current'); }); });
    }, { rootMargin: '-15% 0px -70% 0px' });
    tous('.corps h2[id]').forEach(function (h) { so.observe(h); });
  }

  // ---- étapes à cocher (guide)
  var etapes = tous('.etapes:not(.simples) > li');
  if (etapes.length) {
    var compte = un('#compte'), jauge = un('.avance');
    var peint = function () {
      var faits = ensemble('guide'), n = 0;
      etapes.forEach(function (li) { var oui = faits.indexOf(li.id) >= 0; li.classList.toggle('fait', oui); li.querySelector('input').checked = oui; if (oui) n++; });
      compte.textContent = n + ' sur ' + etapes.length;
      jauge.style.setProperty('--part', n / etapes.length);
      var suivante = etapes.filter(function (li) { return faits.indexOf(li.id) < 0; })[0], r = un('#reprendre');
      r.hidden = !suivante; if (suivante) { r.href = '#' + suivante.id; r.textContent = n ? 'Reprendre à l\'étape ' + (etapes.indexOf(suivante) + 1) : 'Commencer'; }
      un('#effacer').hidden = !n;
    };
    etapes.forEach(function (li) { li.querySelector('input').addEventListener('change', function () { bascule('guide', li.id, this.checked); peint(); }); });
    un('#effacer').addEventListener('click', function () { garde('guide', null); peint(); });
    un('#suivi-guide').hidden = false; peint();
  }

  // ---- catalogue des outils
  var catalogue = un('#catalogue');
  if (catalogue) {
    var quoi = un('#quoi'), sortes = tous('[data-trie]'), sorte = 'tous';
    var simple = function (s) { return s.toLowerCase().normalize('NFD').replace(/[\u0300-\u036f]/g, ''); };
    var cartes = tous('.outils li', catalogue);
    cartes.forEach(function (l) { l.texte = simple(l.textContent + ' ' + l.dataset.mots); });
    var range = function () {
      var mots = simple(quoi.value).split(/\s+/).filter(Boolean), n = 0;
      tous('.famille', catalogue).forEach(function (f) {
        var reste = 0, bonne = sorte === 'tous' || f.dataset.famille === sorte;
        tous('li', f).forEach(function (l) { var oui = bonne && mots.every(function (m) { return l.texte.indexOf(m) >= 0; }); l.hidden = !oui; if (oui) reste++; });
        f.hidden = !reste; n += reste;
      });
      var dit = un('#trouves'); dit.hidden = n === cartes.length;
      dit.textContent = n ? n + (n > 1 ? ' outils' : ' outil') : 'Aucun outil ne correspond. Essaie un seul mot, par exemple « ping » ou « place ».';
    };
    quoi.addEventListener('input', range);
    sortes.forEach(function (b) { b.addEventListener('click', function () { sorte = b.dataset.trie; sortes.forEach(function (x) { x.setAttribute('aria-pressed', x === b); }); range(); }); });
    un('#tri').hidden = false;
  }

  // ---- préréglages de jeux : un mode choisi vaut pour les trois jeux
  var tables = tous('.modes');
  if (tables.length) {
    var mode = function (i) {
      tables.forEach(function (t) { t.dataset.actif = i; });
      tous('[data-mode]').forEach(function (b) { b.setAttribute('aria-pressed', b.dataset.mode === i); });
    };
    tous('[data-modes]').forEach(function (z) { z.hidden = false; });
    tous('[data-mode]').forEach(function (b) { b.addEventListener('click', function () { mode(b.dataset.mode); var v = b.parentNode.nextElementSibling; v.open = true; }); });
    mode('0');
  }

  // ---- vérificateur de réglages
  var liste = un('#liste');
  if (liste) {
    var lignes = tous('.ligne', liste), champ = un('#cherche'), puces = tous('[data-filtre]'), filtre = 'tous';
    var plat = function (s) { return s.toLowerCase().normalize('NFD').replace(/[\u0300-\u036f]/g, ''); };
    lignes.forEach(function (l) { l.texte = plat(l.textContent + ' ' + l.id); });
    var trie = function () {
      var mots = plat(champ.value).split(/\s+/).filter(Boolean), n = 0, miens = ensemble('reglages');
      lignes.forEach(function (l) {
        var oui = (filtre === 'tous' || (filtre === 'miens' ? miens.indexOf(l.id) >= 0 : l.dataset.verdict === filtre)) && mots.every(function (m) { return l.texte.indexOf(m) >= 0; });
        l.hidden = !oui; if (oui) n++;
      });
      un('#resultat').textContent = n ? n + (n > 1 ? ' réglages' : ' réglage') : 'Aucun réglage ne correspond. Essaie un seul mot, ou le nom de la clé de registre.';
    };
    var noms = function (v) { return lignes.filter(function (l) { return ensemble('reglages').indexOf(l.id) >= 0 && (!v || l.dataset.verdict === v); }).map(function (l) { return l.querySelector('.nom').textContent; }); };
    var bilan = function () {
      var miens = ensemble('reglages'), b = un('#bilan');
      lignes.forEach(function (l) { l.querySelector('input').checked = miens.indexOf(l.id) >= 0; });
      b.hidden = !miens.length; un('[data-filtre=miens]').hidden = !miens.length;
      if (!miens.length) { if (filtre === 'miens') choisit('tous'); return; }
      var nuire = noms('nuire'), sans = noms('sans'), t = [];
      t.push(miens.length + (miens.length > 1 ? ' réglages activés chez toi.' : ' réglage activé chez toi.'));
      if (nuire.length) t.push(nuire.length + (nuire.length > 1 ? ' peuvent nuire : remets-les comme avant en premier.' : ' peut nuire : remets-le comme avant en premier.'));
      if (sans.length) t.push(sans.length + ' sans effet montré : tu peux ' + (sans.length > 1 ? 'les' : 'le') + ' retirer sans rien perdre.');
      if (!nuire.length && !sans.length) t.push('Rien à retirer d\'office : vérifie seulement que chacun correspond à ton PC.');
      un('#bilan-texte').textContent = t.join(' ');
    };
    var choisit = function (f) { filtre = f; puces.forEach(function (p) { p.setAttribute('aria-pressed', p.dataset.filtre === f); }); trie(); };
    puces.forEach(function (p) { p.addEventListener('click', function () { choisit(p.dataset.filtre); }); });
    champ.addEventListener('input', trie);
    liste.addEventListener('change', function (e) { if (e.target.type === 'checkbox') { bascule('reglages', e.target.value, e.target.checked); bilan(); if (filtre === 'miens') trie(); } });
    un('#copier').addEventListener('click', function () {
      var t = 'Mes réglages Windows, d\'après ' + location.origin + location.pathname + '\n';
      [['nuire', 'Peut nuire'], ['sans', 'Aucun effet montré'], ['selon', 'Dépend du PC'], ['utile', 'Utile']].forEach(function (x) { var l = noms(x[0]); if (l.length) t += '\n' + x[1] + '\n- ' + l.join('\n- ') + '\n'; });
      copie(this, t);
    });
    un('#oublier').addEventListener('click', function () { garde('reglages', null); bilan(); });
    var ouvre = function () { var l = location.hash && d.getElementById(location.hash.slice(1)); if (l && l.classList.contains('ligne')) { if (l.hidden) { champ.value = ''; choisit('tous'); } l.querySelector('details').open = true; l.scrollIntoView(); } };
    addEventListener('hashchange', ouvre);
    un('#outils').hidden = false; bilan(); trie(); ouvre();
  }

  // ---- diagnostic : les réponses classent les pistes, elles ne prouvent rien
  var questions = un('#questions-saccades');
  if (questions) {
    var ol = un('.pistes'), pistes = tous('li', ol), origine = pistes.slice();
    var reponses = lit().saccades || {};
    var classe = function (anime) {
      var choix = Object.keys(reponses).map(function (k) { return reponses[k]; });
      var note = function (li) { return (li.dataset.si || '').split(' ').reduce(function (s, x) { var p = x.split(':'); return s + (choix.indexOf(p[0]) >= 0 ? +p[1] : 0); }, 0); };
      var ordre = origine.slice().sort(function (a, b) { return note(b) - note(a) || origine.indexOf(a) - origine.indexOf(b); });
      var pose = function () {
        ordre.forEach(function (li, i) { var tete = i < 3 && note(li) > 0; li.classList.toggle('tete3', tete); if (tete) li.querySelector('.rangpiste').textContent = 'Piste n° ' + (i + 1) + ' pour toi'; ol.appendChild(li); });
        var n = ordre.filter(function (li, i) { return i < 3 && note(li) > 0; }).length;
        un('#conclusion').textContent = !choix.length ? 'Réponds aux questions : les causes se classent toutes seules, de la plus probable à la moins probable.'
          : n ? 'Commence par « ' + ordre[0].querySelector('h3').textContent + ' ». Une seule modification à la fois, puis rejoue la même scène.' : 'Précise le symptôme pour classer les causes.';
      };
      if (anime && d.startViewTransition && !matchMedia('(prefers-reduced-motion: reduce)').matches) d.startViewTransition(pose); else pose();
      tous('[data-reponse]', questions).forEach(function (b) { b.setAttribute('aria-pressed', reponses[b.dataset.question] === b.dataset.reponse); });
      un('#recommencer').hidden = !choix.length;
    };
    questions.addEventListener('click', function (e) {
      var b = e.target.closest('[data-reponse]'); if (!b) return;
      if (reponses[b.dataset.question] === b.dataset.reponse) delete reponses[b.dataset.question]; else reponses[b.dataset.question] = b.dataset.reponse;
      garde('saccades', Object.keys(reponses).length ? reponses : null); classe(true);
    });
    un('#recommencer').addEventListener('click', function () { reponses = {}; garde('saccades', null); garde('pistes', null); essais(); classe(true); });
    var essais = function () { var l = ensemble('pistes'); pistes.forEach(function (li) { var oui = l.indexOf(li.id) >= 0; li.classList.toggle('essaye', oui); li.querySelector('input').checked = oui; }); };
    ol.addEventListener('change', function (e) { bascule('pistes', e.target.closest('li').id, e.target.checked); essais(); un('#recommencer').hidden = false; });
    un('#voir-pistes').addEventListener('click', function () { un('#pistes').scrollIntoView(); });
    questions.hidden = false; essais(); classe(false);
  }

  // ---- plafond d'images : au moins 3 sous la fréquence de l'écran (Blur Busters)
  var hz = un('#hz');
  if (hz) {
    var calcule = function () {
      var v = Math.round(+hz.value), ok = v >= 30 && v <= 1000;
      un('#plafond').textContent = ok ? (v - 3) + ' images par seconde' : 'Entre 30 et 1000 Hz';
      un('#duree').textContent = ok ? 'À ' + v + ' Hz, ton écran affiche une image toutes les ' + (1000 / v).toFixed(1).replace('.', ',') + ' ms.' : '';
    };
    hz.value = lit().hz || 144;
    hz.addEventListener('input', function () { calcule(); var v = Math.round(+hz.value); if (v >= 30 && v <= 1000) garde('hz', v); });
    tous('[data-hz]').forEach(function (b) { b.addEventListener('click', function () { hz.value = b.dataset.hz; hz.dispatchEvent(new Event('input')); }); });
    un('#calcul').hidden = false; calcule();
  }

  function virgule(x, n) { return String(+x.toFixed(n)).replace('.', ','); }

  // ---- fréquence de l'écran : écart entre deux images affichées
  var ecran = un('#mesure-ecran');
  if (ecran) {
    var attendu = un('#ecran-attendu'), mesure = 0;
    var juge = function () {
      if (!mesure) return;
      var a = Math.round(+attendu.value), dit;
      if (!(a >= 30 && a <= 1000)) dit = 'Compare ce chiffre à celui annoncé par le fabricant.';
      else if (mesure < a * .93) dit = 'Plus bas que les ' + a + ' Hz annoncés. Vérifie la fréquence choisie dans Windows, juste en dessous.';
      else dit = 'Ton écran tourne bien à la fréquence annoncée. Rien à changer.';
      un('#ecran-verdict').textContent = dit;
    };
    attendu.addEventListener('input', juge);
    un('#ecran-lance').addEventListener('click', function () {
      var b = this, t = []; b.disabled = true; un('#ecran-verdict').textContent = 'Mesure en cours, ne change pas d\'onglet.';
      requestAnimationFrame(function image(x) {
        t.push(x);
        if (x - t[0] < 3000) return requestAnimationFrame(image);
        var e = t.slice(1).map(function (v, i) { return v - t[i]; }), milieu = e.slice().sort(function (p, q) { return p - q; })[e.length >> 1];
        // Une image sautée compte double : on écarte les écarts trop loin du plus courant.
        var bons = e.filter(function (v) { return v > milieu * .5 && v < milieu * 1.5; });
        b.disabled = false; b.textContent = 'Mesurer encore';
        if (bons.length < 30) { mesure = 0; un('#ecran-verdict').textContent = 'Mesure impossible : garde cette page visible, puis relance.'; return; }
        mesure = 1000 * bons.length / bons.reduce(function (p, q) { return p + q; }, 0);
        un('#ecran-resultat').textContent = Math.round(mesure) + ' Hz';
        juge(); if (!un('#ecran-verdict').textContent.indexOf('Mesure')) un('#ecran-verdict').textContent = '';
      });
    });
    ecran.hidden = false;

    var voies = un('#voies'), pastilles = tous('.voie i', voies), fin = 0;
    un('#voies-lance').addEventListener('click', function () {
      var b = this, debut = 0; b.disabled = true;
      requestAnimationFrame(function avance(x) {
        if (!debut) { debut = x; fin = x + 10000; }
        pastilles.forEach(function (p) {
          var ips = +p.dataset.ips, t = x - debut; if (ips) t = Math.floor(t * ips / 1000) * 1000 / ips;
          var large = p.parentNode.clientWidth - 40, tour = t * .42 % (2 * large);
          p.style.transform = 'translateX(' + (tour > large ? 2 * large - tour : tour) + 'px)';
        });
        if (x < fin) requestAnimationFrame(avance); else { b.disabled = false; b.textContent = 'Relancer la comparaison'; }
      });
    });
    voies.hidden = false;
  }

  // ---- fréquence de la souris : positions reçues par demi-seconde de mouvement continu
  var souris = un('#mesure-souris');
  if (souris) {
    var zone = un('#zone-souris'), temps = [], mieux = 0;
    var note = function (e) {
      if (e.pointerType && e.pointerType !== 'mouse') { un('#souris-verdict').textContent = 'Il faut une souris pour ce test.'; return; }
      var l = e.getCoalescedEvents ? e.getCoalescedEvents() : []; if (!l.length) l = [e];
      l.forEach(function (p) { var der = temps[temps.length - 1]; if (der && p.timeStamp - der > 60) temps = []; if (!temps.length || p.timeStamp > temps[temps.length - 1]) temps.push(p.timeStamp); });
      var dernier = temps[temps.length - 1]; while (dernier - temps[0] > 500) temps.shift();
      var duree = dernier - temps[0]; if (duree < 400) return;
      var hz = 1000 * (temps.length - 1) / duree; if (hz <= mieux) return;
      mieux = hz;
      var palier = [125, 250, 500, 1000, 2000, 4000, 8000].reduce(function (a, b) { return Math.abs(b - mieux) < Math.abs(a - mieux) ? b : a; });
      un('#souris-resultat').textContent = Math.round(mieux) + ' Hz';
      un('#souris-detail').textContent = 'Palier le plus proche : ' + palier + ' Hz, soit une position toutes les ' + virgule(1000 / palier, 3) + ' ms.';
      un('#souris-verdict').textContent = palier < 500 ? 'C\'est bas. Bouge plus vite pour confirmer, puis cherche 1000 Hz dans le logiciel de la souris.'
        : palier < 1000 ? 'Correct. Si ta souris propose 1000 Hz, prends-les.'
        : palier === 1000 ? 'C\'est le bon palier. Rien à changer.' : 'Très rapide. Si le jeu saccade quand tu bouges, redescends à 1000 Hz.';
    };
    zone.addEventListener('onpointerrawupdate' in window ? 'pointerrawupdate' : 'pointermove', note);
    un('#souris-efface').addEventListener('click', function () { temps = []; mieux = 0; un('#souris-resultat').textContent = '– Hz'; un('#souris-detail').textContent = ''; un('#souris-verdict').textContent = 'Fais des cercles rapides ici, pendant cinq secondes.'; });
    souris.hidden = false;
  }

  // ---- convertisseur : même distance de souris pour un tour complet
  var conv = un('#conversion');
  if (conv) {
    var de = un('#de'), vers = un('#vers'), sens = un('#sens'), dpi = un('#dpi'), dpi2 = un('#dpi2');
    vers.innerHTML = de.innerHTML;
    var choix = function (s) { return s.options[s.selectedIndex]; };
    var place = function (s, nom) { [].forEach.call(s.options, function (o, i) { if (o.text === nom) s.selectedIndex = i; }); };
    var resultat = function () { var v = +sens.value * +de.value * +dpi.value / (+vers.value * +dpi2.value); return isFinite(v) && v > 0 ? v : 0; };
    var convertit = function () {
      var v = resultat();
      un('#unite-de').textContent = '';
      sens.setAttribute('aria-label', 'Ma sensibilité' + (choix(de).dataset.unite ? ', en %' : ''));
      un('#sens-titre').textContent = 'Sensibilité à régler dans ' + choix(vers).text;
      un('#sens-resultat').textContent = v ? virgule(v, 3) + (choix(vers).dataset.unite ? ' %' : '') : '–';
      un('#sens-cm').textContent = v ? 'Un tour complet demande ' + virgule(360 / (+de.value * +sens.value) / +dpi.value * 2.54, 1) + ' cm de souris, dans les deux jeux.' : 'Entre une sensibilité et un DPI supérieurs à zéro.';
    };
    var note2 = function () { convertit(); if (resultat()) garde('sens', { de: choix(de).text, vers: choix(vers).text, s: sens.value, d: dpi.value, d2: dpi2.value }); };
    var m2 = lit().sens || {};
    place(de, m2.de || 'Counter-Strike 2'); place(vers, m2.vers || 'VALORANT'); sens.value = m2.s || 2.5; dpi.value = m2.d || 800; dpi2.value = m2.d2 || 800;
    de.addEventListener('change', function () { sens.value = choix(de).dataset.pas; note2(); });
    dpi.addEventListener('input', function () { dpi2.value = dpi.value; note2(); });
    [vers, sens, dpi2].forEach(function (c) { c.addEventListener('input', note2); });
    un('#sens-inverse').addEventListener('click', function () {
      var v = resultat(), a = choix(de).text, b = choix(vers).text, x = dpi.value; if (!v) return;
      place(de, b); place(vers, a); sens.value = +v.toFixed(4); dpi.value = dpi2.value; dpi2.value = x; note2();
    });
    un('#sens-copie').addEventListener('click', function () { copie(this, un('#sens-resultat').textContent); });
    conv.hidden = false; convertit();
  }

  // ---- processeur ou carte : mêmes seuils que l'application (src/Bottleneck.cs)
  var limite = un('#limite');
  if (limite) {
    var carte = un('#pc-carte'), proc = un('#pc-processeur'), seuil = limite.dataset;
    var dit = {
      carte: ['Ta carte graphique limite, et c\'est normal', 'Elle travaille à fond : rien ne se perd.', 'baisse les ombres et les réflexions, ou active DLSS ou FSR. Un nouveau processeur n\'apporterait presque rien.'],
      processeur: ['Ton processeur bride la carte graphique', 'Il est chargé pendant que la carte attend.', 'ferme les programmes en fond, vérifie XMP ou EXPO, puis baisse la distance d\'affichage et la foule.'],
      autre: ['Autre chose limite', 'Les deux ont de la marge, en moyenne.', 'cherche d\'abord une limite d\'images ou la V-Sync. Sinon, un seul cœur est peut-être saturé : fais le test de la définition, plus bas.'],
      rien: ['Rien de net : ton PC est équilibré', 'Aucun des deux ne bride franchement l\'autre.', 'règle les options du jeu. C\'est ce qui changera le plus de choses.']
    };
    var tranche = function () {
      var g = +carte.value, c = +proc.value, ok = carte.value !== '' && proc.value !== '' && g >= 0 && g <= 100 && c >= 0 && c <= 100;
      un('#pc-reponse').hidden = !ok; if (!ok) return;
      var r = dit[g >= +seuil.carte ? 'carte' : g >= +seuil.basse ? 'rien' : c >= +seuil.processeur ? 'processeur' : 'autre'];
      un('#pc-titre').textContent = r[0]; un('#pc-pourquoi').textContent = r[1]; un('#pc-quoi').textContent = r[2];
    };
    [carte, proc].forEach(function (x) { x.addEventListener('input', tranche); });
    limite.hidden = false; tranche();
  }

  // ---- « Voir l'installation en vidéo » : le lien descend jusqu'au lecteur et le lance
  tous('[data-film]').forEach(function (a) {
    a.addEventListener('click', function () { var v = un(a.hash + ' video'), p = v && v.play(); if (p) p.catch(function () { /* lecture refusée : le bouton du lecteur reste là */ }); });
  });

  // ---- nouveautés : prévenir à la prochaine visite, à la demande
  var suivre = un('#suivre');
  if (suivre) {
    var etat = function () { var s = lit().suivi; suivre.textContent = s ? 'Ne plus me le signaler' : 'Me le signaler à ma prochaine visite'; un('#suivi-etat').textContent = s ? 'C\'est noté : un point doré apparaîtra sur « Nouveautés » quand une version sortira.' : ''; };
    if (suivi) garde('suivi', version);
    suivre.addEventListener('click', function () { garde('suivi', lit().suivi ? null : version); etat(); });
    suivre.hidden = false; etat();
  }

  // ---- démonstrations : trois étapes, au clic ou toutes seules quand elles sont à l'écran
  var calme = matchMedia('(prefers-reduced-motion: reduce)');
  tous('[data-demo]').forEach(function (z) {
    var legende = z.querySelector('figcaption'), marche = !calme.matches, visible = false, minuteur, pas = marche ? 1 : 3;
    var boutons = tous('.demo-pas > li', z).map(function (li, i) {
      var b = d.createElement('button'); b.type = 'button';
      while (li.firstChild) b.appendChild(li.firstChild);
      b.addEventListener('click', function () { marche = false; va(i + 1); });
      li.appendChild(b); return b;
    });
    var pause = d.createElement('button'); pause.type = 'button'; pause.className = 'lien';
    pause.addEventListener('click', function () { marche = !marche; va(marche ? pas % 3 + 1 : pas); });
    legende.appendChild(pause);
    function va(n) {
      pas = n; z.setAttribute('data-pas', n);
      boutons.forEach(function (b, i) { b.setAttribute('aria-pressed', i + 1 === n); });
      pause.textContent = marche ? 'Mettre en pause' : 'Lire la démonstration';
      suite();
    }
    function suite() {
      clearTimeout(minuteur); z.classList.remove('joue');
      if (!marche || !visible || d.hidden) return;
      void z.offsetWidth; z.classList.add('joue');           // relance la barre d'avance
      minuteur = setTimeout(function () { va(pas % 3 + 1); }, 4200);
    }
    if ('IntersectionObserver' in window) new IntersectionObserver(function (l) { visible = l[l.length - 1].isIntersecting; suite(); }, { threshold: .35 }).observe(z);
    else marche = false;
    d.addEventListener('visibilitychange', suite);
    va(pas);
  });

  function choisit(liste, b) { liste.forEach(function (x) { x.setAttribute('aria-pressed', x === b); }); }

  // ---- viseur : même dessin que l'application (src/Crosshair.cs)
  var createur = un('#createur');
  if (createur) {
    var DEPART = { forme: 1, taille: 14, epaisseur: 2, ecart: 5, point: 3, opacite: 100, couleur: '#58c592', lisere: true };
    var viseur = {}, garde0 = lit().viseur || {}, NOMS = ['taille', 'epaisseur', 'ecart', 'point', 'opacite'], formes = tous('[data-forme]', createur), fonds = tous('[data-fond]', createur);
    Object.keys(DEPART).forEach(function (k) { viseur[k] = typeof garde0[k] === typeof DEPART[k] ? garde0[k] : DEPART[k]; });
    if (!/^#[0-9a-f]{6}$/i.test(viseur.couleur)) viseur.couleur = DEPART.couleur;
    var traits = function (e, couleur) {
      var v = viseur, a = v.ecart, b = v.ecart + v.taille, s = '';
      if (v.forme < 2) s += '<path d="M0 ' + -b + 'V' + -a + 'M0 ' + a + 'V' + b + 'M' + -b + ' 0H' + -a + 'M' + a + ' 0H' + b + '"/>';
      if (v.forme > 2) s += '<circle r="' + Math.max(2, b) + '"/>';
      if ((v.forme === 1 || v.forme === 2 || v.forme === 4) && v.point) s += '<circle r="' + (v.point + e - v.epaisseur) / 2 + '" stroke="none" fill="' + couleur + '"/>';
      return '<g fill="none" stroke="' + couleur + '" stroke-width="' + e + '">' + s + '</g>';
    };
    var peintViseur = function () {
      un('#v-mire').innerHTML = '<g opacity="' + viseur.opacite / 100 + '">' + (viseur.lisere ? traits(viseur.epaisseur + 2, 'rgba(0,0,0,.7)') : '') + traits(viseur.epaisseur, viseur.couleur) + '</g>';
      NOMS.forEach(function (n) { un('#v-' + n).value = viseur[n]; un('output[for=v-' + n + ']').textContent = viseur[n] + (n === 'opacite' ? ' %' : ' px'); });
      un('#v-couleur').value = viseur.couleur; un('#v-lisere').checked = viseur.lisere;
      choisit(formes, formes[viseur.forme]);
    };
    var change = function (n, v) { viseur[n] = v; garde('viseur', viseur); peintViseur(); };
    NOMS.forEach(function (n) {
      var c = un('#v-' + n); viseur[n] = Math.min(+c.max, Math.max(+c.min, Math.round(viseur[n]) || 0));
      c.addEventListener('input', function () { change(n, +c.value); });
    });
    viseur.forme = formes[viseur.forme] ? viseur.forme : 1;
    formes.forEach(function (b, i) { b.addEventListener('click', function () { change('forme', i); }); });
    un('#v-couleur').addEventListener('input', function () { change('couleur', this.value); });
    un('#v-lisere').addEventListener('change', function () { change('lisere', this.checked); });
    fonds.forEach(function (b) { b.addEventListener('click', function () { choisit(fonds, b); un('#v-ecran').style.background = b.dataset.fond; un('#v-ecran .paysage').style.visibility = b.dataset.fond ? 'hidden' : ''; }); });
    un('#v-defaut').addEventListener('click', function () { Object.keys(DEPART).forEach(function (k) { viseur[k] = DEPART[k]; }); garde('viseur', null); peintViseur(); });
    un('#v-copie').addEventListener('click', function () {
      copie(this, 'Viseur ONYX : ' + formes[viseur.forme].textContent + ', taille ' + viseur.taille + ', épaisseur ' + viseur.epaisseur + ', écart ' + viseur.ecart + ', point ' + viseur.point
        + ', opacité ' + viseur.opacite + ' %, couleur ' + viseur.couleur.toUpperCase() + ', liseré noir ' + (viseur.lisere ? 'oui' : 'non'));
    });
    peintViseur(); createur.hidden = false;
  }

  // ---- filtre : même courbe que l'application (src/ColorFilter.cs)
  var filtre = un('#filtre');
  if (filtre) {
    //            contraste, gamma R V B,     gain R V B
    var RENDUS = [[1, 1, 1, 1, 1, 1, 1], [1.16, .92, .92, .92, 1.04, 1.02, 1], [1.28, .88, .88, .90, 1.06, 1.02, .98], [1.06, .95, .98, 1.06, 1.06, 1, .92],
                  [1.06, 1.06, .99, .94, .94, 1, 1.07], [1.02, 1.02, 1, 1.14, 1.02, .99, .80], [1.34, 1, 1, 1, 1, 1, 1]];
    var choix = 2, origine = false, fb = tous('[data-filtre-ecran]', filtre), force = un('#f-force'), vivid = un('#f-vivid'), avantB = un('#f-avant');
    var courbes = ['feFuncR', 'feFuncG', 'feFuncB'].map(function (n) { return filtre.querySelector(n); });
    var borne01 = function (x) { return x < 0 ? 0 : x > 1 ? 1 : x; };
    var peintFiltre = function () {
      var r = RENDUS[choix], t = force.value / 100, c = r[0] * (vivid.checked && choix ? 1.12 : 1);
      courbes.forEach(function (f, i) {
        var l = [];
        for (var k = 0; k <= 64; k++) { var x = k / 64, y = borne01(Math.pow(borne01((x - .5) * c + .5), 1 / r[1 + i]) * r[4 + i]); l.push((x * (1 - t) + y * t).toFixed(4)); }
        f.setAttribute('tableValues', l.join(' '));
      });
      un('#f-ecran .paysage').style.filter = origine ? 'none' : 'url(#rampe)';
      un('output[for=f-force]').textContent = force.value + ' %';
      avantB.setAttribute('aria-pressed', origine); avantB.textContent = origine ? 'Remettre le filtre' : "Voir l'image d'origine";
      choisit(fb, fb[choix]);
    };
    fb.forEach(function (b, i) { b.addEventListener('click', function () { choix = i; origine = false; peintFiltre(); }); });
    force.addEventListener('input', peintFiltre); vivid.addEventListener('change', peintFiltre);
    avantB.addEventListener('click', function () { origine = !origine; peintFiltre(); });
    peintFiltre(); filtre.hidden = false;
  }

  // ---- entraînement à la visée : la caméra tourne, comme en jeu ; sans verrouillage, on pointe directement
  var visee = un('#visee');
  if (visee) {
    var toile = un('#visee-toile'), ctx = toile.getContext('2d'), RAD = Math.PI / 180, CHAMP = 103;
    var MODES = {
      cibles: { n: 30, r: 1.5, vus: 1, x: 24, y: 11, u: 's', sens: -1, dit: '30 cibles, une à la fois. Résultat : temps moyen par cible, 0,3 s de plus par tir raté.' },
      trio: { t: 30, r: 1.7, vus: 3, x: 20, y: 10, u: 'touchées', sens: 1, dit: 'Trois cibles à l\'écran, 30 secondes. Résultat : cibles touchées, moins les tirs ratés.' },
      petites: { n: 20, r: .75, vus: 1, x: 14, y: 8, u: 's', sens: -1, dit: '20 petites cibles. Arrête le geste avant de tirer.' },
      allers: { n: 24, r: 1.6, vus: 1, x: 30, y: 7, u: 's', sens: -1, dit: '24 cibles, une à gauche puis une à droite.' },
      suivi: { t: 20, r: 2.4, vus: 1, x: 22, y: 7, u: '%', sens: 1, dit: '20 secondes. Reste sur la cible, sans cliquer.' },
      reaction: { n: 6, r: 0, vus: 0, u: 'ms', sens: -1, dit: '6 essais. Clique ou appuie sur Espace dès que l\'écran devient vert.' }
    };
    var mode = 'cibles', etat = null, mireLibre = null, lacet = 0, tangage = 0, boucle, modes = tous('[data-mode]', visee), jeu = un('#visee-jeu'), sens = un('#visee-sens');
    var lance = un('#visee-lance'), arret = un('#visee-arret'), dessus = un('#visee-dessus'), message = un('#visee-message'), compteur = un('#visee-compteur');
    var verrou = function () { return d.pointerLockElement === toile; };
    var nombre = function (v, u) { return u === 's' ? virgule(v, 2) + ' s' : u === 'ms' ? Math.round(v) + ' ms' : u === '%' ? Math.round(v) + ' %' : Math.round(v) + ' ' + u; };
    var hasard = function (a) { return (Math.random() * 2 - 1) * a; };

    function affiche() {
      var m = MODES[mode], v = (lit().visee || {})[mode];
      un('#visee-regle').textContent = m.dit;
      un('#visee-dernier').textContent = v ? nombre(v.dernier, m.u) : 'Aucune';
      un('#visee-precision').textContent = v && v.precision !== null ? v.precision + ' %' : mode === 'suivi' || mode === 'reaction' ? 'Sans objet' : 'Aucune';
      un('#visee-record').textContent = v ? nombre(v.record, m.u) : 'Aucun';
      un('#visee-efface').hidden = !lit().visee;
      choisit(modes, modes.filter(function (b) { return b.dataset.mode === mode; })[0]);
    }
    // direction (lacet, tangage en degrés) → point de l'écran, avec la caméra actuelle
    function projette(c) {
      var f = toile.width / 2 / Math.tan(CHAMP / 2 * RAD), a = (c.x - lacet) * RAD, b = c.y * RAD, t = tangage * RAD;
      var x = Math.cos(b) * Math.sin(a), y = Math.sin(b), z = Math.cos(b) * Math.cos(a), y2 = y * Math.cos(t) - z * Math.sin(t), z2 = y * Math.sin(t) + z * Math.cos(t);
      return z2 < .05 ? null : { x: toile.width / 2 + f * x / z2, y: toile.height / 2 - f * y2 / z2, f: f / z2 };
    }
    function place(m) {
      var c, essais = 0;
      do {
        c = { x: mode === 'allers' ? (etat.cote = -etat.cote) * (m.x * .55 + Math.random() * m.x * .45) : hasard(m.x), y: hasard(m.y), r: m.r * (toile.getBoundingClientRect().width < 600 ? 2.2 : 1) };   // sur téléphone, une cible à l'échelle serait plus petite que le doigt
      } while (++essais < 40 && mode !== 'allers' && etat.cibles.concat(etat.derniere || []).some(function (o) { return Math.hypot(o.x - c.x, o.y - c.y) < m.r * 4; }));
      return c;
    }
    function dessus1(c) {
      var p = projette(c), v = mireLibre || { x: toile.width / 2, y: toile.height / 2 };
      return !!p && Math.hypot(p.x - v.x, p.y - v.y) <= c.r * RAD * p.f;
    }
    function dessine() {
      var L = toile.width, H = toile.height, g = ctx.createLinearGradient(0, 0, 0, H);
      if (mode === 'reaction' && etat) {
        ctx.fillStyle = etat.vert ? '#58C592' : '#2A2118'; ctx.fillRect(0, 0, L, H);
        ctx.fillStyle = etat.vert ? '#0B0A09' : '#F2ECE1'; ctx.font = '600 ' + Math.round(H / 14) + 'px sans-serif'; ctx.textAlign = 'center';
        ctx.fillText(etat.vert ? 'Maintenant' : etat.tot ? 'Trop tôt, attends le vert' : 'Attends le vert', L / 2, H / 2); return;
      }
      g.addColorStop(0, '#141A24'); g.addColorStop(1, '#0D1016'); ctx.fillStyle = g; ctx.fillRect(0, 0, L, H);
      // repères du décor : sans eux, on ne sent pas la caméra tourner
      ctx.fillStyle = '#2B3444';
      for (var a = -60; a <= 60; a += 12) [-18, 0, 18].forEach(function (b) { var p = projette({ x: a + (b ? 6 : 0), y: b }); if (p) { ctx.beginPath(); ctx.arc(p.x, p.y, 3, 0, 7); ctx.fill(); } });
      (etat ? etat.cibles : [{ x: 0, y: 0, r: 1.5 }]).forEach(function (c) {
        var p = projette(c); if (!p) return;
        ctx.fillStyle = mode === 'suivi' && etat && dessus1(c) ? '#58C592' : '#E3B75C'; ctx.beginPath(); ctx.arc(p.x, p.y, c.r * RAD * p.f, 0, 7); ctx.fill();
      });
      var v = mireLibre || { x: L / 2, y: H / 2 }; ctx.lineWidth = 2; ctx.strokeStyle = '#F2ECE1'; ctx.beginPath();
      [[-14, 0, -5, 0], [5, 0, 14, 0], [0, -14, 0, -5], [0, 5, 0, 14]].forEach(function (l) { ctx.moveTo(v.x + l[0], v.y + l[1]); ctx.lineTo(v.x + l[2], v.y + l[3]); }); ctx.stroke();
    }
    function image(t) {
      if (!etat) return;
      var m = MODES[mode], dt = Math.min(.1, (t - etat.avant) / 1000); etat.avant = t;
      var ecoule = (t - etat.debut) / 1000;
      if (mode === 'suivi') {
        var c = etat.cibles[0]; c.x = m.x * (.7 * Math.sin(ecoule * 1.1) + .3 * Math.sin(ecoule * 2.7 + 1)); c.y = m.y * Math.sin(ecoule * 1.6 + 2);
        if (dessus1(c)) etat.sur += dt; etat.total += dt;
      }
      if (mode === 'reaction' && !etat.vert && t >= etat.feu) { etat.vert = true; etat.depuis = performance.now(); }
      compteur.textContent = m.t ? Math.max(0, Math.ceil(m.t - ecoule)) + ' s' : (mode === 'reaction' ? etat.temps.length : etat.touches) + ' / ' + m.n;
      dessine();
      if (m.t && ecoule >= m.t) { fini(); return; }
      boucle = requestAnimationFrame(image);
    }
    function attends() { etat.vert = false; etat.feu = performance.now() + 1200 + Math.random() * 2300; }
    function tir() {
      if (!etat) return;
      var m = MODES[mode], maintenant = performance.now();
      if (mode === 'suivi') return;
      if (mode === 'reaction') {
        if (!etat.vert) { etat.tot = true; attends(); return; }
        etat.tot = false; etat.temps.push(maintenant - etat.depuis);
        if (etat.temps.length >= m.n) fini(); else attends();
        return;
      }
      if (maintenant - etat.debut < 150) return;             // le clic qui a lancé l'exercice ne compte pas
      var i = etat.cibles.findIndex(dessus1);
      if (i < 0) { etat.rates++; return; }
      etat.touches++; etat.derniere = etat.cibles.splice(i, 1)[0];
      if (m.n && etat.touches >= m.n) { fini(); return; }
      etat.cibles.push(place(m));
    }
    var finA = -1e3;
    function ferme(texte) {
      finA = performance.now();
      cancelAnimationFrame(boucle); etat = null; mireLibre = null; lacet = tangage = 0;
      if (verrou()) d.exitPointerLock();
      arret.disabled = true; dessus.hidden = false; message.textContent = texte; lance.textContent = 'Recommencer'; compteur.textContent = '';
      modes.forEach(function (b) { b.disabled = false; }); jeu.disabled = sens.disabled = false; dessine(); lance.focus({ preventScroll: true });
    }
    function fini() {
      var m = MODES[mode], e = etat, v, tirs = e.touches + e.rates;
      if (mode === 'suivi') v = e.total ? e.sur / e.total * 100 : 0;
      else if (mode === 'reaction') { var l = e.temps.sort(function (a, b) { return a - b; }); v = (l[2] + l[3]) / 2; }
      else if (mode === 'trio') v = Math.max(0, e.touches - e.rates);
      else v = ((performance.now() - e.debut) / 1000 + e.rates * .3) / m.n;
      var tout = lit().visee || {}, a = tout[mode], record = !a || (v - a.record) * m.sens > 0;
      tout[mode] = { dernier: v, precision: mode === 'suivi' || mode === 'reaction' ? null : tirs ? Math.round(e.touches / tirs * 100) : 0, record: record ? v : a.record };
      garde('visee', tout);
      var texte = 'Résultat : ' + nombre(v, m.u) + (a && record ? '. Nouveau record.' : '.');
      ferme(texte); un('#visee-dit').textContent = texte; affiche();
    }
    function commence() {
      var m = MODES[mode], t = performance.now();
      etat = { debut: t, avant: t, cibles: [], touches: 0, rates: 0, cote: 1, sur: 0, total: 0, temps: [] };
      lacet = tangage = 0; mireLibre = null;
      if (mode === 'reaction') attends(); else for (var i = 0; i < m.vus; i++) etat.cibles.push(place(m));
      dessus.hidden = true; arret.disabled = false; modes.forEach(function (b) { b.disabled = true; }); jeu.disabled = sens.disabled = true;
      un('#visee-dit').textContent = ''; toile.focus({ preventScroll: true });
      if (mode !== 'reaction' && toile.requestPointerLock && matchMedia('(pointer: fine)').matches) {
        // mouvement brut si le navigateur sait le donner : l'accélération de Windows fausserait l'angle
        var p; try { p = toile.requestPointerLock({ unadjustedMovement: true }); } catch (e) { p = null; }
        if (p && p.catch) p.catch(function (e) { if (e.name === 'NotSupportedError' && etat) { var q = toile.requestPointerLock(); if (q && q.catch) q.catch(function () { libre(); }); } else libre(); });
      }
      boucle = requestAnimationFrame(image);
    }
    function libre(e) {
      if (!etat || verrou()) return;
      var r = toile.getBoundingClientRect();
      mireLibre = e ? { x: (e.clientX - r.left) / r.width * toile.width, y: (e.clientY - r.top) / r.height * toile.height } : mireLibre || { x: toile.width / 2, y: toile.height / 2 };
    }
    var etaitVerrou = false;
    d.addEventListener('pointerlockchange', function () {
      if (verrou()) { etaitVerrou = true; mireLibre = null; }
      else if (etaitVerrou) { etaitVerrou = false; if (etat) ferme('Exercice arrêté.'); }
    });
    d.addEventListener('mousemove', function (e) {
      if (!etat || !verrou()) return;
      var k = (parseFloat(String(sens.value).replace(',', '.')) || 1) * jeu.value;
      lacet = Math.max(-70, Math.min(70, lacet + e.movementX * k)); tangage = Math.max(-60, Math.min(60, tangage - e.movementY * k));
    });
    toile.addEventListener('pointermove', libre);
    toile.addEventListener('pointerdown', function (e) { if (e.button) return; libre(e); tir(); });
    d.addEventListener('keydown', function (e) {
      if (!etat) return;
      if (e.key === 'Escape') ferme('Exercice arrêté.');
      else if (e.code === 'Space' && d.activeElement === toile) { e.preventDefault(); if (!e.repeat) tir(); }
    });
    d.addEventListener('visibilitychange', function () { if (d.hidden && etat) ferme('Exercice arrêté : tu as quitté la page.'); });
    var souvenir = lit().viseeJeu, taille = function () { var r = toile.getBoundingClientRect(); if (r.width) { toile.width = Math.round(r.width * Math.min(2, devicePixelRatio || 1)); toile.height = Math.round(r.height * Math.min(2, devicePixelRatio || 1)); dessine(); } };
    if (souvenir && jeu.options[souvenir.jeu]) { jeu.selectedIndex = souvenir.jeu; sens.value = souvenir.sens; }
    function noteJeu() { garde('viseeJeu', { jeu: jeu.selectedIndex, sens: sens.value }); }
    jeu.addEventListener('change', function () { sens.value = jeu.selectedOptions[0].dataset.pas; noteJeu(); }); sens.addEventListener('change', noteJeu);
    modes.forEach(function (b) { b.addEventListener('click', function () { mode = b.dataset.mode; affiche(); message.textContent = 'Clique, vise, tire. Échap rend la souris à tout moment.'; lance.textContent = 'Commencer'; dessine(); }); });
    lance.addEventListener('click', function () { if (performance.now() - finA > 450) commence(); });   // le doigt du dernier tir se relève sur ce bouton arret.addEventListener('click', function () { ferme('Exercice arrêté.'); });
    un('#visee-efface').addEventListener('click', function () { garde('visee', null); affiche(); });
    visee.hidden = false; affiche(); taille(); addEventListener('resize', taille);
  }

  // ---- aide : filtre les questions pendant la saisie
  var aide = un('#cherche-aide');
  if (aide) {
    var nu = function (s) { return s.toLowerCase().normalize('NFD').replace(/[\u0300-\u036f]/g, ''); };
    var questions = tous('details.question').map(function (e) { return { e: e, t: nu(e.textContent) }; }), titres = tous('h3').filter(function (h) { return h.nextElementSibling && h.nextElementSibling.matches('details.question'); });
    var dit = aide.querySelector('[aria-live]'), bilan;
    aide.querySelector('input').addEventListener('input', function () {
      var mots = nu(this.value).split(/\s+/).filter(function (m) { return m.length > 1; }), n = 0;
      questions.forEach(function (q) { var oui = mots.every(function (m) { return q.t.indexOf(m) >= 0; }); q.e.hidden = !oui; q.e.open = oui && mots.length > 0 && n < 1; if (oui) n++; });
      titres.forEach(function (h) { var x = h.nextElementSibling, oui = false; while (x && x.matches('details.question')) { if (!x.hidden) oui = true; x = x.nextElementSibling; } h.hidden = !oui; });
      clearTimeout(bilan); bilan = setTimeout(function () {
        dit.innerHTML = !mots.length ? '' : n ? n + (n > 1 ? ' réponses' : ' réponse') + ', <a href="#questions">plus bas</a>' : 'Rien ici. Demande au <a href="../copilote/">Copilote d\'ONYX</a> ou <a href="#demander">ouvre un ticket</a>.';
      }, 250);
    });
    aide.hidden = false;
  }
})();
