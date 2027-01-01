//! Lancer : cargo test --manifest-path native/onyx_images/Cargo.toml
use onyx_images::{dimensions, vignette};

const JPEG: &[u8] = include_bytes!("deux-couleurs.jpg"); // 64 x 48 : moitié gauche rouge, moitié droite bleue
const WEBP: &[u8] = include_bytes!("deux-couleurs.webp"); // la même, en WebP avec perte

fn png(l: u32, h: u32, pixel: impl Fn(u32, u32) -> [u8; 4]) -> Vec<u8> {
    let mut sortie = Vec::new();
    let mut e = png::Encoder::new(&mut sortie, l, h);
    e.set_color(png::ColorType::Rgba);
    e.set_depth(png::BitDepth::Eight);
    let donnees: Vec<u8> = (0..h).flat_map(|y| (0..l).map(move |x| (x, y))).flat_map(|(x, y)| pixel(x, y)).collect();
    e.write_header().unwrap().write_image_data(&donnees).unwrap();
    sortie
}

fn rend(octets: &[u8], l: usize, h: usize) -> Vec<u8> {
    let mut v = vec![0u8; l * h * 4];
    vignette(octets, &mut v, l * 4, l, h).unwrap();
    v
}

#[test]
fn lit_les_dimensions() {
    assert_eq!(dimensions(JPEG), Some((64, 48)));
    assert_eq!(dimensions(WEBP), Some((64, 48)));
    assert_eq!(dimensions(&png(7, 5, |_, _| [0; 4])), Some((7, 5)));
}

#[test]
fn refuse_ce_qui_n_est_pas_une_image_connue() {
    for faux in [&b""[..], b"GIF89a....", b"<html>portail</html>", &[0xFF, 0xD8, 0xFF]] {
        assert_eq!(dimensions(faux), None);
        assert!(vignette(faux, &mut [0; 16], 8, 2, 2).is_err());
    }
}

#[test]
fn image_coupee_a_n_importe_quel_octet_sans_panique() {
    let p = png(40, 30, |x, y| [x as u8, y as u8, 9, 255]);
    for source in [JPEG, WEBP, &p[..]] {
        for n in 0..source.len() {
            let _ = dimensions(&source[..n]);
            let _ = vignette(&source[..n], &mut [0; 8 * 6 * 4], 32, 8, 6);
        }
    }
}

#[test]
fn webp_rouge_a_gauche_bleu_a_droite() {
    let v = rend(WEBP, 8, 6);
    assert!(v[2] > 230 && v[0] < 25 && v[3] == 255, "{:?}", &v[..4]);
    assert!(v[28] > 230 && v[30] < 25 && v[31] == 255, "{:?}", &v[28..32]);
}

#[test]
fn sortie_en_bleu_vert_rouge_alpha() {
    let v = rend(&png(4, 4, |_, _| [10, 20, 30, 255]), 4, 4);
    assert_eq!(&v[..4], [30, 20, 10, 255]);
}

#[test]
fn la_transparence_est_premultipliee() {
    let v = rend(&png(4, 4, |_, _| [200, 100, 0, 128]), 2, 2);
    assert_eq!(v[3], 128);
    assert!((v[2] as i32 - 100).abs() <= 1 && (v[1] as i32 - 50).abs() <= 1 && v[0] == 0, "{:?}", &v[..4]);
}

#[test]
fn reduire_garde_les_couleurs_a_leur_place() {
    let v = rend(JPEG, 16, 12);
    let (g, d) = (&v[(6 * 16 + 2) * 4..][..4], &v[(6 * 16 + 13) * 4..][..4]);
    assert!(g[2] > 220 && g[0] < 40, "gauche rouge : {g:?}");
    assert!(d[0] > 220 && d[2] < 40, "droite bleue : {d:?}");
}

#[test]
fn un_aplat_reste_un_aplat() {
    let v = rend(&png(101, 67, |_, _| [90, 140, 200, 255]), 33, 21);
    assert!(v.chunks(4).all(|p| p == [200, 140, 90, 255]));
}

#[test]
fn le_pas_de_ligne_est_respecte_et_un_tampon_trop_petit_refuse() {
    let p = png(4, 4, |_, _| [1, 2, 3, 255]);
    let mut v = vec![7u8; 2 * 12];
    vignette(&p, &mut v, 12, 2, 2).unwrap();
    assert_eq!(&v[8..12], [7; 4]);
    assert!(vignette(&p, &mut [0; 15], 8, 2, 2).is_err());
    assert!(vignette(&p, &mut [0; 16], 4, 2, 2).is_err());
    assert!(vignette(&p, &mut [0; 16], 8, 0, 2).is_err());
}
