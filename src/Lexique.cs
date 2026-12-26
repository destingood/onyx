using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace BTOptimizer
{
    /// <summary>Mots techniques des descriptions, expliqués en une phrase dans la carte dépliée. PUR.</summary>
    internal static class Lexique
    {
        /// <summary>« 1 bibliothèque manquante », « 3 bibliothèques manquantes » : chaque mot prend un s au pluriel.</summary>
        public static string Compte(int n, string mots)
        {
            return n + " " + (n > 1 ? mots.Replace(" ", "s ") + "s" : mots);
        }

        internal sealed class Terme
        {
            public string Nom, Definition;
            public Regex Motif;
        }

        // Du plus utile au plus courant : seuls les premiers trouvés sont affichés.
        public static readonly Terme[] Termes =
        {
            T("DPC", "travail qu'un pilote remet à juste après une interruption. S'il dure, le son craque ou l'image saccade.", "dpc"),
            T("Interruption", "signal d'un composant (souris, carte graphique) qui demande au processeur de s'occuper de lui tout de suite.", "interruptions?|irq"),
            T("MSI", "façon moderne d'envoyer les interruptions, sans ligne partagée entre plusieurs composants.", "msi|msi-x"),
            T("Minuteur système", "horloge de Windows qui réveille les programmes ; plus elle est fine, plus l'attente est précise.", "minuteurs?|timer"),
            T("HAGS", "la carte graphique gère elle-même sa file d'images. Obligatoire pour DLSS Frame Generation.", "hags"),
            T("Latence", "temps entre ton action et son effet à l'écran. Plus c'est court, plus le jeu répond.", "latences?"),
            T("Plan d'alimentation", "réglage de Windows qui choisit entre économie d'énergie et réactivité du processeur.", "plans? d'alimentation"),
            T("Core parking", "Windows endort des cœurs du processeur inutilisés ; les réveiller prend un court instant.", "core parking|parking des coeurs"),
            T("C-states", "états de sommeil du processeur : il consomme moins, mais met un instant à se réveiller.", "c-states?"),
            T("Turbo", "hausse automatique de la fréquence du processeur quand la chaleur et la puissance le permettent.", "turbo|boost"),
            T("VBS", "Windows isole ses parties sensibles dans une petite machine virtuelle. Plus sûr, mais cela a un coût.", "vbs|hvci"),
            T("Spectre", "faille des processeurs. La protection de Windows a un léger coût ; l'enlever expose le PC.", "spectre|meltdown"),
            T("Pilote", "programme qui permet à Windows de parler à un composant, par exemple la carte graphique.", "pilotes?"),
            T("Service", "programme de Windows qui tourne en arrière-plan, sans fenêtre.", "services?"),
            T("Registre", "base où Windows range ses réglages. ONYX note la valeur d'avant pour pouvoir la remettre.", "registre"),
            T("Télémétrie", "données d'utilisation envoyées à l'éditeur du logiciel.", "telemetrie"),
            T("Plein écran exclusif", "le jeu est seul à dessiner à l'écran, sans passer par le bureau de Windows.", "plein ecran exclusif"),
            T("DWM", "partie de Windows qui assemble les fenêtres du bureau avant de les afficher.", "dwm"),
            T("Nagle", "regroupement des petits envois réseau : moins de paquets, mais chacun attend un peu.", "nagle"),
            T("Paquet", "petit morceau de données envoyé sur le réseau.", "paquets?"),
            T("RSS", "partage le travail de la carte réseau entre plusieurs cœurs du processeur.", "rss"),
            T("NVMe", "type de SSD rapide, branché directement sur la carte mère.", "nvme"),
            T("Mémoire virtuelle", "place sur le disque utilisée quand la mémoire vive ne suffit plus.", "memoire virtuelle|pagefile|fichier d'echange"),
            T("Overlay", "affichage posé par-dessus le jeu : compteur de FPS, discussion, capture.", "overlays?"),
        };

        private static Terme T(string nom, string definition, string motif)
        {
            // Bornes écrites à la main : « \b » couperait « c-states » et accepterait « msi » dans « msi-truc ».
            return new Terme { Nom = nom, Definition = definition, Motif = new Regex("(?<![a-z0-9-])(?:" + motif + ")(?![a-z0-9-])", RegexOptions.CultureInvariant) };
        }

        /// <summary>« Mots techniques » présents dans ce texte, quatre au plus ; "" s'il n'y en a pas.</summary>
        public static string Explique(string texte)
        {
            string plat = RangementApplis.Plat(texte).Replace('’', '\'').Replace("œ", "oe");
            List<string> l = Termes.Where(t => t.Motif.IsMatch(plat)).Take(4).Select(t => "•  " + t.Nom + " : " + t.Definition).ToList();
            return l.Count == 0 ? "" : "Mots techniques\n" + string.Join("\n", l);
        }
    }
}
