// Encode des images en H.264 (WebCodecs) et les range dans un MP4 lisible tout de suite (index avant les données).
// Une seule piste vidéo, pas de son : c'est tout ce que le site demande, et ça évite d'installer un encodeur.
(function () {
  function octets() { var n = 0, t = [].slice.call(arguments); t.forEach(function (a) { n += a.length; }); var r = new Uint8Array(n), o = 0; t.forEach(function (a) { r.set(a, o); o += a.length; }); return r; }
  function u32() { var r = new Uint8Array(arguments.length * 4), v = new DataView(r.buffer); [].forEach.call(arguments, function (x, i) { v.setUint32(i * 4, x); }); return r; }
  function u16() { var r = new Uint8Array(arguments.length * 2), v = new DataView(r.buffer); [].forEach.call(arguments, function (x, i) { v.setUint16(i * 2, x); }); return r; }
  function txt(s) { return Uint8Array.from(s, function (c) { return c.charCodeAt(0); }); }
  function boite(nom) { var c = octets.apply(null, [].slice.call(arguments, 1)); return octets(u32(c.length + 8), txt(nom), c); }
  var matrice = u32(0x10000, 0, 0, 0, 0x10000, 0, 0, 0, 0x40000000);

  function assemble(images, avcC, w, h, ips) {
    var n = images.length, pas = 1000, base = ips * pas, duree = n * pas, cles = [], tailles = new Uint32Array(n);
    images.forEach(function (im, i) { if (im.cle) cles.push(i + 1); tailles[i] = im.data.length; });
    var avc1 = boite('avc1', new Uint8Array(6), u16(1), new Uint8Array(16), u16(w, h), u32(0x480000, 0x480000, 0), u16(1), new Uint8Array(32), u16(24, 0xFFFF),
      boite('avcC', avcC), boite('colr', txt('nclx'), u16(1, 1, 1), new Uint8Array([0])));
    var ftyp = boite('ftyp', txt('isom'), u32(512), txt('isomiso2avc1mp41'));
    var moov = function (debut) {
      var stbl = boite('stbl', boite('stsd', u32(0, 1), avc1), boite('stts', u32(0, 1, n, pas)), boite('stss', u32(0, cles.length), u32.apply(null, cles)),
        boite('stsc', u32(0, 1, 1, n, 1)), boite('stsz', u32(0, 0, n), u32.apply(null, tailles)), boite('stco', u32(0, 1, debut)));
      return boite('moov',
        boite('mvhd', u32(0, 0, 0, base, duree, 0x10000), u16(0x100, 0), u32(0, 0), matrice, new Uint8Array(24), u32(2)),
        boite('trak',
          boite('tkhd', u32(3, 0, 0, 1, 0, duree, 0, 0), u16(0, 0, 0, 0), matrice, u32(w * 65536, h * 65536)),
          boite('mdia', boite('mdhd', u32(0, 0, 0, base, duree), u16(0x55C4, 0)), boite('hdlr', u32(0, 0), txt('vide'), u32(0, 0, 0), txt('ONYX\0')),
            boite('minf', boite('vmhd', u32(1, 0, 0)), boite('dinf', boite('dref', u32(0, 1), boite('url ', u32(1)))), stbl))));
    };
    var debut = ftyp.length + moov(0).length + 8;
    return octets.apply(null, [ftyp, moov(debut), boite.apply(null, ['mdat'].concat(images.map(function (i) { return i.data; })))]);
  }

  // dessine(i) prépare l'image i sur « toile » ; mbits = débit moyen visé.
  window.filme = async function (toile, n, ips, mbits, dessine) {
    var images = [], avcC = null, faute = null, w = toile.width, h = toile.height;
    var reglage = { codec: 'avc1.64002a', width: w, height: h, framerate: ips, bitrate: mbits * 1e6, bitrateMode: 'variable', latencyMode: 'quality', avc: { format: 'avc' }, hardwareAcceleration: 'prefer-hardware' };
    if (!(await VideoEncoder.isConfigSupported(reglage)).supported) { reglage.hardwareAcceleration = 'no-preference'; if (!(await VideoEncoder.isConfigSupported(reglage)).supported) throw new Error('H.264 indisponible dans ce navigateur'); }
    var enc = new VideoEncoder({
      output: function (c, m) { var d = new Uint8Array(c.byteLength); c.copyTo(d); images.push({ data: d, cle: c.type === 'key', t: c.timestamp }); if (m && m.decoderConfig && m.decoderConfig.description) avcC = new Uint8Array(m.decoderConfig.description.slice ? m.decoderConfig.description.slice(0) : m.decoderConfig.description); },
      error: function (e) { faute = e; }
    });
    enc.configure(reglage);
    for (var i = 0; i < n && !faute; i++) {
      await dessine(i);
      var f = new VideoFrame(toile, { timestamp: Math.round(i * 1e6 / ips), duration: Math.round(1e6 / ips) });
      enc.encode(f, { keyFrame: i % (ips * 2) === 0 }); f.close();
      while (enc.encodeQueueSize > 8) await new Promise(function (r) { setTimeout(r, 2); });
    }
    if (faute) throw faute;
    await enc.flush();
    for (var k = 1; k < images.length; k++) if (images[k].t < images[k - 1].t) throw new Error('images dans le désordre : le MP4 serait faux');
    if (images.length !== n) throw new Error(images.length + ' images au lieu de ' + n);
    return assemble(images, avcC, w, h, ips);
  };
})();
