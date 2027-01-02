# Publier une version d'ONYX

Une étiquette `v16.35` poussée sur GitHub lance `.github/workflows/release.yml` : tests, compilation, installateurs, signature, manifestes, puis un
**brouillon** dans `destingood/onyx-releases`. Personne ne le voit avant le clic « Publish release ».

## Une seule fois

**1. Clé de signature** (facultative, conseillée). Le fichier doit être hors du dépôt, l'outil refuse sinon :

```powershell
dotnet run --project tests/ONYX.Tests.csproj -c Release -- cle-maj "$env:USERPROFILE\Documents\onyx-maj-cle.pem"
```

- Contenu du fichier : secret GitHub `ONYX_MAJ_CLE` du dépôt `destingood/onyx` (Settings, Secrets and variables, Actions).
- Clé publique affichée : dans `ClePublique` de `src/SignatureMaj.cs`. À partir de cette version, ONYX refuse un installateur non signé.
- Garder le fichier hors ligne. Clé perdue ou changée : les versions déjà installées ne pourront plus se mettre à jour seules.

**2. Droit de publier.** Jeton GitHub « fine-grained », limité à `destingood/onyx-releases`, permission *Contents : Read and write*, dans le secret
`ONYX_PUBLICATION_JETON`.

**3. Signature Windows** (Authenticode, contre SmartScreen). Sans rapport avec la clé ci-dessus : il faut un certificat payant. `Sign.bat` s'en sert
en local ; la CI ne signe pas l'exe tant qu'il n'y en a pas.

## À chaque version

1. `AssemblyVersion` et `AssemblyFileVersion` dans `src/Program.cs`, section `## v16.35 — …` dans `CHANGELOG.md`, date dans `marketing/pages/dates.txt`.
2. Pousser le commit, puis l'étiquette (`v16.35-beta1` pour une préversion, vue seulement par le canal bêta) :

```powershell
git tag v16.35
```
```powershell
git push origin v16.35
```

3. Ouvrir le brouillon, installer `ONYX-Setup-…exe` sur un PC ou une machine virtuelle, puis publier.

Couleur, décor, nouveautés et animation propres à la version (facultatif) : `docs/RELEASE_DROPS.md`.

ONYX ne compare que les deux premiers nombres : `16.35.1` ne serait pas vue comme plus récente que `16.35`.

| Fichier | Lu par |
|---|---|
| `ONYX-Setup-16.35.0.0.exe` et `.sig` | mise à jour intégrée |
| `onyx-derniere.ini` | installateur en ligne `ONYX-Installation.exe` |
| `release-pack.json` et ses médias (facultatif) | habillage de la mise à jour |
| `latest.json` | ONYX, si `bt-update-url.txt` donne son adresse |
| `ONYX-16.35.zip` | version sans installation |

## Essayer une vraie mise à jour, de 99.00 à 99.01

Dans une machine virtuelle : l'installation demande l'administrateur et remplace ONYX.

1. Compiler deux installateurs, en `99.00.0.0` puis `99.01.0.0` (version dans `src/Program.cs`, à ne pas commiter). Installer le premier.
2. Écrire le manifeste du second :

```powershell
powershell -ExecutionPolicy Bypass -File installer\manifeste.ps1 -Installateur installer\Output\ONYX-Setup-99.1.0.0.exe -Notes notes.md
```

3. Dans `latest.json`, remplacer `url` par l'adresse **HTTPS** où le second installateur est déposé. ONYX refuse `http://`, même en local.
4. Dans la machine virtuelle, mettre l'adresse de `latest.json` dans `bt-update-url.txt`, avec les autres fichiers `bt-*` d'ONYX.
5. « Mises à jour », « Rechercher maintenant », puis suivre : téléchargement, contrôle, prête, installation, « Quoi de neuf ? ».
6. À vérifier aussi : un jeu lancé reporte l'installation ; un octet changé dans l'installateur le fait refuser ; le réseau coupé propose « Réessayer ».

Sans machine virtuelle, le cycle de téléchargement et de contrôle se teste par le banc et le harnais, mais pas l'installation.
