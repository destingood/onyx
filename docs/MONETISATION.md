# Monétisation ONYX

**État livré : affiliation Instant Gaming active ; ONYX Pro codée, vente fermée tant que la section `pro` est vide.** `config/monetisation.json` ajoute `igr=destingood` aux liens Instant Gaming du comparateur (onglet « Revendeurs de clés ») et à la ligne discrète « Instant Gaming ↗ » sous chaque offre payante de Bons plans (absente pour les jeux gratuits). Pas de bannière, pas de bouton de soutien, pas de fenêtre, pas de badge sur les liens : une seule phrase en pied de page de Bons plans et du comparateur (« Certains liens sont affiliés : commission possible pour ONYX, même prix pour toi. »), reprise dans l’infobulle des liens concernés. Cette phrase ne s’affiche que si une règle d’affiliation est active ; ne la retire pas : elle indique l’intention commerciale (Code de la consommation, art. L121-3 ; loi n° 2004-575 du 21 juin 2004, art. 20). Le prix payé ne change pas ; Instant Gaming verse la commission sur les achats attribués à ce code.

## ONYX Pro (vendeur : Polar)

Polar encaisse, gère la TVA et envoie la clé. Pas d'abonnement mensuel sur l'offre de départ ; une part est prélevée sur chaque vente
(https://polar.sh/docs/merchant-of-record/fees). ONYX ne contient aucune clé secrète.

À faire une fois, à ton nom :

1. Créer l'organisation sur https://polar.sh, puis renseigner identité et compte bancaire directement chez Polar.
2. Créer deux produits à **achat unique** : « ONYX Pro 1 an » (29 €) et « ONYX Pro à vie » (59 €).
3. Ajouter à chacun l'avantage **License Keys** : limite d'activations (3 PC conseillés), désactivation par le client autorisée ;
   expiration à 1 an pour le premier, aucune pour le second.
4. Créer un lien de paiement par produit (`https://buy.polar.sh/…`) et relever l'identifiant public de l'organisation (paramètres).
5. Remplir `config/monetisation.json`, puis reconstruire ONYX :

```json
"pro": {
  "organizationId": "identifiant-public-de-l-organisation",
  "yearlyUrl": "https://buy.polar.sh/…",
  "lifetimeUrl": "https://buy.polar.sh/…",
  "portalUrl": "https://polar.sh/ton-organisation/portal"
}
```

6. Avant de publier, faire un vrai parcours : achat, clé reçue, activation, « Libérer ce PC », remboursement.

L'achat unique évite le renouvellement automatique : pas de prélèvement surprise, et l'interface l'annonce. Si un des produits devient un
abonnement, corriger la phrase « Paiement unique » dans `OffreProForm.cs`.

Une vente incomplète (identifiant ou lien manquant, adresse hors polar.sh) reste fermée, et tout reste ouvert à tous.
La clé est rangée chiffrée dans `bt-licence-pro.txt`. Elle est revérifiée au plus tous les 14 jours ; sans réponse, rien ne change.

## Les trois autres possibilités

- **Partenaire direct** : une entreprise paie pour un emplacement dans Bons plans. ONYX affiche une carte « SPONSORISÉ · annonceur », avec lien et bouton de fermeture. Le contrat et le paiement se font avec le partenaire ; ONYX ne facture rien automatiquement.
- **Affiliation** : un réseau rémunère les achats attribués à tes liens. Aucun badge par lien : la mention unique de pied de page couvre tous les liens affiliés. Les prix et le classement des offres ne changent pas.
- **Soutien volontaire** : ton lien public de paiement ajoute un bouton « Soutenir ONYX » dans Bons plans. Il ne débloque aucune fonction.

Pour démarrer, GOG décrit son programme sur https://support.gog.com/hc/en-us/articles/4405004689297-How-to-join-the-GOG-Affiliate-Program (e-mail à affiliate@gog.com avec le lien de ton site ou de ta chaîne, puis inscription sur Adtraction, catégorie « International » ; 6 % des ventes nettes, attribution 7 jours ; liens au format `https://af.gog.com/…?as=<ID de canal Adtraction>` : voir l’exemple GOG plus bas) et Fanatical présente ses programmes sur https://support.fanatical.com/hc/en-us/articles/360001415777-Affiliate-Partner-FAQ. Déclare ONYX comme application Windows avec comparateur et demande l’accord pour ce mode de diffusion. L’acceptation, les commissions et les paiements dépendent du programme.

## Activation après obtention de tes liens

1. Ouvre le compte à ton nom auprès du service choisi et renseigne les informations de paiement directement chez lui.
2. Récupère un lien public de soutien ou un modèle de lien profond autorisé pour ton application. Ne mets aucune clé secrète, mot de passe ou donnée bancaire dans le dépôt.
3. Modifie `config/monetisation.json`, puis reconstruis ONYX. Le fichier est embarqué dans l’exécutable : pas de configuration distante, pas de téléchargement de publicité ni de modification cachée d’une version publiée.
4. Vérifie l’aperçu et les liens avec les outils de test officiels du réseau. Ne génère pas de clics ou achats artificiels.
5. Publie la nouvelle version. Les commissions validées se consultent dans le tableau de bord du partenaire.

Le lien Gumroad historique présent ailleurs dans le dépôt n’est pas réutilisé automatiquement : aucun lien de paiement n’a été confirmé pour ce système.

### Soutien

Active `enabled` et remplace `supportUrl: null` par **ton propre lien HTTPS public**. Tant que le lien manque, le bouton reste masqué.

### Partenaire direct

Dans `sponsor`, renseigne :

```json
{
  "id": "campagne-unique",
  "advertiser": "Nom de ton partenaire",
  "title": "Titre convenu avec le partenaire",
  "description": "Description courte de son offre",
  "url": "https://adresse-publique-du-partenaire.fr/offre",
  "startsUtc": "2027-01-01T00:00:00Z",
  "endsUtc": "2027-02-01T00:00:00Z"
}
```

C’est un exemple à remplacer, pas une campagne réelle. Une campagne nécessite des dates valides et un annonceur identifié. Elle ne s’affiche pas avant son début ni après sa fin. La date est vérifiée à l’ouverture de Bons plans, chaque minute pendant l’affichage et au clic. Fermer la carte la masque pour la session de cette page.

### Liens affiliés

Chaque entrée de `affiliateRules` contient :

- `enabled` : activation de cette règle, en plus de l’activation globale ;
- `merchantHost` : domaine exact de la boutique, par exemple `www.gog.com` ; les sous-domaines et domaines voisins ne correspondent pas automatiquement ;
- `urlTemplate` : le modèle HTTPS fourni par le réseau, avec **une seule** occurrence de `{url}` à l’emplacement du lien produit encodé ;
- `appendQuery` (au lieu de `urlTemplate`) : un paramètre `nom=valeur` ajouté directement au lien de la boutique, pour les programmes maison comme Instant Gaming (`igr=destingood`). Un paramètre du même nom déjà présent est remplacé ; nom et valeur se limitent à lettres, chiffres, `_` et `-` ;
- `linkHost` (avec `appendQuery` seulement) : hôte imposé par la boutique pour ses liens affiliés. Il doit rester sur le même domaine que `merchantHost` (`af.gog.com` pour `www.gog.com`), sinon la règle est ignorée.

Exemple GOG, une fois ton canal Adtraction accepté (remplace `TON_ID` par ton identifiant de canal, un nombre ; `af.gog.com` répond 404 à un identifiant non numérique et redirige vers Adtraction sinon, vérifié le 23/11/2026) :

```json
{ "enabled": true, "merchantHost": "www.gog.com", "linkHost": "af.gog.com", "appendQuery": "as=TON_ID" }
```

`https://www.gog.com/fr/game/witcher_3` devient alors `https://af.gog.com/fr/game/witcher_3?as=TON_ID`.

Ne devine pas les paramètres d’un programme. Il faut un modèle qui accepte une URL de destination encodée dans un lien profond. ONYX remplace `{url}` par l’URL originale complète encodée, y compris sa requête. Un réseau qui utilise une autre méthode nécessite une intégration spécifique.

La règle s’applique seulement aux liens commerciaux explicites dans Bons plans et le comparateur. Elle ne s’applique pas à Actualités, aux sources ou aux liens d’historique. Les redirections CheapShark ne sont pas résolues pour injecter une affiliation ; n’ajoute pas de règle sur ce domaine. Steam n’a aucune affiliation configurée par défaut.

## Parrainage

Fermé par défaut : tant que `referralCode` et `referralLabel` sont à `null`, « Inviter un ami » (Mon compte) copie un message avec
l'adresse gratuite, sans remise.

Pour ouvrir une remise :

1. Dans Polar, crée une réduction limitée aux deux produits ONYX Pro, avec un code de 3 à 32 lettres ou chiffres
   (https://polar.sh/docs/features/discounts.md).
2. Renseigne `pro.referralCode` avec ce code et `pro.referralLabel` avec la remise telle qu'elle s'affiche (« 10 % »). Les deux doivent
   correspondre à Polar : ONYX ne peut pas le vérifier.

Le message contient alors les deux liens d'achat, avec `discount_code` et `reference_id` = un repère tiré au hasard sur le PC du parrain.
Polar joint ce repère à la commande (https://polar.sh/docs/features/checkout/links.md). ONYX n'envoie rien et ne sait pas si une
invitation a abouti. Aucune récompense n'est annoncée au parrain : si tu en donnes une, elle se calcule à la main d'après les commandes.

## Vérifications

```powershell
dotnet run --project tests/ONYX.Tests.csproj -c Release
dotnet build BTOptimizer.csproj -c Debug -o build/monetisation-ui-test -p:DefineConstants=BTTEST
$env:BT_UITEST='1'
$env:BT_MONET_UI='1'
$env:BT_UISHOT='E:\bt\build\monetisation-preview'
dotnet build/monetisation-ui-test/BTOptimizer.dll
```

Le harnais affiche des exemples explicitement marqués « DÉMONSTRATION », ne clique sur aucun lien et vérifie que la configuration livrée n’affiche ni bannière ni bouton de soutien, que les liens Instant Gaming sont affiliés et que la mention de pied de page est entière et lisible. Les exemples de test ne sont pas des partenaires ni des revenus réels.

## Désactivation et confidentialité

`enabled: false` masque le partenaire et le soutien, et conserve les URL d’origine. Un JSON invalide, une version inconnue ou une URL non valide ne déclenche pas de monétisation.

ONYX n’ajoute aucun SDK publicitaire, pixel, profil utilisateur, télémétrie de clic, cookie publicitaire ou fenêtre intrusive. Le navigateur n’est ouvert qu’après un clic. Les sites visités et réseaux d’affiliation appliquent ensuite leurs propres pratiques de suivi. Aucun revenu estimé ou garanti n’est affiché dans ONYX.
