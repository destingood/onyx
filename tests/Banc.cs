using System;

namespace BTOptimizer.Tests
{
    /// <summary>
    /// Le banc : compte les assertions et fixe le code de sortie.
    ///
    /// Volontairement minuscule. Un module d'analyse d'ONYX est écrit pour être PUR — même
    /// entrée, même sortie, aucune machine à interroger — et une fonction pure se vérifie avec
    /// une égalité. Le jour où il faudra des fixtures, des mocks et un runner, ce sera le signe
    /// qu'un module a cessé d'être pur, pas que ce banc est trop pauvre.
    /// </summary>
    internal static class Banc
    {
        private static int _ok, _ko;

        public static void Titre(string t)
        {
            Console.WriteLine();
            Console.WriteLine("=== " + t + " ===");
        }

        /// <summary>Une assertion. Le libellé décrit le COMPORTEMENT attendu, pas l'appel :
        /// c'est lui qu'on lira le jour où le test tombera.</summary>
        public static void Verifie(string quoi, bool attendu, bool obtenu)
        {
            if (attendu == obtenu) { _ok++; Console.WriteLine("  [OK]  " + quoi); }
            else
            {
                _ko++;
                Console.WriteLine("  [KO]  " + quoi + "   (attendu " + attendu
                    + ", obtenu " + obtenu + ")");
            }
        }

        public static void Egal(string quoi, int attendu, int obtenu) { Egal(quoi, attendu.ToString(), obtenu.ToString()); }

        public static void Egal(string quoi, string attendu, string obtenu)
        {
            if (string.Equals(attendu, obtenu, StringComparison.Ordinal))
            {
                _ok++;
                Console.WriteLine("  [OK]  " + quoi);
            }
            else
            {
                _ko++;
                Console.WriteLine("  [KO]  " + quoi);
                Console.WriteLine("           attendu : " + Montre(attendu));
                Console.WriteLine("           obtenu  : " + Montre(obtenu));
            }
        }

        private static string Montre(string s)
        {
            if (s == null) return "(null)";
            return "«" + s.Replace("\r", "\\r").Replace("\n", "\\n") + "»";
        }

        public static int Bilan()
        {
            Console.WriteLine();
            Console.WriteLine("  " + _ok + " OK, " + _ko + " KO");
            return _ko == 0 ? 0 : 1;
        }
    }

    internal static class Programme
    {
        private static int Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            // « -- reseau » : seul le test des vraies sources (Bons plans, Actus). Le banc par défaut reste hors ligne.
            if (Array.IndexOf(args, "reseau") >= 0)
            {
                OffresReseauTests.Tout();
                return Banc.Bilan();
            }
            // « -- site [adresse] » : réécrit les pages de marketing/site ; une adresse remplace l'ancienne partout.
            int site = Array.IndexOf(args, "site");
            if (site >= 0) return SitePages.Ecrit(site + 1 < args.Length ? args[site + 1] : null);
            // « -- site-textes fichier » : textes du site encore sans traduction anglaise.
            int textes = Array.IndexOf(args, "site-textes");
            if (textes >= 0) return SiteAnglais.Liste(args[textes + 1]);
            // « -- app-textes fichier » : textes de l'application encore sans traduction anglaise.
            int appli = Array.IndexOf(args, "app-textes");
            if (appli >= 0) return TextesAppli.Liste(args[appli + 1]);
            // « -- maquette fichier » : PC d'exemple de la page « Mon PC », montré dans un simple navigateur.
            int maquette = Array.IndexOf(args, "maquette");
            if (maquette >= 0) return MonPcTests.EcritDemo(args[maquette + 1]);
            // « -- cle-maj fichier » et « -- signe-maj installateur version » : voir docs/RELEASING.md.
            int cle = Array.IndexOf(args, "cle-maj");
            if (cle >= 0) return SigneMaj.Cree(cle + 1 < args.Length ? args[cle + 1] : null);
            int signe = Array.IndexOf(args, "signe-maj");
            if (signe >= 0) return SigneMaj.Signe(signe + 1 < args.Length ? args[signe + 1] : null, signe + 2 < args.Length ? args[signe + 2] : null);
            PilotesRefusesTests.Tout();
            LangueTests.Tout();
            JournalTechniqueTests.Tout();
            CanauxWindowsTests.Tout();
            RepartitionCoeursTests.Tout();
            FormatDiagnosticTests.Tout();
            InventaireServicesTests.Tout();
            AutoJeuTests.Tout();
            ChaineEntreeTests.Tout();
            PreuveTests.Tout();
            TopologieTests.Tout();
            ProfilJeuTests.Tout();
            CompetitionTests.Tout();
            CatalogueTests.Tout();
            CatalogueTests.Prereglages();
            PorteeWindowsTests.Tout();
            ValeursLuesTests.Tout();
            OutilsLibresTests.Tout();
            RangementApplisTests.Tout();
            RangementOutilsTests.Tout();
            VueReglagesTests.Tout();
            ConfigOutilsTests.Tout();
            DiskWalkTests.Tout();
            TypesFichiersTests.Tout();
            DoublonsTests.Tout();
            SuiviParalleleTests.Tout();
            ConstatsMaterielTests.Tout();
            SensibiliteTests.Tout();
            TailleFenetreTests.Tout();
            DpiReelTests.Tout();
            MouvementTests.Tout();
            MaquettePcTests.Tout();
            MonPcTests.Tout();
            ViseeTests.Tout();
            CodeProfilTests.Tout();
            CodeViseurTests.Tout();
            DemarrageWindowsTests.Tout();
            AccueilJeuTests.Tout();
            SurcouchesTests.Tout();
            RestesAppTests.Tout();
            BlocagesDisqueTests.Tout();
            TracesGuidesTests.Tout();
            LatenceWindowsTests.Tout();
            ConstatsJeuxTests.Tout();
            CodesErreurTests.Tout();
            ProblemesConnusTests.Tout();
            ShadersPrecompilesTests.Tout();
            ModeXboxTests.Tout();
            ModeAlimentationTests.Tout();
            IntegriteMemoireTests.Tout();
            ReflexJeuxTests.Tout();
            AnnoncePackTests.Tout();
            CoherenceFpsTests.Tout();
            LatenceReelleTests.Tout();
            EtatOrigineTests.Tout();
            MsiConditionnelTests.Tout();
            EfficaciteTests.Tout();
            LatenceJeuTests.Tout();
            ModePresentationTests.Tout();
            OffresTests.Tout();
            DealArtworkTests.Tout();
            ImagesTests.Tout();
            EcransSimplesTests.Tout();
            ChargementActusTests.Tout();
            MonetisationTests.Tout();
            OffreProTests.Tout();
            SiteTests.Tout();
            ReglagesAnnulesTests.Tout();
            ResumeHebdoTests.Tout();
            ParrainageTests.Tout();
            OffresSourcesTests.Tout();
            BoutiquesTests.Tout();
            ComparateurTests.Tout();
            BibliothequeTests.Tout();
            RetraitIaLocaleTests.Tout();
            CopiloteTexteTests.Tout();
            CopiloteReglagesTests.Tout();
            SauvegardesTests.Tout();
            DiscordImageTests.Tout();
            CachesApplisTests.Tout();
            SuiviTests.Tout();
            MajLogiqueTests.Tout();
            ActusTests.Tout();
            PagesBoutiqueTests.Tout();
            GrilleCartesTests.Tout();
            ChoixGpuTests.Tout();
            CoeurDedieTests.Tout();
            VeilleJeuTests.Tout();
            ModeJeuReglesTests.Tout();
            JournalJeuTests.Tout();
            ListeSouhaitsTests.Tout();
            ReglagesFortniteTests.Tout();
            ClipsTests.Tout();
            CaptureFondTests.Tout();
            RappelNettoyageTests.Tout();
            TriJeuxTests.Tout();
            TitresSteamTests.Tout();
            LogoXboxTests.Tout();
            EcritureSureTests.Tout();
            OffresMasqueesTests.Tout();
            LancementTests.Tout();
            EtiquettesJeuxTests.Tout();
            JeuxCompteSteamTests.Tout();
            ListeSouhaitsGogTests.Tout();
            ReglagesCyberpunkTests.Tout();
            ObjectifFpsTests.Tout();
            BilanJeuTests.Tout();
            ManetteTests.Tout();
            ReglagesCodTests.Tout();
            AffichageJeuTests.Tout();
            FermeLanceurTests.Tout();
            ResidusJeuxTests.Tout();
            AccueilSouhaitsTests.Tout();
            ExtensionsNavigateurTests.Tout();
            JeuxCompteGogTests.Tout();
            NotifWindowsTests.Tout();
            SuccesSteamTests.Tout();
            ClavierJeuTests.Tout();
            CompteurJeuTests.Tout();
            ExclusionsNettoyageTests.Tout();
            NotesJeuTests.Tout();
            VueJeuxTests.Tout();
            RaccourcisTests.Tout();
            ListeModeJeuTests.Tout();
            FenetresTests.Tout();
            FicheSteamTests.Tout();
            NotifCategoriesTests.Tout();
            PopulairesTests.Tout();
            CartePostaleTests.Tout();
            ServeursDiscordTests.Tout();
            FpsEtwTests.Tout();
            FicheAppliTests.Tout();
            AvisReglagesTests.Tout();
            PageDemarrageTests.Tout();
            RetourTests.Tout();
            SupportWindowsTests.Tout();
            ApplisWindowsTests.Tout();
            GardeMaterielTests.Tout();
            ProgressionTests.Tout();
            InterfaceWebTests.Tout();
            InterfaceWebPagesTests.Tout();
            CopiloteTests.Tout();
            EnJeuTests.Tout();
            LogoTests.Tout();
            MajEtatTests.Tout();
            MonAnneeTests.Tout();
            BilanAutoTests.Tout();
            return Banc.Bilan();
        }
    }
}
