using System.Text.RegularExpressions;

namespace BTOptimizer
{
    /// <summary>
    /// Codes d'erreur affichés quand un jeu refuse de démarrer : cause et remède publiés par l'éditeur.
    ///
    /// Une fiche n'existe que si une page officielle a été lue (26/12/2026) :
    ///   - codes NTSTATUS : Microsoft, [MS-ERREF] 2.3.1 ;
    ///   - DXGI : Microsoft, « DXGI_ERROR » ;
    ///   - 0x80073D26 et 0x8007139F : Microsoft, KB5004327 ;
    ///   - VAN : support.riotgames.com, une page par code ;
    ///   - FACEIT : « Rollout of TPM, Secure Boot, IOMMU and VBS » ;
    ///   - Easy Anti-Cheat : aide d'Epic Games pour Fortnite.
    /// Un code absent est dit inconnu : une cause devinée enverrait le joueur réparer autre chose.
    ///
    /// Logique pure.
    /// </summary>
    internal static class CodesErreur
    {
        public enum Suite { Aucune, Bibliotheques, Plantage }

        public sealed class Fiche
        {
            public string Texte;
            public Suite Suite;     // vérification à lancer avec la réponse
        }

        private const string Bios = " Ces options se règlent dans le BIOS de la carte mère. Si BitLocker ou le chiffrement de "
            + "l'appareil est actif, garde ta clé de récupération sous la main : Windows peut la demander ensuite.";

        // « 0x » facultatif : beaucoup de joueurs tapent « c000007b ». Sans lui, seuls les codes en C… comptent.
        private static readonly Regex Hexa = new Regex(@"\b(?:0x([0-9a-f]{8})|(c[0-9a-f]{7}))\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        // Tous les codes VAN documentés ici commencent par 9 : « mon van 2024 » n'est pas une erreur.
        private static readonly Regex Van = new Regex(@"\bvan[\s:_-]*(9\d{3})\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly Regex Dxgi = new Regex(@"\bdxgi[\s_]error[\s_](device[\s_]removed|device[\s_]hung|device[\s_]reset|driver[\s_]internal)",
                                                       RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly Regex EacAbsent = new Regex(@"\beasy[\s-]*anti[\s-]*cheat\b.*\b(not installed|pas install|non install)",
                                                            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline);

        private static readonly Regex Faceit = new Regex(@"\bfaceit\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex Protection = new Regex(@"\b(vbs|hvci|tpm|iommu|secure[\s-]*boot|virtuali[sz]ation|m[ée]moire|memory integrity)\b",
                                                             RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>Fiche du code cité dans la question, ou null s'il n'y en a pas de connu.</summary>
        public static Fiche Cherche(string question)
        {
            if (string.IsNullOrEmpty(question)) return null;

            Match van = Van.Match(question);
            if (van.Success) return F(TexteVan(van.Groups[1].Value), Suite.Aucune);

            string code = CodeHexa(question) ?? CodeDxgi(question);
            if (code != null)
            {
                Fiche f = FicheHexa(code);
                if (f != null) return f;
            }

            if (EacAbsent.IsMatch(question))
                return F("Easy Anti-Cheat est absent ou abîmé. Fais d'abord vérifier les fichiers du jeu par son lanceur (Steam, Epic…). "
                       + "Si l'erreur revient, la réparation donnée par Epic : dans le dossier du jeu, ouvre « EasyAntiCheat », crée un "
                       + "raccourci de son programme d'installation, ouvre les propriétés du raccourci et ajoute « repair » à la fin de "
                       + "« Cible », après un espace. Lance ce raccourci, puis le jeu.", Suite.Aucune);

            if (Faceit.IsMatch(question) && Protection.IsMatch(question))
                return F("FACEIT exige TPM 2.0 et Secure Boot pour tous les joueurs. Il demande aussi la VBS et l'IOMMU aux joueurs de haut "
                       + "niveau, et étend cette obligation par étapes. Si tu as appliqué « Désactiver VBS » dans ONYX, fais « Rétablir » sur "
                       + "ce réglage puis redémarre." + Bios, Suite.Aucune);
            return null;
        }

        /// <summary>Réponse honnête à un code sans fiche, ou null si la question n'en contient pas.</summary>
        public static Fiche CodeInconnu(string question)
        {
            string code = string.IsNullOrEmpty(question) ? null : CodeHexa(question);
            if (code == null) return null;
            return F("Je ne connais pas le code 0x" + code.ToUpperInvariant() + ", et je préfère le dire que d'inventer une cause. Cherche-le "
                   + "avec le nom du jeu sur le site de son éditeur. Si le jeu se ferme tout seul, dis « analyse mes crashs » : je lirai "
                   + "la cause dans le journal de Windows.", Suite.Aucune);
        }

        private static Fiche F(string texte, Suite suite) { return new Fiche { Texte = texte, Suite = suite }; }

        private static string CodeHexa(string q)
        {
            Match m = Hexa.Match(q);
            if (!m.Success) return null;
            return (m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value).ToLowerInvariant();
        }

        private static string CodeDxgi(string q)
        {
            Match m = Dxgi.Match(q);
            if (!m.Success) return null;
            string nom = m.Groups[1].Value.ToLowerInvariant();
            if (nom.EndsWith("removed")) return "887a0005";
            if (nom.EndsWith("hung")) return "887a0006";
            if (nom.EndsWith("reset")) return "887a0007";
            return "887a0020";
        }

        private static Fiche FicheHexa(string code)
        {
            const string pasDeDll = " Ne télécharge jamais une DLL seule sur un site : elle peut être piégée ou de la mauvaise version.";
            const string gpu = " À faire : retire l'overclocking de la carte graphique et de sa mémoire, puis réinstalle le pilote proprement "
                             + "(DDU, dans Bibliothèques). Si ça continue, vérifie les températures et l'alimentation.";
            switch (code)
            {
                case "c000007b":
                    return F("0xC000007B : Windows refuse un fichier du jeu, abîmé ou du mauvais type. Souvent, c'est un mélange de fichiers "
                           + "32 et 64 bits. Je vérifie Visual C++, DirectX et .NET. S'ils sont là, fais vérifier les fichiers du jeu par son "
                           + "lanceur, ou réinstalle-le." + pasDeDll, Suite.Bibliotheques);
                case "c0000135":
                    return F("0xC0000135 : un fichier dont le jeu a besoin est introuvable. Je vérifie Visual C++, DirectX et .NET. S'ils sont "
                           + "là, réinstalle le jeu." + pasDeDll, Suite.Bibliotheques);
                case "c0000142":
                    return F("0xC0000142 : une bibliothèque (DLL) du jeu n'a pas réussi à s'initialiser. Redémarre le PC. Si l'erreur revient, "
                           + "ferme les surcouches (Discord, enregistrement, RGB), puis fais vérifier les fichiers du jeu par son lanceur.",
                             Suite.Bibliotheques);
                case "887a0005":
                    return F("0x887A0005 (DEVICE_REMOVED) : le jeu a perdu la carte graphique. Le pilote a pu redémarrer ou être mis à jour "
                           + "pendant la partie." + gpu, Suite.Plantage);
                case "887a0006":
                    return F("0x887A0006 (DEVICE_HUNG) : la carte graphique s'est bloquée sur des commandes envoyées par le jeu. Pour Microsoft, "
                           + "c'est d'abord un défaut du jeu : installe sa dernière mise à jour." + gpu, Suite.Plantage);
                case "887a0007":
                    return F("0x887A0007 (DEVICE_RESET) : la carte graphique a été réinitialisée après une commande incorrecte. Mets le jeu à "
                           + "jour." + gpu, Suite.Plantage);
                case "887a0020":
                    return F("0x887A0020 (DRIVER_INTERNAL_ERROR) : le pilote graphique a rencontré une erreur et s'est arrêté." + gpu, Suite.Plantage);
                case "80073d26":
                case "8007139f":
                    return F("0x" + code.ToUpperInvariant() + " : avec un jeu Xbox ou Game Pass, ce code vient des « Services de jeux », surtout "
                           + "sous Windows 10. Installe toutes les mises à jour de Windows. Si l'erreur reste, réinstalle les Services de jeux "
                           + "depuis l'application Xbox, puis redémarre.", Suite.Aucune);
            }
            string sens = CrashAnalyzer.CodeMeaning("0x" + code);
            if (string.IsNullOrEmpty(sens)) return null;
            return F("0x" + code.ToUpperInvariant() + " : " + sens + ". Ce code dit comment le jeu s'est arrêté, pas pourquoi. Je cherche le "
                   + "module fautif dans le journal de Windows.", Suite.Plantage);
        }

        private static string TexteVan(string n)
        {
            string tete = "VAN " + n + " (Riot Vanguard) : ";
            switch (n)
            {
                case "9001": return tete + "TPM 2.0 n'est pas activé." + Bios;
                case "9002": return tete + "une protection de Windows contre les failles est coupée. Dans le menu Démarrer, cherche « Exploit "
                                  + "protection ». Remets chaque ligne de « Paramètres système » sur « Utiliser la valeur par défaut ». Dans "
                                  + "« Paramètres du programme », retire les lignes de Riot. Redémarre.";
                case "9003": return tete + "Secure Boot n'est pas activé." + Bios;
                case "9004":
                case "9006": return tete + "ta version de Windows est trop ancienne. Il faut au moins Windows 10 20H1. Installe tout ce que "
                                  + "propose Windows Update.";
                case "9005": return tete + "Vanguard a besoin de TPM 2.0, de Secure Boot et de l'intégrité de la mémoire. Si tu as appliqué "
                                  + "« Désactiver VBS » dans ONYX, fais « Rétablir » sur ce réglage. Sinon, active l'intégrité de la mémoire dans "
                                  + "Sécurité Windows > Sécurité de l'appareil > Isolation du noyau. Redémarre ensuite." + Bios;
                case "9051": return tete + "erreur interne de Vanguard. Redémarre le PC. Si elle revient, désinstalle Riot Vanguard puis "
                                  + "réinstalle-le en relançant le jeu.";
                case "9090": return tete + "le TPM a été effacé ou s'est mal initialisé. Vérifie qu'il est activé, puis redémarre." + Bios;
                default: return "Je ne connais pas le code VAN " + n + ", et je préfère le dire que d'inventer une cause. Riot publie une page "
                              + "par code : cherche « VAN " + n + " » sur support.riotgames.com.";
            }
        }
    }
}
