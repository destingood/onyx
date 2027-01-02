# ONYX (`BTOptimizer`) : guide pour Claude

Optimiseur Windows pour joueurs. C# / .NET 10, WinForms, un seul exécutable, gratuit avec une option ONYX Pro.
Nom public : **ONYX** ; assembly, exe et espace de noms : `BTOptimizer`.

## Les trois promesses (elles priment sur toute nouvelle fonction)

1. **Adapté à ce Windows.** Un réglage que cette version ou cette édition ignore n'est ni coché, ni
   compté, ni appliqué, et l'interface dit pourquoi.
2. **Résultat réel.** « Appliqué » = relu en place après écriture. Un gain de performance ne s'annonce
   que mesuré (`Preuve`). Jamais de « +X FPS » supposé, jamais de placebo présenté comme un gain.
3. **Réversible.** L'état exact d'avant est noté, « Rétablir » le remet. Rétablir n'est jamais bloqué.

## Commandes

Aucune ne demande l'administrateur. Lancer les deux vérifications en parallèle.

```powershell
dotnet run --project tests/ONYX.Tests.csproj -c Release
```
Banc unitaire. Dernière ligne attendue : `N OK, 0 KO`.

```powershell
dotnet build BTOptimizer.csproj -c Release -p:DefineConstants=BTTEST -o "$env:TEMP\onyx-test" "-p:BaseIntermediateOutputPath=$env:TEMP/onyx-obj/"
```
```powershell
dotnet "$env:TEMP\onyx-test\BTOptimizer.dll"
```
Harnais BTTEST : charge le catalogue, joue tous les `Check()`, construit les fenêtres ; aucune écriture
système. Attendu : `TEST TERMINÉ — … 0 erreur(s).` Les lignes `[!]` décrivent ce PC, pas un échec.

- **Ne pas lancer `Build.bat` ni `Build-Installer.bat` sans accord** : ils demandent l'élévation, ferment
  l'ONYX ouvert (`taskkill`) et vident `dist/`. Pour vérifier, compiler avec `-o` vers un dossier temporaire.
- L'exe exige l'administrateur (`src/app.manifest`). `dotnet BTOptimizer.dll -portee` passe sans.
- Ligne de commande (`src/Cli.cs`, journal `bt-optimizer-log.txt` à côté de l'exe) :

| Commande | Effet | Écrit ? |
|---|---|---|
| `-portee` | réglages ignorés par ce Windows, et pourquoi | non |
| `-topologie`, `-coherence` | processeur ; cohérence FPS / pilote NVIDIA | non |
| `-apply` / `-revert` `reco\|esport\|all\|profile\|ids=a,b` | applique / rétablit | **oui** |
| `-revert onyx` | défait tout ce qu'ONYX a posé, et rien d'autre ; lancé par la désinstallation | **oui** |
| `-prove` | applique par lots mesurés, annule les régressions | **oui** |
| `-allerretour` | applique puis rétablit chaque réglage et compare ; refusé hors machine virtuelle | **oui** |

Codes : 0 succès, 3 sélection vide, 4 sauvegarde impossible (rien n'est fait), 5 au moins un échec, 6 réservé à ONYX Pro (rien n'est fait).

## Chemin d'un réglage

```
Catalog.All()  Tweaks.cs          ~225 Tweak ; PorteeWindows.Marque() en tout dernier
  → sélection  Hardware.cs        AutoTuneIds / OneClickIds / BenchmarkIds, ou t.Recommended / t.Esport
  → Engine.Run Engine.cs          sauvegarde .reg, puis un réglage à la fois
      → EtatOrigineMachine        note l'état d'origine, puis t.Apply()
      → t.Check() → PorteeWindows.Juge()   le verdict vient de la relecture
  → TweakDrift.Record             pour signaler plus tard ce que Windows annule
  → ServiceGuard.Soigne           relève un service dont Windows a besoin
```

`EngineResult`, à lire en entier avant d'annoncer un succès :

| Champ | Sens |
|---|---|
| `Ok` | en place à la relecture (ou réglage sans `Check`) |
| `Ko`, `Failed` | erreur levée |
| `Ignores` | sans objet : hors portée, ou tous les services visés absents |
| `NonConfirmes` | écrit sans erreur, non visible à la relecture (normal avant un redémarrage) |
| `PrepFailed` | sauvegarde impossible, rien n'a été modifié |

Message de fin : `r.Bilan(apply) + r.Details()`, jamais `list.Count` (c'est la demande, pas le résultat).

## Ajouter ou modifier un réglage

1. **Chercher d'abord s'il existe**, par clé de registre, GUID ou nom de service dans `src/`, pas par
   nom : des doublons ont déjà été codés ainsi. Vérifier aussi « Décisions » plus bas.
2. **Prouver que Windows lit la valeur** : documentation Microsoft ou mesure. Sinon, ne pas l'ajouter.
3. **Écrire le test d'abord** (`tests/CatalogueTests.cs` ou `PorteeWindowsTests.cs`), le voir échouer.
4. Remplir le `Tweak` (`src/Model.cs`) :
   - `Apply` / `Revert` / `Check` : passer par `Sys.*` (`SetMachine`, `SetUser`, `ConfigureService`,
     `SetScheduledTask`, `RunThrow`). Ces primitives notent l'état d'origine ; `Registry.SetValue` ou un
     `Process.Start` direct cassent « Rétablir ».
   - `Check` lit l'état réel ; `null` = « je ne sais pas ». Jamais `true` par défaut.
   - `BackupKeys` : toutes les clés écrites.
   - `Risque` : `Securite`, `Fonction` ou `AnnulationNonGarantie` si c'est le cas ; `Reboot` si l'effet l'attend.
   - `Preuve` : `NonMesure` tant qu'aucune mesure ne le montre.
   - `Desc` : ce que ça change, pour qui c'est inutile, la contrepartie.
5. **Portée** : si une version ou une édition l'ignore, une ligne dans `PorteeWindows.Regles` avec sa source.
6. Le mettre dans un préréglage est une décision de Lucas. Benchmark part de tout le catalogue : un réglage de
   confort va aussi dans `Hardware.AuChoix`, sinon il y entre.

## Avis publiés (`src/AvisReglages.cs`)

- Un avis = un pour, un contre, une source ouverte et lue. Sans source fiable, pas d'avis. Jamais de « +X FPS » dans `Pour`.
- `HorsAuto` retire le réglage d'Auto, de Benchmark et de « Sûr » ; il doit alors perdre `Recommended` et `Esport`
  (vérifié par `AvisReglagesTests`). Il reste activable à la main.
- `ARevoir` exclut « Dépend du PC » : HAGS est obligatoire pour DLSS Frame Generation.
- Contrôle visuel : `BT_UITEST=1 BT_AVIS_UI=1 BT_UISHOT=<dossier>` avec la version BTTEST.

- ONYX Pro (vente simulée) : `BT_UITEST=1 BT_PRO_UI=1 BT_UISHOT=<dossier>`.
- Accueil et « Mon année » : `BT_UITEST=1 BT_QG_UI=1 BT_ACCUEIL_DEMO=1 BT_UISHOT=<dossier>` ; sans `BT_ACCUEIL_DEMO`, l'accueil d'un PC neuf.
- Interface web : `BT_UITEST=1 BT_WEB_UI=1 BT_UISHOT=<dossier>` (`BancInterfaceWeb.cs`) ouvre chaque page du menu, puis les onglets, la page suivante et la recherche de Bons plans, NIX et Mises à jour (`BT_NIX_UI=1` : ces deux-là seuls) ; `BT_ART_NETWORK=1` charge les images ; attendu `UITEST INTERFACE WEB — 0 erreur(s).`
- Vues Simple et Expert : `BT_UITEST=1 BT_VUES_UI=1 BT_UISHOT=<dossier>` ; `BT_VUE=simple` ouvre toute l'interface en Simple.

## Portée Windows (`src/PorteeWindows.cs`)

- N'écarter un réglage que si le composant n'existe pas dans ce build, ou si Microsoft documente que la
  valeur y est ignorée. Dans le doute, le laisser : la relecture tranchera. Build ou édition illisible = rien d'écarté.
- La règle vit **là et nulle part ailleurs**. Pas de `if (IsWin11)` dans une page, un préréglage ou la CLI.
- Valeur de registre sans documentation Microsoft : ajouter son nom et ses fichiers lecteurs dans `ValeursLues.cs` (pur). ONYX
  cherche ce nom dans les fichiers du PC ; absent de tous, le réglage sort de la portée. Présent ne prouve pas un gain.
- Même but, valeur différente selon Windows : un seul réglage qui gère les deux (modèle : `widgets_off`).
- Un `Check` vrai prouve que la valeur est écrite, pas que Windows en tient compte. C'est la raison d'être des règles.

| Build | Version | | Build | Version |
|---|---|---|---|---|
| 17763 | 10 1809 / LTSC 2019 | | 22000 | 11 21H2 |
| 19041 | 10 2004 | | 22621 / 22631 | 11 22H2 / 23H2 |
| 19044 / 19045 | 10 21H2 / 22H2 | | 26100 | 11 24H2 |
| 20348 | Server 2022 | | 26200 | 11 25H2 |
| | | | 26300 / 28000 | 11 26H2 / 26H1 (appareils neufs) |

`EditionID` : `Core*` = Famille, `Professional*`, `Enterprise*` (`…S` = LTSC), `Education*`, `IoTEnterprise*`, `Server*`.
Beaucoup de stratégies (`SOFTWARE\Policies`) ne valent que pour Entreprise et Éducation : lire le
tableau « Editions » de la page Policy CSP avant d'en ajouter une.
Windows 7 et 8.1 sont hors de portée : .NET 10 ne s'y exécute pas.

## Architecture

- `src/X.cs` **pur** (mêmes entrées, même sortie, ni registre ni disque ni réseau) et
  `src/XMachine.cs` qui lit ou écrit le PC. Toute décision va dans la partie pure.
- Un module pur se teste : ajouter `<Compile Include="..\src\X.cs" />` dans `tests/ONYX.Tests.csproj`,
  une classe `XTests` avec `Tout()`, et son appel dans `tests/Banc.cs`. Ni xUnit, ni mocks.
- Ce qui n'est pas compilable dans le banc (`Tweaks.cs`, `Engine.cs`) y est vérifié par lecture du
  source : `CatalogueTests.Source("Fichier.cs")`, `BlocDe(src, id)`.

| Sujet | Fichiers |
|---|---|
| Accès système (registre, services, powercfg, sauvegardes) | `Sys.cs`, `Native.cs` |
| État d'origine et rétablissement | `EtatOrigine.cs` (pur), `EtatOrigineMachine.cs` |
| Dernier lot, « Tout rétablir », bilan de fin | `Retour.cs` (pur), `RetourMachine.cs` : tout nouvel état durable posé hors `Tweak` y ajoute son étape |
| Désinstallation | `installer/Desinstallation.iss` ; toute nouvelle tâche planifiée va aussi dans `Retour.Taches` |
| Preuve avant/après | `Preuve.cs` (pur), `PreuveRun.cs`, `PreuveForm.cs` |
| Accueil : niveaux, défis, série | `Progression.cs` (pur : jamais d'XP pour un réglage coché), `ProgressionMachine.cs`, `AccueilProgression.cs`, `PageDashboard.cs` |
| « Mon année », bilan automatique | `MonAnnee.cs`, `BilanAuto.cs` (purs), `MonAnneeForm.cs`, `RendezVousMachine.cs` |
| Vues Simple et Expert | `VueReglages.cs`, `FicheReglage.cs`, `Lexique.cs` (purs), `VueMachine.cs`, `PanneauObjectifs.cs`, `PageOptimisations.cs` |
| ONYX Pro (droits, clé, achat) | `OffrePro.cs` (pur), `OffreProMachine.cs` (`Demande` avant un geste, `Permis` en fond), `OffreProForm.cs` |
| Réglages annulés et résumé hebdomadaire (notifications) | `ReglagesAnnules.cs`, `ResumeHebdo.cs` (purs), `RendezVousMachine.cs` ; toute notification a sa catégorie dans `NotifCategories.cs` |
| Parrainage (message à copier, remise fermée par défaut) | `Parrainage.cs` (pur), `ParrainageMachine.cs`, `AccountForm.cs` |
| Mise à jour intégrée | `MajEtat.cs`, `SignatureMaj.cs`, `NotesVersion.cs` (purs), `Updater.cs`, `MajEtatMachine.cs`, `MajAuto.cs`, page `maj` (`MajView.tsx`) : skill `onyx-real-updater` |
| Site | Accueil : `marketing/site/index.html`, recopié dans `marketing/landing.html`. Guides et outils : écrire dans `marketing/pages/`, jamais dans les fichiers produits, puis `dotnet run --project tests/ONYX.Tests.csproj -c Release -- site [https://adresse/]` (`SitePages.cs`). `SiteTests` compare tout au code |
| Langue (français écrit dans le code, anglais à l'affichage) | `Langue.cs` (pur), `LangueMachine.cs`, `Affichage.cs`, `langues/en.txt` : voir « Langues » |
| Avis et mesures publiés, réglages écartés des sélections | `AvisReglages.cs` (pur) |
| Profil par jeu (priorité, cœurs, plan) | `ProfilJeu.cs` (pur), `ProfilJeuMachine.cs`, `GameProfileForm.cs`, `Topologie.cs` |
| FPS et latence (ETW) | `FpsEtw*.cs`, `EtwLive.cs`, `DpcIsr.cs`, `LatenceMesure.cs` |
| Fenêtre principale, pages, thème | `DashboardForm.cs`, `Page*.cs`, `FpsUi.cs`, `OnyxDesign.cs` |
| Interface web (React, dossier `interface/`) | `InterfaceWeb.cs` (pur : commandes permises, contenu des pages), `InterfaceWebMachine.cs` (WebView2, réponses), `RangementOutils.cs` : voir « Interface web » |
| Copilote (actions en langage naturel) | `ChatActions.cs`, `CopiloteReglages.cs` |
| Outils installables (winget) | `LibsForm.cs` ; outils libres de GitHub : `OutilsLibres.cs` (pur) ; `ToolAdvisor.cs` (Copilote) |
| NVIDIA | `NvDrs.cs`, `NvProfile.cs` (identifiants en **décimal**), `NvOverclock.cs` |
| Emplacement des données (`bt-*`) | `AppPaths.cs` : toujours `AppPaths.File(…)`, jamais un chemin en dur |

Avant d'écrire un nouvel outil de mesure ou de diagnostic, chercher dans `src/` : il existe souvent déjà.

## Langues (français, anglais)

- Le code s'écrit **en français**. `Affichage.cs` remplace `Form`, `TextRenderer`, `MessageBox`, `ToolTip`, `TextBox`… par des classes du
  même nom qui traduisent à l'affichage ; ne jamais appeler `System.Windows.Forms.X` pour les contourner. Une phrase composée s'écrit
  normalement (`"Gain : " + v + " ms"`) : elle devient le modèle `Gain : {0} ms`.
- Texte ajouté ou changé : le banc échoue tant que l'anglais manque. `… -- app-textes fichier` (application) et `… -- site-textes fichier`
  (site) listent ce qui manque ; l'ajouter dans `src/langues/en.txt` ou `marketing/pages/en/textes.tsv` (français, tabulation, anglais).
- Une comparaison porte sur le texte français : `LangueMachine.Origine(controle)`, jamais `controle.Text`. Ce qui s'affiche hors WinForms
  (bulle, dialogue de fichier, `DrawString`) passe par `Langue.T`. Nombres et dates affichés : `Langue.Culture` ; fichiers : `InvariantCulture`.
- Harnais en anglais : `BT_LANGUE=en` ; `BT_LANGUE_TRACE=<fichier>` y écrit chaque texte affiché et son rendu, pour trouver le français restant. La ligne de commande et les journaux restent en français.

## Interface web (`interface/`)

- Interface par défaut quand WebView2 est là ; sinon, ou si `bt-interface-web.txt` la coupe, l'interface classique. Les deux restent en état de marche.
- Bibliothèque complète (`bibliotheque`), Collection et « Courbes et mémoire automatique » (`releves`) sont les pages WinForms, posées dans la zone de la page web (`NativeZone.tsx`).
- Matériel en direct = « Mon PC » : `MonPc.cs` (pur : boîtes, fiches, conseils), `MonPcMachine.cs`, dessin `interface/src/lib/maquette.ts` (WebGL 2 sans bibliothèque ; les
  numéros de matière suivent `MonPc`). Démonstration du navigateur : `… -- maquette interface/src/data/pcDemo.json`. Ce que Windows ne voit pas est dit indicatif.
- Optimiser, Santé & entretien, Mes jeux et Examens ont leur vue (`interface/src/views/`), leurs données dans `InterfaceWebPages.cs` (pur) et
  `InterfaceWebPagesMachine.cs` ; routines d'entretien et dates : `Entretien.cs` (pur), `EntretienMachine.cs`. Un état non lu vaut `null`, jamais « zéro ».
- **La page demande, C# décide** : une commande ou une action absente de `InterfaceWeb.cs` est refusée. La page n'écrit rien, ne calcule aucun gain et
  n'invente aucune donnée ; les données d'exemple (`DemoProvider`) ne servent que dans un navigateur.
- Nettoyage & disques, Bons plans et Actus : vues `StockageView`, `BonsPlansView`, `ActusView` ; contenu dans `InterfaceWebBoutique.cs` (pur) et
  `InterfaceWebBoutiqueMachine.cs`. Les pages WinForms cachées restent le moteur (`PageBonsPlansWeb.cs`, `PageActusWeb.cs`) : même recherche, mêmes fichiers.
  Qui vend une offre : `Marchands.cs` ; nature inconnue = « non vérifié ». Images par `/offre/…` et `/actu/…`, jamais d'adresse externe dans la page.
- En jeu : `EnJeu.cs` (pur), `InterfaceWebEnJeuMachine.cs`, vue `EnJeuView.tsx`, arène `interface/src/components/in-game/` (skill `onyx-3d-arena`). Le son, la
  vibrance, la netteté et le daltonisme n'agissent que dans l'arène, et l'écran le dit. Logo et mascotte NIX : skills `onyx-mascot-logo`, `onyx-mascot-motion`, `onyx-retention-loops`.
- Copilote NIX : `interface/src/copilot/` (routage, outils, mémoire, MCP), `components/copilot/`, `CopiloteView.tsx` ; C# : `Copilote.cs`, `CopiloteMcp.cs` (purs), `CopiloteMachine.cs`,
  `InterfaceWebCopiloteMachine.cs`. Ordre : demande directe, puis IA si le joueur en a activé une, puis règles de `DocAssistant`. Une écriture = un ticket C# et un clic ; jamais d'outil qui
  prend une commande ou un script ; clé d'IA chiffrée par Windows, jamais rendue à la page. Tests : `CopiloteTests`, `copilot-evals.test.ts` ; harnais avec `BT_NIX_UI=1`. Skills `onyx-copilot-*`.
  `PageConsultation` ne sert plus qu'à l'interface classique. Tout schéma zod suppose `lib/sansEval.ts` importé en premier (la CSP refuse `eval`).
- États de NIX et mise à jour simulée : Dev Panel, dans le navigateur de développement seulement (`npm run dev` dans `interface/`), absent de la page livrée.
- Mise à jour immersive (« Patch Drop ») : `interface/src/installer/` (pur : phases, habillage, animations) et `components/installer/` ; habillage d'une version : `docs/RELEASE_DROPS.md`,
  contrôlé par `npm run validate:release-pack`. Un habillage ne contient que des données, jamais de CSS ni de JS. Écran de copie de l'installateur : `installer/Habillage.iss`.
- Entraînement à la visée : calculs, moteur et base dans `interface/src/aim/` (testés par `npx vitest run`), modes et packs dans `interface/src/data/`, écrans dans
  `components/aim-trainer/` et `ViseeView.tsx` ; côté C#, `InterfaceWebViseeMachine.cs` (séance, export, plein écran). Skills `onyx-aim-engine`, `onyx-ballistics-math`,
  `onyx-aim-analytics`, `onyx-aim-plugins`. Sensibilités : `balistique.ts` doit rester égal à `Sensibilite.Jeux` (vérifié par `ViseeTests`).
  Harnais : ajouter `BT_VISEE_UI=1` pour cette page seule, `BT_VISEE_SOURIS=1` pour une vraie partie (prend la souris quelques secondes).
- CSP stricte, sans réseau ni `eval` : tout est embarqué (`interface.targets` lance `npm run build`, il faut Node.js). Nouveau paquet npm : accord de Lucas.
- Ouvrir une fenêtre depuis un message : par `Apres(…)`, WebView2 se bloque sinon. Traductions de la page : `interface/src/langues/en.json`.
- Aspect : skill `ui-fpsdoctor-style`.

## Rust (`native/onyx_images`)

- Décodage et réduction des images. Compilé tout seul par MSBuild (`onyx_images.targets`, `+crt-static`) puis inclus dans l'exe unique ;
  il faut `cargo`. Tests : `cargo test --offline` dans ce dossier. Nouvelle dépendance : accord de Lucas.
- Côté C# : `ImagesRapides.cs` (appel, repli sur GDI+ si la DLL manque ou est bloquée), `CacheImages.cs`, `DessinImages.cs`.
- Mesurer avant de réécrire : RSS, détection et scan des jeux n'y gagnaient rien (réseau et disque), ils restent en C#.

## Conventions

- Tout en français : interface, noms, commentaires, commits. Un commentaire dit **pourquoi**.
- Style du dépôt : delegates et types explicites, `Nullable` désactivé. Pas de réécriture de style au passage.
- Garder la fin de ligne du fichier modifié (git normalise). Interface et accès Windows en C# ; Rust seulement là où une mesure montre un gain (voir « Rust »).
- Un `catch { }` seulement si l'échec est sans conséquence, et le commentaire le dit. Sinon : journal.
- Interface : aucun registre, WMI ni processus sur le fil graphique (`Task.Run` puis `BeginInvoke`).
  Un seul `ToolTip` par fenêtre, chacun crée une fenêtre système.
- Page chargée : outils derrière `FpsPage.BoutonOutils` / `SetMenuOutils`, pas une rangée de boutons. Zone à défilement :
  `Theme.BarresSombres(c)`.
- Plus d'une vingtaine de cartes : une grille peinte (`PageOutils.Grille`, `GrilleActus`), pas un contrôle par carte (≈ 5 ms chacun à
  l'ouverture, mesuré). Mesurer la fluidité fenêtre affichée : `BT_PERF=1 BT_PERF_BUDGET=1 BT_PERF_VISIBLE=1`, seule et deux fois.
- Fichier de données : `EcritureSure.Texte` / `Lignes`, pas `File.WriteAllText` (une coupure le viderait).
- Chercher un jeu sur Steam par son nom : `TitresSteam`, jamais une comparaison de lettres collées.
- Pas de nouvelle dépendance NuGet sans accord : l'exe est unique et sa taille compte.
- Dossiers à exclure des recherches : `build/`, `dist*/`, `bin/`, `obj/`, `.claude/worktrees/` (copies du source).

## Interdits

- Injection, lecture mémoire d'un jeu, pilote maison : l'anticheat bannirait l'utilisateur.
- Mettre dans un préréglage ce qui réduit la sécurité (`spectre_off`, `vbs_off`, Defender, UAC) ou `cpu_idle_disable`.
- Appliquer des réglages sur le PC de développement pour « tester » : banc, harnais, ou machine virtuelle.
- Envoyer une donnée hors du PC sans action explicite de l'utilisateur.
- Commiter `*.pfx`, `signing.local.cfg`, `seller/private.xml`, `seller/licences-emises.csv`.

## Décisions prises (ne pas les rouvrir)

- ONYX Pro, vendue par Polar : 29 €/an ou 59 € à vie (27/12/2026, remplace « gratuit et complet » du 17/11). Partage exact :
  `OffrePro.cs`. Vente non configurée = tout ouvert ; « Rétablir », diagnostics et mesures jamais réservés ; une panne du vendeur
  ne retire jamais la Pro. Réserver une fonction de plus est une décision de Lucas.
- `proc_min_100` reste dans tous les préréglages (24/11/2026).
- Turbo agressif (`cpu_boost_aggressive`, `cpu_perf_boost_aggressive`) dans aucun (26/11/2026).
- Préréglages de jeux arrêtés à Fortnite, Cyberpunk 2077 et Black Ops 6 (27/11/2026).
- Recommandé et eSport : aucun réglage « sans effet montré » ou « peut nuire » (`AvisReglages`, vérifié par `CatalogueTests`) ; ce qui
  dépend du PC (portable, sans NVIDIA) se règle dans `GardeMateriel.HorsPrereglages`, jamais dans un écran (26/12/2026).
- Pause de Windows Update pendant la partie : écartée après mesure (28/11/2026).
- X3D à deux CCD : plan Équilibré (`x3d_plan_equilibre`), jamais `power_ultimate` dans un préréglage ; tout
  nouvel écran qui conseille un plan teste `Catalog.PlanEquilibreConseille` (25/12/2026).

## Terminé, c'est-à-dire

- [ ] test écrit d'abord, vu en échec, puis banc à `0 KO`
- [ ] harnais BTTEST à `0 erreur(s)`
- [ ] nouveau réglage : source citée, portée posée, `Check` et `Revert` réels
- [ ] `CHANGELOG.md` à jour, écrit pour un joueur (il est embarqué : écran « Quoi de neuf »)
- [ ] ce qui n'a pas pu être vérifié (administrateur, Windows 10, autre édition) est dit

Commit, push et publication : **uniquement sur demande**.

## Publier (sur demande)

0. Site : date de la version dans `marketing/pages/dates.txt`, puis la commande `-- site`.
1. Version : `AssemblyVersion` **et** `AssemblyFileVersion` dans `src/Program.cs`, titre `## vX.YY — …` du CHANGELOG.
2. Compiler depuis une copie propre (`git archive` vers `build/release-X-source`) : `dotnet publish -c Release -r win-x64
   --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true`.
   L'exe unique est obligatoire : Smart App Control bloque une DLL séparée.
3. `installer/BTOptimizer.iss` (Inno Setup) lit la version dans l'exe ; release sur `destingood/onyx-releases`.
   Ou par la CI : étiquette `vX.YY` poussée → brouillon signé (`.github/workflows/release.yml`, secrets et clé : `docs/RELEASING.md`).
4. `winget/` : recopier le dernier manifeste, changer version, URL et SHA-256 (`winget/LISEZMOI.md`), puis `winget validate`.
