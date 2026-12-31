using System;
using System.Collections.Generic;

namespace BTOptimizer
{
    /// <summary>
    /// Rangement de la page « Outils avancés » (pur) : chaque outil une seule fois, dans la catégorie où
    /// le joueur le chercherait. Ce que fait chaque identifiant est dans OutilsActions.cs ; le banc
    /// vérifie que les deux listes se correspondent.
    /// </summary>
    public static class RangementOutils
    {
        public class Outil
        {
            /// <summary>Mots : ce que le joueur taperait et qui n'est ni dans le nom ni dans l'aide.</summary>
            public string Id, Nom, Aide, Mots;
            public bool Interrupteur;
        }

        public class Categorie
        {
            public string Nom, Aide;
            public int Icone;   // NavIcons
            public Outil[] Outils;
        }

        public class Section
        {
            public Categorie Categorie;
            public List<Outil> Outils;
        }

        public const string Tout = "Tous les outils", Essentiel = "L'essentiel";

        /// <summary>Vue « L'essentiel », ouverte d'abord à qui débute : ce qui sert à tout le monde, sans rien qui
        /// pousse le matériel, touche à la sécurité ou demande de connaître Windows.</summary>
        public static readonly string[] Essentiels =
        {
            "auto", "restauration", "compteur", "applis", "ecran", "aide", "sante", "ralentit",
            "nettoyage", "reseau-jeu", "demarrage", "maj",
        };

        private static Outil O(string id, string nom, string aide, string mots = "")
        {
            return new Outil { Id = id, Nom = nom, Aide = aide, Mots = mots };
        }

        private static Outil I(string id, string nom, string aide, string mots = "")
        {
            return new Outil { Id = id, Nom = nom, Aide = aide, Mots = mots, Interrupteur = true };
        }

        // Icônes : numéros de NavIcons, écrits en clair car ce fichier se compile sans l'interface.
        public static readonly Categorie[] Categories =
        {
            new Categorie { Nom = "Optimiser", Icone = 1, Aide = "Régler Windows et le matériel, et revenir en arrière.", Outils = new[] {
                O("optimiseur", "Optimiseur complet", "Tous les réglages, les préréglages, le gardien et la sauvegarde.", "preset tweaks"),
                O("simple", "Interrupteurs immédiats", "Chaque réglage s'applique dès que tu le bascules.", "mode simple"),
                O("auto", "Configuration automatique", "Les réglages choisis pour ton PC, avec la mesure avant et après.", "preuve"),
                O("gpu", "Réglages de la carte graphique", "Puissance, température et fréquences, dans les limites lues sur ta carte.", "overclock afterburner nvidia undervolt"),
                O("overclock", "Overclock et turbo", "Limite de puissance de la carte graphique et turbo du processeur.", "gpu cpu boost"),
                O("bios", "BIOS et réglages manuels", "XMP, Resizable BAR et le reste, expliqués pas à pas.", "rebar expo memoire ram"),
                O("restauration", "Restauration", "Revenir en arrière avec les points et les sauvegardes.", "annuler retablir"),
                O("exporter", "Exporter mon profil", "Enregistre tes réglages dans un fichier.", "sauvegarder"),
                O("importer", "Importer un profil", "Reprend des réglages enregistrés dans un fichier.", "charger"),
                O("problemes", "Carnet des problèmes", "Note un souci sur le moment pour le retrouver plus tard. Tout reste sur ton PC.", "registre bug") } },

            new Categorie { Nom = "Jeux", Icone = 2, Aide = "Avant, pendant et autour de la partie.", Outils = new[] {
                O("mes-jeux", "Boost par jeu", "Choisis un boost léger ou complet pour chacun de tes jeux."),
                O("priorite", "Priorité par jeu", "Priorité du processeur, cœurs et plan d'alimentation, jeu par jeu.", "cpu coeurs profil"),
                O("mode-jeu", "Réglages du Mode Jeu", "Ce qui se ferme pendant la partie, et ce qui reste ouvert.", "exclusions"),
                O("match", "Prêt pour le match ?", "Réseau, pilote et téléchargements contrôlés avant de jouer. Ne modifie rien.", "tournoi ping"),
                O("compteur", "Compteur en jeu", "FPS, températures et minuteur affichés par-dessus le jeu.", "overlay"),
                O("reticule", "Réticule", "Un viseur affiché au centre de l'écran.", "crosshair viseur"),
                O("sensibilite", "Convertir ma sensibilité", "Garde le même geste de souris d'un jeu à l'autre.", "souris distance tour dpi réel mesurer edpi viser"),
                O("visee", "Entraînement à la visée", "Cibles et suivi pendant 60 secondes, avec la sensibilité de ton jeu.", "aim trainer viser souris precision"),
                O("manette", "Test de la manette", "Vérifie qu'elle est détectée et que les sticks répondent.", "xbox controller"),
                O("applis", "Bibliothèques et applis de jeu", "Installe ce qui manque pour lancer un jeu, et les outils utiles.", "directx visual c++ github"),
                O("prerequis", "Prérequis automatiques", "Repère les composants absents et les installe pour toi.", "directx visual c++"),
                O("reparer", "Réparer un lanceur de jeux", "EA, Steam, Epic ou Battle.net qui ne s'ouvre plus ou n'installe plus.", "launcher"),
                O("verifier-steam", "Vérifier les fichiers d'un jeu", "Demande à Steam de contrôler et de réparer un jeu abîmé.", "integrite crash"),
                O("boutiques", "Boutique du jeu vide", "Quand la boutique ou le contenu en ligne ne charge pas.", "shop store"),
                O("antivirus", "Exclusions antivirus", "Moins d'à-coups, mais Windows Defender n'analyse plus ces dossiers de jeux.", "defender"),
                O("masques", "Réafficher les jeux masqués", "Remet dans « Mes jeux » ceux que tu avais cachés.") } },

            new Categorie { Nom = "FPS et latence", Icone = 4, Aide = "Mesurer d'abord, corriger ensuite.", Outils = new[] {
                O("fps-direct", "FPS en direct", "Les images par seconde du jeu ouvert, et leur régularité.", "compteur frametime"),
                O("bench-fps", "Comparer mes FPS", "Mesure avant et après un réglage pour savoir s'il a servi.", "benchmark"),
                O("fps500", "Objectif 500 FPS", "Vérifie ce qui limite tes images par seconde : écran, jeu, pilote."),
                O("bench", "Test du processeur et du GPU", "Un test rapide pour situer la puissance du PC.", "benchmark cpu carte graphique"),
                O("latence-direct", "Latence en direct", "Les interruptions de Windows (DPC et ISR) au moment où elles arrivent.", "dpc isr"),
                O("latence-pilote", "Latence par pilote", "Vingt secondes de mesure pour trouver le pilote qui bloque.", "dpc isr driver"),
                O("latence-guide", "Guide de l'input lag", "Les réglages qui comptent entre ta main et l'écran.", "latence retard"),
                O("chaine", "Du clic à l'écran", "Ce que coûte chaque étape en millisecondes, et laquelle régler.", "chaine entree latence input lag"),
                O("ecran", "Réglages de l'écran", "Fréquence, définition et options d'affichage.", "hz 144 240 hdr"),
                O("couleurs", "Couleurs de l'écran", "Règle la vivacité et le rendu des couleurs.", "vibrance filtre gamma"),
                O("fenetres", "Fenêtres qui saccadent", "Quand le bureau ou les fenêtres manquent de fluidité.", "saccade dwm lag"),
                O("streaming", "Diffuser sans perdre en fluidité", "Les réglages d'OBS, de RTSS et de NVIDIA pour le stream.", "twitch streamer lag") } },

            new Categorie { Nom = "Santé du PC", Icone = 3, Aide = "Trouver ce qui ne va pas.", Outils = new[] {
                O("aide", "J'ai un problème", "Pars du symptôme : ONYX t'emmène au bon outil.", "assistant depannage help"),
                O("sante", "Santé de mon PC", "Le bilan général, avec ce qu'il faut corriger.", "score"),
                O("ralentit", "Qui ralentit mon PC ?", "Les programmes qui prennent du processeur ou de la mémoire.", "lent ram"),
                O("nefastes", "Réglages néfastes", "Les anciens réglages qui font plus de mal que de bien."),
                O("temperatures", "Températures", "Repère un composant qui chauffe et se bride.", "throttling chauffe"),
                O("moniteur", "Moniteur matériel", "Processeur, carte graphique et mémoire en direct.", "monitoring ram"),
                O("stabilite", "Stabilité du PC", "Les plantages et écrans bleus déjà arrivés.", "crash bsod"),
                O("pilote-gpu", "Stabilité du pilote graphique", "Cherche les plantages du pilote de ta carte graphique.", "gpu crash nvidia amd"),
                O("journaux", "Journaux de Windows", "Les erreurs récentes, traduites en clair.", "evenements logs"),
                O("stress", "Test de stress du processeur", "Le pousse à fond pour vérifier qu'il tient.", "cpu"),
                O("maquette", "Mon PC en 3D", "Ton matériel pièce par pièce, avec ses températures en direct.", "maquette visuel composants boitier"),
                O("composants", "Composants du PC", "La fiche complète de ton matériel, avec son diagnostic.", "configuration info"),
                O("peripheriques", "Périphériques en erreur", "Les appareils que Windows signale en défaut.", "pilote driver usb"),
                O("rapport", "Rapport de santé", "Un fichier à partager avec la personne qui t'aide.", "html") } },

            new Categorie { Nom = "Stockage", Icone = 8, Aide = "Retrouver de la place et surveiller les disques.", Outils = new[] {
                O("stockage", "Centre de stockage", "Tout l'espace occupé, module par module.", "place disque"),
                O("nettoyage", "Nettoyage du disque", "Fichiers temporaires et caches inutiles.", "espace place vider"),
                O("nettoyage-applis", "Nettoyage par application", "Les caches de chaque logiciel, avec les règles winapp2.", "espace place"),
                O("gros-fichiers", "Gros fichiers", "Vidéos et archives qui prennent de la place.", "espace"),
                O("applis-lourdes", "Applications les plus lourdes", "Celles qui occupent le plus de place, et leur désinstallation.", "espace"),
                O("restes", "Restes d'applications", "Dossiers et clés laissés par ce que tu as désinstallé depuis ONYX.", "desinstaller residus corbeille registre"),
                O("dormants", "Jeux dormants", "Les jeux que tu ne lances plus et la place qu'ils prennent.", "espace"),
                O("disques", "Santé des disques", "SSD ou disque dur, usure, espace libre et jeux installés.", "ssd hdd smart"),
                O("vitesse-disques", "Disque le plus rapide", "Mesure tes disques pour savoir où mettre tes jeux.", "ssd vitesse"),
                O("entretien", "Entretien du PC", "Six routines : nettoyage, TRIM, caches et vérifications.", "maintenance ssd"),
                O("reglages-stockage", "Réglages du stockage", "Ce que l'analyse regarde et ce qu'elle laisse de côté.", "exclusions") } },

            new Categorie { Nom = "Réseau", Icone = 12, Aide = "Ping, débit et connexion.", Outils = new[] {
                O("reseau-jeu", "Qualité du réseau en jeu", "Ping, variations et pertes vers les serveurs.", "lag jitter gigue"),
                O("debit", "Test de débit", "Vitesse de téléchargement et temps de réponse.", "speedtest ping internet"),
                O("connexion", "Ma connexion et ma box", "Fibre, ADSL ou 4G/5G : mesures et branchement conseillé.", "internet wifi ethernet"),
                O("dns", "DNS rapide", "Compare les serveurs DNS et choisis le plus rapide pour toi.", "internet"),
                O("tcp", "Réglages TCP/IP", "L'état réel de la pile réseau de Windows, et ses réglages.", "internet"),
                O("trajet", "Trajet réseau", "Les étapes jusqu'au serveur, pour voir où ça ralentit.", "traceroute ping route"),
                O("operateur", "Assistant opérateur", "Un journal et un dossier à remettre au support de ta box.", "internet panne"),
                I("wifi", "Geler la recherche Wi-Fi", "Évite les pics de ping du balayage. Rétabli à la fermeture d'ONYX.", "reseau ping") } },

            new Categorie { Nom = "Windows", Icone = 7, Aide = "Démarrage, services, souris, son et Discord.", Outils = new[] {
                O("demarrage", "Programmes au démarrage", "Ce qui se lance avec le PC, et de quoi le couper.", "boot autostart"),
                O("services", "Services Windows", "Les services du système et leur mode de lancement."),
                O("inventaire-services", "Inventaire des services", "Ce que chaque service coûte vraiment sur ta machine.", "ram"),
                O("applis-windows", "Retirer des applis Windows", "Les applications livrées avec Windows dont tu ne te sers pas.", "bloatware debloat"),
                O("souris", "Fréquence de la souris", "Mesure combien de fois par seconde elle répond.", "hz polling 1000"),
                O("audio", "Audio et enceintes", "Sortie, format et réglages du son.", "casque micro"),
                O("surcouches", "Surcouches de jeu", "Steam, Xbox, Discord et NVIDIA par-dessus tes jeux : ce qui est actif, et comment le couper.", "overlay game bar conflit"),
                O("discord", "Discord en jeu", "Ce qui pèse pendant la partie, et comment l'alléger.", "vocal"),
                O("serveurs-discord", "Mes serveurs Discord", "Garde tes liens d'invitation sous la main."),
                O("licence", "Licence Windows", "Activation et clé fournie avec le PC.", "oem cle"),
                O("smart-app", "Smart App Control", "Quand Windows bloque une application au lancement.", "securite bloque"),
                O("explorateur", "Redémarrer l'explorateur", "Relance la barre des tâches et le bureau quand ils se figent.", "explorer") } },

            new Categorie { Nom = "ONYX", Icone = 13, Aide = "Les réglages de l'application.", Outils = new[] {
                I("avec-windows", "Lancer ONYX avec Windows", "ONYX s'ouvre à chaque ouverture de session.", "autostart"),
                I("reduit", "Démarrer réduit", "S'ouvre dans la zone de notification, sans fenêtre.", "minimise tray"),
                O("page-ouverture", "Page d'ouverture", "Choisis la page affichée au lancement d'ONYX.", "accueil"),
                O("raccourcis", "Raccourcis clavier", "Les touches qui marchent même pendant la partie.", "hotkey"),
                O("notifications", "Notifications", "Choisis celles que tu veux recevoir.", "alertes"),
                I("interface", "Nouvelle interface", "Éteinte : la présentation classique d'ONYX revient aussitôt.", "web classique apparence"),
                I("animations", "Animations", "Les mouvements de l'interface d'ONYX.", "effets"),
                O("maj", "Vérifier les mises à jour", "Cherche une version plus récente d'ONYX.", "update"),
                I("maj-auto", "Mises à jour automatiques", "Installées hors partie, quand ONYX est réduit.", "update"),
                I("beta", "Recevoir les préversions", "Des nouveautés plus tôt, mais moins testées.", "beta update"),
                O("nouveautes", "Quoi de neuf", "Ce que cette version apporte.", "changelog"),
                I("presence", "Présence Discord", "Affiche « optimise son PC avec ONYX » sur ton profil.", "statut"),
                O("presence-id", "Identifiant de présence Discord", "Pour utiliser ta propre application Discord.", "app id"),
                I("statistiques", "Statistiques anonymes", "Compte les installations, une fois par jour au plus.", "audience vie privee"),
                O("statistiques-detail", "Ce que les statistiques envoient", "Les trois informations transmises, et rien d'autre.", "vie privee"),
                O("a-propos", "À propos d'ONYX", "Version, auteur et liens.", "credits") } },
        };

        /// <summary>
        /// Ce qu'il faut montrer, catégorie par catégorie. Une recherche porte sur tous les outils, même
        /// depuis une catégorie : celui qui cherche ne sait justement pas où l'outil est rangé.
        /// </summary>
        public static List<Section> Range(string vue, string recherche)
        {
            string[] mots = RangementApplis.Plat(recherche).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var r = new List<Section>();
            foreach (Categorie c in Categories)
            {
                if (mots.Length == 0 && vue != Tout && vue != Essentiel && vue != c.Nom) continue;
                var gardes = new List<Outil>();
                foreach (Outil o in c.Outils)
                {
                    if (mots.Length == 0 && vue == Essentiel && Array.IndexOf(Essentiels, o.Id) < 0) continue;
                    string texte = RangementApplis.Plat(Langue.Deux(o.Nom) + " " + Langue.Deux(o.Aide) + " " + o.Mots + " " + Langue.Deux(c.Nom));
                    if (Array.TrueForAll(mots, m => texte.Contains(m))) gardes.Add(o);
                }
                if (gardes.Count > 0) r.Add(new Section { Categorie = c, Outils = gardes });
            }
            return r;
        }
    }
}
