# Créer un « Patch Drop » en 5 minutes

Un Patch Drop habille la mise à jour d'une version : couleur, décor, allure de NIX, trois nouveautés, images. C'est un fichier JSON, sans code.
Sans lui, tout marche : ONYX garde son décor Obsidian & Or et reprend les notes du `CHANGELOG.md`.

## 1. Copier l'exemple

```powershell
New-Item -ItemType Directory release-packs\16.37; Copy-Item interface\public\updates\release-pack.example.json release-packs\16.37\release-pack.json
```

Le dossier porte le numéro de l'étiquette (`v16.37` → `16.37`), et `version` dans le fichier doit dire la même chose.

## 2. Le remplir

| Champ | Règle |
|---|---|
| `codename` | 14 caractères au plus |
| `tagline` | une phrase, 90 caractères au plus |
| `theme.accentHex` | contraste de 4,5:1 au moins sur `#070908` |
| `theme.secondaryHex` | 3:1 au moins, décor seulement |
| `theme.bgPattern` | `grid`, `topo`, `particles`, `waves` ou `hex` |
| `theme.mascotVariant` | `standard`, `overdrive`, `stealth` ou `celebration` |
| `changes` | une à trois nouveautés ; un chiffre en FPS exige `metricSource` (banc, date, nombre de relevés) |
| `actionRoute` | page ouverte par le bouton de « Première mission » |
| `unlockableBootId` | animation de démarrage offerte avec la version (facultatif) |
| `media` | facultatif, HTTPS : vidéo `.webm` de 800 ko au plus, images de 600 ko au plus |

Les médias vont dans le même dossier : la CI les joint à la release. Leur adresse est alors
`https://github.com/destingood/onyx-releases/releases/download/v16.37/<fichier>`.

Vidéo légère, muette, 6 secondes :

```powershell
ffmpeg -i source.mp4 -t 6 -an -vf "scale=960:-2,fps=30" -c:v libvpx-vp9 -b:v 900k release-packs\16.37\drop.webm
```

## 3. Valider

```powershell
npm --prefix interface run validate:release-pack
```

Une ligne `OK` ou `REFUSÉ` par fichier, avec la raison. La CI lance la même commande et s'arrête sur un refus.

Voir le rendu : `npm --prefix interface run dev`, puis « Dev Panel » et « Patch Drop (simulé) ». Pour voir ton propre pack, recopie-le un moment dans
`interface/src/installer/releasePack/presets.ts`.

## 4. Publier

Comme toute version (`docs/RELEASING.md`) : étiquette `v16.37` pour tout le monde, `v16.37-beta1` pour le canal bêta. Le pack part avec le brouillon,
rien n'est visible avant « Publish release ». Le joueur n'a rien à réinstaller : le pack est lu avec l'annonce de la version.

Corriger après coup : remplacer `release-pack.json` dans la release GitHub. Un pack cassé ne bloque jamais la mise à jour, il est remplacé par le décor d'ONYX.

## Aucune fenêtre grise de Windows

ONYX est en C# et WebView2, son installateur est en Inno Setup.

- **Mise à jour** : ONYX tourne déjà en administrateur, Windows ne redemande rien. L'installateur est lancé avec `MajLogique.ArgsSilencieux`, puis rouvre ONYX.
- **Fenêtre de l'installateur** : habillée par `installer/Habillage.iss` (sans bordure, 960 × 580, fond sombre, progression réelle d'Inno Setup).
- **Première installation** : la demande de Windows (UAC) ne peut ni se cacher ni se dessiner. C'est voulu par Windows.
