//! Décodage et réduction des jaquettes et vignettes d'ONYX.
//!
//! Pourquoi en Rust : GDI+ prend un verrou commun, 32 fils ne décodent que deux fois plus vite qu'un seul,
//! et ces images viennent du réseau alors qu'ONYX tourne en administrateur. Ici chaque image est
//! indépendante, et un fichier abîmé rend un code d'erreur.
//! ONYX garde son ancien chemin (GDI+) pour tout ce que ce module refuse : voir `src/ImagesRapides.cs`.

use image_webp::WebPDecoder;
use std::io::Cursor;
use std::panic::{catch_unwind, AssertUnwindSafe};
use zune_core::{bytestream::ZCursor, colorspace::ColorSpace, options::DecoderOptions};
use zune_jpeg::JpegDecoder;

const COTE_MAX: usize = 8192;
const PIXELS_MAX: usize = 40_000_000;

const NON_RECONNU: i32 = 1;
const ILLISIBLE: i32 = 2;
const PARAMETRE: i32 = 3;
const PANIQUE: i32 = 4;

struct Pixels {
    rgba: Vec<u8>,
    l: usize,
    h: usize,
    opaque: bool,
}

fn est_jpeg(o: &[u8]) -> bool {
    o.starts_with(&[0xFF, 0xD8, 0xFF])
}

fn est_png(o: &[u8]) -> bool {
    o.starts_with(&[0x89, b'P', b'N', b'G', 0x0D, 0x0A, 0x1A, 0x0A])
}

/// Des sites servent du WebP sous un nom en « .jpg » : seul le début du fichier fait foi.
fn est_webp(o: &[u8]) -> bool {
    o.len() > 12 && o.starts_with(b"RIFF") && &o[8..12] == b"WEBP"
}

fn taille_acceptee(l: usize, h: usize) -> bool {
    l > 0 && h > 0 && l <= COTE_MAX && h <= COTE_MAX && l * h <= PIXELS_MAX
}

fn lecteur_jpeg(o: &[u8]) -> JpegDecoder<ZCursor<&[u8]>> {
    // Strict : un fichier coupé est refusé au lieu de donner une image à moitié grise.
    let options = DecoderOptions::default()
        .set_max_width(COTE_MAX)
        .set_max_height(COTE_MAX)
        .set_strict_mode(true)
        .jpeg_set_out_colorspace(ColorSpace::RGBA);
    JpegDecoder::new_with_options(ZCursor::new(o), options)
}

fn lecteur_png(o: &[u8]) -> Option<png::Reader<Cursor<&[u8]>>> {
    let limites = png::Limits { bytes: PIXELS_MAX * 4 };
    let mut d = png::Decoder::new_with_limits(Cursor::new(o), limites);
    d.set_transformations(png::Transformations::normalize_to_color8() | png::Transformations::ALPHA);
    d.read_info().ok()
}

fn lecteur_webp(o: &[u8]) -> Option<WebPDecoder<Cursor<&[u8]>>> {
    let mut d = WebPDecoder::new(Cursor::new(o)).ok()?;
    d.set_memory_limit(PIXELS_MAX * 4);
    Some(d)
}

/// Largeur et hauteur, sans décoder l'image. `None` : ni JPEG, ni PNG, ni WebP lisible, ou trop grande.
pub fn dimensions(octets: &[u8]) -> Option<(u32, u32)> {
    let (l, h) = if est_jpeg(octets) {
        let mut d = lecteur_jpeg(octets);
        d.decode_headers().ok()?;
        d.dimensions()?
    } else if est_png(octets) {
        let r = lecteur_png(octets)?;
        (r.info().width as usize, r.info().height as usize)
    } else if est_webp(octets) {
        let (l, h) = lecteur_webp(octets)?.dimensions();
        (l as usize, h as usize)
    } else {
        return None;
    };
    taille_acceptee(l, h).then_some((l as u32, h as u32))
}

fn decode(octets: &[u8]) -> Result<Pixels, i32> {
    if est_jpeg(octets) {
        let mut d = lecteur_jpeg(octets);
        d.decode_headers().map_err(|_| ILLISIBLE)?;
        let (l, h) = d.dimensions().ok_or(ILLISIBLE)?;
        if !taille_acceptee(l, h) {
            return Err(ILLISIBLE);
        }
        let rgba = d.decode().map_err(|_| ILLISIBLE)?;
        // Un JPEG CMJN ou d'un autre espace n'est pas toujours convertible : GDI+ s'en charge.
        if d.output_colorspace() != Some(ColorSpace::RGBA) || rgba.len() != l * h * 4 {
            return Err(ILLISIBLE);
        }
        return Ok(Pixels { rgba, l, h, opaque: true });
    }
    if est_webp(octets) {
        let mut d = lecteur_webp(octets).ok_or(ILLISIBLE)?;
        let (l, h) = d.dimensions();
        let (l, h) = (l as usize, h as usize);
        if !taille_acceptee(l, h) {
            return Err(ILLISIBLE);
        }
        let alpha = d.has_alpha();
        let mut brut = vec![0u8; d.output_buffer_size().ok_or(ILLISIBLE)?];
        d.read_image(&mut brut).map_err(|_| ILLISIBLE)?;
        let rgba: Vec<u8> = if alpha { brut } else { brut.chunks_exact(3).flat_map(|p| [p[0], p[1], p[2], 255]).collect() };
        if rgba.len() != l * h * 4 {
            return Err(ILLISIBLE);
        }
        let opaque = !alpha || rgba.chunks_exact(4).all(|p| p[3] == 255);
        return Ok(Pixels { rgba, l, h, opaque });
    }
    if !est_png(octets) {
        return Err(NON_RECONNU);
    }
    let mut r = lecteur_png(octets).ok_or(ILLISIBLE)?;
    let (l, h) = (r.info().width as usize, r.info().height as usize);
    if !taille_acceptee(l, h) {
        return Err(ILLISIBLE);
    }
    let mut brut = vec![0u8; r.output_buffer_size().ok_or(ILLISIBLE)?];
    let trame = r.next_frame(&mut brut).map_err(|_| ILLISIBLE)?;
    brut.truncate(trame.buffer_size());
    let rgba = match trame.color_type {
        png::ColorType::Rgba => brut,
        png::ColorType::GrayscaleAlpha => brut.chunks_exact(2).flat_map(|p| [p[0], p[0], p[0], p[1]]).collect(),
        _ => return Err(ILLISIBLE),
    };
    if rgba.len() != l * h * 4 {
        return Err(ILLISIBLE);
    }
    let opaque = rgba.chunks_exact(4).all(|p| p[3] == 255);
    Ok(Pixels { rgba, l, h, opaque })
}

/// Poids d'une ligne (ou colonne) de sortie : premier pixel source, puis un poids par pixel.
struct Poids {
    debut: usize,
    valeurs: Vec<f32>,
}

/// Catmull-Rom étalé sur la réduction : chaque pixel source compte, donc pas de scintillement.
fn poids(source: usize, cible: usize) -> Vec<Poids> {
    let rapport = source as f32 / cible as f32;
    let echelle = rapport.max(1.0);
    let portee = 2.0 * echelle;
    (0..cible)
        .map(|i| {
            let centre = (i as f32 + 0.5) * rapport;
            let debut = (centre - portee).floor().max(0.0) as usize;
            let fin = ((centre + portee).ceil() as usize).min(source);
            let mut valeurs: Vec<f32> = (debut..fin)
                .map(|j| {
                    let x = ((j as f32 + 0.5 - centre) / echelle).abs();
                    if x < 1.0 {
                        1.5 * x * x * x - 2.5 * x * x + 1.0
                    } else if x < 2.0 {
                        -0.5 * x * x * x + 2.5 * x * x - 4.0 * x + 2.0
                    } else {
                        0.0
                    }
                })
                .collect();
            let somme: f32 = valeurs.iter().sum();
            valeurs.iter_mut().for_each(|v| *v /= somme);
            Poids { debut, valeurs }
        })
        .collect()
}

/// Réduit et écrit en BVRA prémultiplié, le format que GDI+ dessine sans conversion.
#[inline(always)]
fn reduit(p: &Pixels, sortie: &mut [u8], pas: usize, l: usize, h: usize) {
    let colonnes = poids(p.l, l);
    let lignes = poids(p.h, h);
    let mut cumul = vec![0f32; p.l * 4];
    for (y, ligne) in lignes.iter().enumerate() {
        cumul.fill(0.0);
        for (k, &w) in ligne.valeurs.iter().enumerate() {
            let source = &p.rgba[(ligne.debut + k) * p.l * 4..][..p.l * 4];
            for (c, &s) in cumul.iter_mut().zip(source) {
                *c += w * s as f32;
            }
        }
        for (x, colonne) in colonnes.iter().enumerate() {
            let mut t = [0f32; 4];
            let voisins = cumul[colonne.debut * 4..].chunks_exact(4);
            for (&w, v) in colonne.valeurs.iter().zip(voisins) {
                for c in 0..4 {
                    t[c] += w * v[c];
                }
            }
            ecrit(&mut sortie[y * pas + x * 4..][..4], t);
        }
    }
}

#[inline(always)]
fn ecrit(sortie: &mut [u8], rgba: [f32; 4]) {
    let a = (rgba[3] + 0.5).clamp(0.0, 255.0) as u8;
    // Prémultiplié : une couleur ne dépasse jamais son alpha, même après les rebonds du filtre.
    let c = |v: f32| (v + 0.5).clamp(0.0, a as f32) as u8;
    sortie.copy_from_slice(&[c(rgba[2]), c(rgba[1]), c(rgba[0]), a]);
}

#[target_feature(enable = "avx2,fma")]
fn reduit_avx2(p: &Pixels, sortie: &mut [u8], pas: usize, l: usize, h: usize) {
    reduit(p, sortie, pas, l, h)
}

/// Décode `octets` et écrit l'image à la taille `l` x `h` dans `sortie` (BVRA prémultiplié, `pas` octets par ligne).
pub fn vignette(octets: &[u8], sortie: &mut [u8], pas: usize, l: usize, h: usize) -> Result<(), i32> {
    if !taille_acceptee(l, h) || pas < l * 4 {
        return Err(PARAMETRE);
    }
    let besoin = pas.checked_mul(h - 1).and_then(|n| n.checked_add(l * 4)).ok_or(PARAMETRE)?;
    if sortie.len() < besoin {
        return Err(PARAMETRE);
    }
    let mut p = decode(octets)?;
    if !p.opaque {
        for px in p.rgba.chunks_exact_mut(4) {
            let a = px[3] as u32;
            for c in &mut px[..3] {
                *c = ((*c as u32 * a + 127) / 255) as u8;
            }
        }
    }
    if (p.l, p.h) == (l, h) {
        for (y, source) in p.rgba.chunks_exact(l * 4).enumerate() {
            for (d, s) in sortie[y * pas..][..l * 4].chunks_exact_mut(4).zip(source.chunks_exact(4)) {
                d.copy_from_slice(&[s[2], s[1], s[0], s[3]]);
            }
        }
    } else if is_x86_feature_detected!("avx2") && is_x86_feature_detected!("fma") {
        // SAFETY : les deux jeux d'instructions viennent d'être vérifiés sur ce processeur.
        unsafe { reduit_avx2(&p, sortie, pas, l, h) }
    } else {
        reduit(&p, sortie, pas, l, h)
    }
    Ok(())
}

// ------------------------------------------------------------------ appels depuis C#

/// Largeur et hauteur de l'image. 0 = réussi.
///
/// # Safety
/// `octets` doit désigner `n` octets lisibles ; `l` et `h` un entier inscriptible chacun.
#[no_mangle]
pub unsafe extern "C" fn onyx_dimensions(octets: *const u8, n: usize, l: *mut u32, h: *mut u32) -> i32 {
    if octets.is_null() || l.is_null() || h.is_null() || n > isize::MAX as usize {
        return PARAMETRE;
    }
    let octets = std::slice::from_raw_parts(octets, n);
    match catch_unwind(|| dimensions(octets)) {
        Ok(Some((x, y))) => {
            *l = x;
            *h = y;
            0
        }
        Ok(None) => NON_RECONNU,
        Err(_) => PANIQUE,
    }
}

/// Décode et réduit l'image dans `sortie`. 0 = réussi ; sinon `sortie` est à jeter.
///
/// # Safety
/// `octets` doit désigner `n` octets lisibles et `sortie` `taille` octets inscriptibles, sans recouvrement.
#[no_mangle]
pub unsafe extern "C" fn onyx_vignette(
    octets: *const u8, n: usize, sortie: *mut u8, taille: usize, pas: usize, l: u32, h: u32,
) -> i32 {
    if octets.is_null() || sortie.is_null() || n > isize::MAX as usize || taille > isize::MAX as usize {
        return PARAMETRE;
    }
    let octets = std::slice::from_raw_parts(octets, n);
    let sortie = std::slice::from_raw_parts_mut(sortie, taille);
    match catch_unwind(AssertUnwindSafe(|| vignette(octets, sortie, pas, l as usize, h as usize))) {
        Ok(Ok(())) => 0,
        Ok(Err(code)) => code,
        Err(_) => PANIQUE,
    }
}
