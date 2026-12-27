using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace BTOptimizer
{
    /// <summary>
    /// Constats matériels du diagnostic (logique pure, sans lecture machine). Chacun rend la phrase
    /// à afficher, ou null s'il n'y a rien d'honnête à dire. Aucun ne modifie quoi que ce soit.
    /// Sources et chiffres : docs/plan-optimisations-manquantes.md.
    /// </summary>
    internal static class ConstatsMateriel
    {
        /// <summary>
        /// Vitesse (MT/s) écrite dans la référence des barrettes, 0 si illisible. Windows ne
        /// rapporte que la vitesse JEDEC : une RAM vendue 6000 avec EXPO y apparaît à 5600, et un
        /// profil EXPO coupé (mise à jour du BIOS, par exemple) passait inaperçu.
        /// </summary>
        public static int VitesseAnnoncee(string reference)
        {
            if (string.IsNullOrWhiteSpace(reference)) return 0;
            string r = reference.Trim().ToUpperInvariant();
            Match m;
            int v = 0;
            if ((m = Regex.Match(r, @"^F[345]-(\d{4})")).Success) v = int.Parse(m.Groups[1].Value);                   // G.Skill
            else if ((m = Regex.Match(r, @"^KF(\d{3})C\d{2}")).Success) v = 10 * int.Parse(m.Groups[1].Value);        // Kingston Fury
            else if ((m = Regex.Match(r, @"^(?:CP|BL)\d+G(\d{2})C\d{2}")).Success) v = 100 * int.Parse(m.Groups[1].Value); // Crucial Pro, Ballistix
            else if ((m = Regex.Match(r, @"(\d{4})(?:HC|CL|C)\d{2}")).Success) v = int.Parse(m.Groups[1].Value);      // Corsair, TeamGroup…
            return v >= 1600 && v <= 10000 ? v : 0;
        }

        /// <summary>Une seule barrette = simple canal, à coup sûr. Deux barrettes dans les mauvais
        /// emplacements ne se lisent pas de façon fiable depuis Windows : on n'en dit rien.
        /// <paramref name="emplacements"/> à 0 = inconnu ; à 1, il n'y a rien à corriger.</summary>
        public static string SimpleCanal(int barrettes, int emplacements, bool portable)
        {
            if (barrettes != 1 || emplacements == 1) return null;
            return "Une seule barrette de RAM détectée : la mémoire tourne en simple canal. Dans les tests "
                 + "publiés, une seconde barrette identique rend de 0 à 20 % de FPS selon le jeu, surtout "
                 + "sur les creux (1 % low)."
                 + (portable ? " Sur un portable, vérifie d'abord qu'une partie de la mémoire n'est pas soudée." : "");
        }

        /// <summary>Barrettes de références ou de capacités différentes. Corsair ne valide la vitesse
        /// annoncée que pour les barrettes d'un même kit (« Can I mix CORSAIR memory kits? », lu le
        /// 27/12/2026). Deux kits de même référence ne se distinguent pas depuis Windows : rien n'en est dit.</summary>
        public static string KitsMelanges(IList<string> references, IList<long> capacites)
        {
            string refA = null, refB = null;
            if (references != null)
                foreach (string brute in references)
                {
                    string r = (brute ?? "").Trim();
                    if (!ReferenceLisible(r)) continue;
                    if (refA == null) refA = r;
                    else if (refB == null && !string.Equals(r, refA, StringComparison.OrdinalIgnoreCase)) refB = r;
                }
            bool tailles = false;
            if (capacites != null)
                for (int i = 1; i < capacites.Count; i++)
                    if (capacites[i] > 0 && capacites[0] > 0 && capacites[i] != capacites[0]) tailles = true;
            if (refB == null && !tailles) return null;
            return (refB != null ? "Barrettes de RAM de références différentes (" + refA + " et " + refB + ")"
                                 : "Barrettes de RAM de capacités différentes")
                 + " : leur vitesse annoncée n'est validée par le fabricant qu'au sein d'un même kit. Si tu as des plantages "
                 + "ou si XMP/EXPO refuse de s'activer, teste avec un seul kit. Si le PC est stable, il n'y a rien à changer.";
        }

        // Valeurs de remplissage laissées par certaines cartes mères à la place de la référence.
        private static bool ReferenceLisible(string r)
        {
            return r.Length > 0 && r.IndexOf("undefined", StringComparison.OrdinalIgnoreCase) < 0
                && r.IndexOf("unknown", StringComparison.OrdinalIgnoreCase) < 0
                && r.IndexOf("not specified", StringComparison.OrdinalIgnoreCase) < 0 && r.Trim('0').Length > 0;
        }

        // GeForce RTX 40 et 50 (4050 à 4090, 5050 à 5090, portables compris). Les cartes de station
        // de travail (RTX A4000, RTX 4000 Ada) ne sont volontairement pas reconnues.
        private static readonly Regex RtxGenImages = new Regex(@"\bRTX\s*[45]0[5-9]0\b", RegexOptions.IgnoreCase);

        /// <summary>Carte capable de génération d'images DLSS.</summary>
        public static bool CarteGenerationImages(string gpu)
        {
            return gpu != null && RtxGenImages.IsMatch(gpu);
        }

        /// <summary>La génération d'images DLSS exige la planification GPU matérielle (HAGS).
        /// <paramref name="hagsActif"/> null = état non lu : on n'affirme rien.</summary>
        public static string HagsManquant(string gpu, bool? hagsActif)
        {
            if (hagsActif != false || !CarteGenerationImages(gpu)) return null;
            return "Planification GPU matérielle (HAGS) désactivée : la génération d'images DLSS ne peut pas "
                 + "fonctionner sur ta " + gpu.Trim() + ". Active « HAGS » dans Optimisations (redémarrage requis).";
        }

        private static readonly Regex Ryzen = new Regex(@"Ryzen\s+\d\s+(?:PRO\s+)?(\d)\d(\d)\d([A-Z0-9]*)", RegexOptions.IgnoreCase);

        /// <summary>Ryzen 7000 ou 9000 d'architecture Zen 4 ou Zen 5. Les 7000 de portable
        /// recyclent d'anciennes puces : seul le troisième chiffre à 4 désigne un Zen 4
        /// (7840HS oui, 7735HS et 7520U non).</summary>
        public static bool RyzenZen4Ou5(string cpu)
        {
            if (cpu == null) return false;
            Match m = Ryzen.Match(cpu);
            if (!m.Success) return false;
            string serie = m.Groups[1].Value, suffixe = m.Groups[3].Value.ToUpperInvariant();
            if (serie == "9") return true;
            if (serie != "7") return false;
            bool bureau = suffixe == "" || suffixe == "X" || suffixe == "X3D" || suffixe == "F";
            return bureau || m.Groups[2].Value == "4";
        }

        // Windows 11 24H2. L'optimisation de prédiction de branche des Ryzen y est d'origine.
        private const int Build24H2 = 26100;
        // KB5041587 (27 août 2024, builds 22621.4112 et 22631.4112, page Microsoft) l'apporte à 22H2 et 23H2.
        private const int RevisionKb5041587 = 4112;

        /// <summary>Windows 11 sans l'optimisation des Ryzen 7000/9000. Windows 10 n'est pas
        /// signalé : y remédier demande de changer de système, pas une mise à jour.</summary>
        public static string WindowsEnRetard(string cpu, int build, int ubr)
        {
            if (build < 22000 || build >= Build24H2 || !RyzenZen4Ou5(cpu)) return null;
            if ((build == 22621 || build == 22631) && ubr >= RevisionKb5041587) return null;
            return "Ton Windows 11 n'a pas l'optimisation de prédiction de branche des Ryzen 7000/9000 "
                 + "(d'origine dans la version 24H2, ou apportée par la mise à jour KB5041587 sur 22H2/23H2). "
                 + "Les tests publiés relèvent jusqu'à 10 % de FPS environ. Mets Windows à jour.";
        }

        private static readonly Regex Bar1Total = new Regex(@"BAR1 Memory Usage\s+Total\s*:\s*(\d+)\s*MiB", RegexOptions.IgnoreCase);

        /// <summary>Taille de la fenêtre BAR1 dans « nvidia-smi -q -d MEMORY », en Mio. 256 =
        /// Resizable BAR coupé ; à peu près la VRAM = actif. null si absente.</summary>
        public static int? Bar1Mio(string sortieSmi)
        {
            if (sortieSmi == null) return null;
            Match m = Bar1Total.Match(sortieSmi);
            int v;
            return m.Success && int.TryParse(m.Groups[1].Value, out v) ? v : (int?)null;
        }

        // GeForce RTX 30, 40 et 50 : les seules NVIDIA qui prennent en charge Resizable BAR.
        private static readonly Regex RtxReBar = new Regex(@"\bRTX\s*[345]0[5-9]0\b", RegexOptions.IgnoreCase);

        /// <summary>Resizable BAR coupé sur une carte qui le prend en charge. Information
        /// seulement : le gain mesuré est faible, et négatif dans quelques jeux.</summary>
        public static string ReBarCoupe(string gpu, int? bar1Mio)
        {
            if (bar1Mio == null || bar1Mio > 256 || gpu == null || !RtxReBar.IsMatch(gpu)) return null;
            return "Resizable BAR est coupé sur ta " + gpu.Trim() + ". TechPowerUp mesure +2 à +4 % de FPS "
                 + "en moyenne en l'activant (22 jeux, RTX 30), avec quelques jeux en recul ; NVIDIA ne s'en "
                 + "sert que dans les jeux qu'il a validés. Il s'active dans le BIOS (Above 4G Decoding et "
                 + "Re-Size BAR Support), si la carte mère et le processeur le prennent en charge.";
        }

        private static readonly Regex LatencyTweak2 = new Regex(@"^\s*LatencyTweak2\s*=\s*(\d+)", RegexOptions.Multiline);

        /// <summary>Réglage Reflex de Fortnite (GameUserSettings.ini) : 0 coupé, 1 activé,
        /// 2 activé + boost. null si le fichier ou la clé manque.</summary>
        public static int? ReflexFortnite(string ini)
        {
            if (ini == null) return null;
            Match m = LatencyTweak2.Match(ini);
            int v;
            return m.Success && int.TryParse(m.Groups[1].Value, out v) ? v : (int?)null;
        }

        /// <summary>Reflex coupé dans Fortnite avec une carte NVIDIA.</summary>
        public static string ReflexCoupeFortnite(string gpu, int? valeur)
        {
            if (valeur != 0 || gpu == null || gpu.IndexOf("NVIDIA", System.StringComparison.OrdinalIgnoreCase) < 0) return null;
            return "NVIDIA Reflex est coupé dans Fortnite. Quand la carte graphique est saturée, il réduit "
                 + "nettement la latence (TechPowerUp : 82 → 35 ms dans Overwatch) ; sinon, il ne change "
                 + "presque rien. Active-le dans les réglages vidéo de Fortnite (option « NVIDIA Reflex »).";
        }

        // Ryzen de bureau 7000, 8000G/F et 9000. Les suffixes de portable (HS, HX, U) sont exclus :
        // leur BIOS vient du fabricant du portable, souvent sans AGESA récent.
        private static readonly Regex RyzenBureauAm5 = new Regex(@"Ryzen\s+\d\s+(?:PRO\s+)?[789]\d\d\d(X3D|X|F|GE|G)?\b", RegexOptions.IgnoreCase);

        /// <summary>Processeur de bureau sur socket AM5.</summary>
        public static bool RyzenAm5(string cpu)
        {
            return cpu != null && RyzenBureauAm5.IsMatch(cpu);
        }

        /// <summary>BIOS de plus d'un an sur AM5. L'AGESA ne se lit pas de façon fiable depuis
        /// Windows : seule la date du BIOS sert, et le seuil d'un an est un choix, pas une mesure.
        /// Conseil seulement : ONYX ne touche jamais au BIOS.</summary>
        public static string BiosAncienAm5(string cpu, System.DateTime? dateBios, System.DateTime maintenant)
        {
            if (dateBios == null || !RyzenAm5(cpu) || dateBios.Value.AddYears(1) >= maintenant) return null;
            return "BIOS du " + dateBios.Value.ToString("dd/MM/yyyy") + " sur une carte AM5 : AMD améliore "
                 + "régulièrement ses processeurs par le BIOS (AGESA), et des tests publiés relèvent quelques % "
                 + "de FPS après certaines mises à jour sur Ryzen 9000. Regarde la page support de ta carte "
                 + "mère. ONYX ne met jamais le BIOS à jour lui-même.";
        }

        // Ryzen 9 7900X3D, 7950X3D, 9900X3D, 9950X3D : V-Cache sur un seul des deux CCD. Une
        // variante au nom inconnu (suffixe après X3D) n'est pas reconnue : on n'extrapole pas.
        private static readonly Regex X3D2Ccd = new Regex(@"Ryzen\s+9\s+(?:PRO\s+)?[79]9[05]0X3D\b", RegexOptions.IgnoreCase);

        /// <summary>Carte dont l'âge du pilote compte : la première carte dédiée, sinon la première
        /// non virtuelle ; −1 si aucune. WMI liste souvent l'iGPU du processeur en premier (Ryzen
        /// 7000/9000) : son pilote, rarement mis à jour, faisait annoncer un « pilote GPU ancien »
        /// alors que celui de la carte du jeu était récent.</summary>
        public static int IndexCartePilote(System.Collections.Generic.IList<string> noms)
        {
            if (noms == null) return -1;
            int repli = -1;
            for (int i = 0; i < noms.Count; i++)
            {
                string low = (noms[i] ?? "").ToLowerInvariant();
                if (low.Length == 0 || low.Contains("microsoft") || low.Contains("basic") || low.Contains("parsec") || low.Contains("virtual")) continue;
                if (!ModeXbox.EstIntegree(noms[i])) return i;
                if (repli < 0) repli = i;
            }
            return repli;
        }

        /// <summary>Ryzen X3D à deux CCD, où le pilote AMD gare pendant un jeu le CCD sans V-Cache.</summary>
        public static bool X3DDeuxCcd(string cpu)
        {
            return cpu != null && X3D2Ccd.IsMatch(cpu);
        }

        /// <summary>Réglage qui empêche ce parcage (AMD recommande le plan Équilibré) : jamais coché
        /// d'office sur ces processeurs, toujours cochable à la main. Le déparquage de base
        /// (cpu_unpark_cores) n'y figure pas : AMD gare les cœurs dans le profil du mode Jeu, pas
        /// par la valeur de base, qui vaut d'ailleurs déjà 100 % par défaut sur certains PC.
        /// Les deux coupures de Game DVR y figurent : Windows reconnaît les jeux par la Game Bar,
        /// et des possesseurs de X3D rapportent qu'en couper la capture casse le parcage
        /// (sources secondaires, page AMD non retrouvée).</summary>
        public static readonly string[] ConflitsX3D = { "power_ultimate", "gamedvr_off", "gamedvr_policy_off" };

        /// <summary>
        /// Alerte du Gardien après un changement de pilote graphique : son installation recrée la clé du
        /// périphérique et efface les réglages d'interruptions. Une seule alerte par version de pilote ;
        /// <paramref name="versionVue"/> null = jamais contrôlé.
        /// </summary>
        public static string AlertePilote(string versionVue, string version, System.Collections.Generic.IList<string> perdus)
        {
            if (string.IsNullOrEmpty(version) || version == versionVue || perdus == null || perdus.Count == 0) return null;
            return "Contrôle après installation du pilote graphique : " + perdus.Count + " réglage(s) ONYX ne sont plus en place (« " + perdus[0] + " »"
                 + (perdus.Count > 1 ? "…" : "") + "). Diagnostic → « Ré-appliquer » les remet.";
        }

        /// <summary>
        /// Certificats Secure Boot de 2011 expirés (juin et octobre 2026) et remplaçants de 2023 absents, ou null.
        /// Le PC démarre quand même et reçoit les mises à jour normales, mais plus les nouvelles protections du
        /// démarrage : support.microsoft.com/kb/5062710. Valeurs UEFICA2023Status et UEFICA2023Error :
        /// support.microsoft.com/kb/5068202. Statut absent = Windows ne le dit pas, donc rien d'affirmé.
        /// </summary>
        public static string CertificatsDemarrage(bool secureBoot, string statut, long? erreur)
        {
            if (!secureBoot || string.IsNullOrEmpty(statut) || statut.Equals("Updated", StringComparison.OrdinalIgnoreCase)) return null;
            bool echec = erreur.HasValue && erreur.Value != 0;
            if (!echec && !statut.Equals("NotStarted", StringComparison.OrdinalIgnoreCase)) return null;
            return "Les certificats Secure Boot de 2023 ne sont pas installés"
                 + (echec ? " (Windows a échoué, erreur 0x" + erreur.Value.ToString("X8") + ")" : "")
                 + ". Ceux de 2011 ont expiré en 2026 : le PC démarre normalement, mais il ne reçoit plus les nouvelles protections "
                 + "du démarrage. Installe les mises à jour Windows, puis celle du BIOS si le fabricant en propose une. "
                 + "Ne désactive pas Secure Boot : certains anti-triche l'exigent. Aucun effet sur les FPS.";
        }

        /// <summary>Révision du microcode, 0 si illisible. « Update Revision » fait 8 octets sur Intel (révision
        /// dans le mot haut) et 4 sur AMD.</summary>
        public static long RevisionMicrocode(byte[] brut)
        {
            if (brut == null || brut.Length < 4) return 0;
            long haut = brut.Length >= 8 ? BitConverter.ToUInt32(brut, 4) : 0;
            return haut != 0 ? haut : BitConverter.ToUInt32(brut, 0);
        }

        /// <summary>
        /// Core de bureau de 13e ou 14e génération (B0671) sans le microcode 0x12F, ou null. Intel demande ce
        /// microcode ou plus récent et ses réglages par défaut : intel.com, article 000102331 (21/07/2026).
        /// Les portables HX et les modèles T (35 W) en sont exclus.
        /// </summary>
        public static string MicrocodeIntel(string cpu, string identifiant, byte[] revision)
        {
            if (cpu == null || identifiant == null || identifiant.IndexOf("Family 6 Model 183 Stepping 1", StringComparison.OrdinalIgnoreCase) < 0) return null;
            var m = System.Text.RegularExpressions.Regex.Match(cpu, @"\bi[579]-1[34]\d{3}(?!HX|T)[A-Z]{0,2}\b");
            long rev = RevisionMicrocode(revision);
            if (!m.Success || rev == 0 || rev >= 0x12F) return null;
            return "Ton " + m.Value + " tourne avec le microcode 0x" + rev.ToString("X") + ". Intel demande 0x12F ou plus récent, contre un défaut "
                 + "qui rend instables certains Core de 13e et 14e génération (plantages de jeux, écrans bleus). Mets à jour le BIOS de ta carte "
                 + "mère et garde les réglages Intel par défaut. En cas de plantages, Intel a prolongé la garantie de deux ans.";
        }

        /// <summary>Ce qui empêche le pilote AMD de garer le CCD sans V-Cache pendant un jeu.
        /// <paramref name="pilote"/> null = non lu ; <paramref name="planBloquant"/> = nom du plan
        /// actif s'il est Performances ultimes ou élevées, sinon null.</summary>
        public static string X3DSansParcage(string cpu, bool? pilote, string planBloquant, bool modeJeuCoupe, bool dvrCoupe)
        {
            if (!X3DDeuxCcd(cpu)) return null;
            var causes = new System.Collections.Generic.List<string>();
            if (pilote == false) causes.Add("le pilote AMD 3D V-Cache est absent (installe le pilote chipset AMD)");
            if (planBloquant != null) causes.Add("le plan « " + planBloquant + " » est actif (AMD recommande le plan Équilibré)");
            if (modeJeuCoupe) causes.Add("le mode Jeu de Windows est coupé");
            if (dvrCoupe) causes.Add("Game DVR est coupé par stratégie, ce qui peut empêcher la Game Bar de reconnaître les jeux (bouton « Rétablir » de « Désactiver Game DVR » dans Optimisations)");
            if (causes.Count == 0) return null;
            return "Ryzen X3D à deux CCD : le pilote AMD risque de ne pas réserver au jeu le CCD à V-Cache, car "
                 + string.Join(" ; ", causes) + ". Le jeu risque de s'étaler sur les deux CCD. "
                 + "Un profil de jeu ONYX en mode Automatique place déjà le jeu sur le CCD V-Cache.";
        }
    }
}
