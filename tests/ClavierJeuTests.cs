namespace BTOptimizer.Tests
{
    /// <summary>
    /// Vérifie <see cref="ClavierJeu"/> — touche Windows bloquée seulement jeu devant, relâchement
    /// fidèle à l'appui, raccourcis d'accessibilité coupés puis rendus bit pour bit.
    /// </summary>
    internal static class ClavierJeuTests
    {
        /// <summary>
        /// Réglages « touches rémanentes » et « touches filtres » : le raccourci seulement, tout de suite, et jamais
        /// la fonction. Microsoft : « disabling-shortcut-keys-in-games », ces fonctions servent à des joueurs.
        /// </summary>
        private static void RaccourcisDuProfil()
        {
            Banc.Titre("Raccourcis Maj : réglages durables");
            Banc.Egal("rémanentes par défaut : raccourci coupé", "506", ClavierJeu.ProfilSansRaccourci("510", 510));
            Banc.Egal("filtres par défaut : raccourci coupé", "122", ClavierJeu.ProfilSansRaccourci("126", 126));
            Banc.Egal("bascules par défaut : raccourci coupé", "58", ClavierJeu.ProfilSansRaccourci("62", 62));
            Banc.Egal("déjà coupé : rien ne change", "506", ClavierJeu.ProfilSansRaccourci("506", 510));
            Banc.Egal("fonction utilisée (bit 1) : elle reste active", "507", ClavierJeu.ProfilSansRaccourci("511", 510));
            Banc.Egal("valeur absente : défaut de Windows sans le raccourci", "506", ClavierJeu.ProfilSansRaccourci("", 510));
            Banc.Egal("valeur illisible : idem", "122", ClavierJeu.ProfilSansRaccourci("abc", 126));
            Banc.Verifie("relecture : 510 a son raccourci", false, ClavierJeu.ProfilRaccourciCoupe("510"));
            Banc.Verifie("relecture : 506 ne l'a plus", true, ClavierJeu.ProfilRaccourciCoupe("506"));
            Banc.Verifie("relecture : absent = raccourci actif, comme Windows", false, ClavierJeu.ProfilRaccourciCoupe(null));

            // Touches filtres activées : le seul cas où ces options retardent vraiment le clavier.
            string lent = ClavierJeu.ConstatFiltres(127, 1000, 0) ?? "";
            Banc.Verifie("filtres actives, 1000 ms : signalé avec la durée", true, lent.Contains("1000 ms") && lent.Contains("Touches filtres"));
            Banc.Verifie("filtres actives, rebond 500 ms : signalé", true, (ClavierJeu.ConstatFiltres(127, 0, 500) ?? "").Contains("500 ms"));
            Banc.Verifie("filtres inactives : rien à dire", true, ClavierJeu.ConstatFiltres(126, 1000, 0) == null);
            Banc.Verifie("filtres actives sans délai : rien à dire", true, ClavierJeu.ConstatFiltres(127, 0, 0) == null);
            Banc.Verifie("illisible : rien à dire", true, ClavierJeu.ConstatFiltres(null, 1000, 0) == null);

            string src = CatalogueTests.Source("Tweaks.cs") ?? "";
            foreach (string id in new[] { "sticky_keys_off", "filter_toggle_keys_off" })
            {
                string bloc = CatalogueTests.BlocDe(src, id);
                Banc.Verifie(id + " : agit sur la session, pas seulement sur le registre", true, bloc.Contains("ClavierJeu.CoupeDurablement("));
                Banc.Verifie(id + " : relu dans la session", true, bloc.Contains("ClavierJeu.CoupeEnPlace("));
            }
            Banc.Verifie("« Rétablir » remet aussi la session", true,
                (CatalogueTests.Source("EtatOrigineMachine.cs") ?? "").Contains("ClavierJeu.AligneSession()"));
            Banc.Verifie("diagnostic branché", true, (CatalogueTests.Source("Diagnostics.cs") ?? "").Contains("ClavierJeu.ConstatFiltresSession("));

            // Microsoft, « USB Selective Suspend » : un concentrateur ne dort que si tous ses appareils dorment.
            Banc.Verifie("veille USB : la limite est dite", true, CatalogueTests.BlocDe(src, "usb_device_power").Contains("tous ses appareils"));
        }

        public static void Tout()
        {
            RaccourcisDuProfil();

            Banc.Titre("Clavier pendant la partie");
            const int G = ClavierJeu.VkWinGauche, D = ClavierJeu.VkWinDroite;

            var f = new ClavierJeu.Filtre();
            Banc.Verifie("jeu devant : touche Windows avalée (appui et relâchement)", true, f.Bloque(G, false, false, true) && f.Bloque(G, true, false, true));
            Banc.Verifie("hors du jeu : touche Windows libre", false, f.Bloque(G, false, false, false) || f.Bloque(G, true, false, false));
            Banc.Verifie("autres touches jamais touchées", false, f.Bloque(0x41, false, false, true) || f.Bloque(0x10, false, false, true) || f.Bloque(0x09, false, false, true));
            Banc.Verifie("touche envoyée par un logiciel : laissée passer", false, f.Bloque(D, false, true, true) || f.Bloque(D, true, true, true));

            f = new ClavierJeu.Filtre();
            bool appui = f.Bloque(G, false, false, false);        // appuyée sur le bureau
            bool relache = f.Bloque(G, true, false, true);        // relâchée une fois le jeu devant
            Banc.Verifie("appui passé hors du jeu : relâchement passé aussi (sinon Windows la croit tenue)", false, appui || relache);
            f = new ClavierJeu.Filtre();
            appui = f.Bloque(G, false, false, true);              // appuyée en jeu
            relache = f.Bloque(G, true, false, false);            // relâchée après un Alt+Tab
            Banc.Verifie("appui avalé en jeu : relâchement avalé aussi", true, appui && relache);
            f = new ClavierJeu.Filtre();
            f.Bloque(G, false, false, true);
            Banc.Verifie("gauche et droite suivies séparément", false, f.Bloque(D, true, false, true));

            Banc.Verifie("jeu connu : son processus devant, avec ou sans .exe", true,
                ClavierJeu.JeuDevant("FortniteClient-Win64-Shipping", "FortniteClient-Win64-Shipping.exe", false)
                && ClavierJeu.JeuDevant("fortniteclient-win64-shipping.EXE", "FortniteClient-Win64-Shipping", false));
            Banc.Verifie("jeu connu : une autre fenêtre plein écran ne compte pas", false, ClavierJeu.JeuDevant("vlc", "FortniteClient-Win64-Shipping", true));
            Banc.Verifie("jeu inconnu : plein écran = jeu, fenêtré = non", true,
                ClavierJeu.JeuDevant("Cyberpunk2077", null, true) && !ClavierJeu.JeuDevant("Cyberpunk2077", null, false));
            Banc.Verifie("bureau, ONYX, menu Démarrer : jamais un jeu", false,
                ClavierJeu.JeuDevant("explorer", null, true) || ClavierJeu.JeuDevant("BTOptimizer", null, true)
                || ClavierJeu.JeuDevant("StartMenuExperienceHost", null, true) || ClavierJeu.JeuDevant("", null, true) || ClavierJeu.JeuDevant(null, "x", true));

            Banc.Egal("raccourci coupé, le reste gardé (510 → 506, valeur Windows par défaut)", "506", ClavierJeu.SansRaccourci(510).ToString());
            Banc.Egal("rendu : seul le bit du raccourci revient", "511", ClavierJeu.Rendu(507, 510).ToString());   // rémanentes activées entre-temps (bit 1)
            Banc.Egal("rendu : raccourci absent au départ, absent à la fin", "506", ClavierJeu.Rendu(506, 506).ToString());

            uint? r, fl;
            ClavierJeu.LitEtat(ClavierJeu.EcritEtat(510, 126), out r, out fl);
            Banc.Verifie("marqueur relu", true, r == 510 && fl == 126);
            ClavierJeu.LitEtat(ClavierJeu.EcritEtat(null, 126), out r, out fl);
            Banc.Verifie("marqueur partiel relu", true, r == null && fl == 126);
            ClavierJeu.LitEtat("remanentes=abc\nfiltres=-3\n=4\nxx", out r, out fl);
            Banc.Verifie("marqueur abîmé : rien", true, r == null && fl == null);
            ClavierJeu.LitEtat(null, out r, out fl);
            Banc.Verifie("pas de marqueur : rien", true, r == null && fl == null);

            ClavierJeu.Options o = ClavierJeu.LitOptions(null);
            Banc.Verifie("par défaut : touche Windows libre, raccourcis Maj coupés", true, !o.ToucheWindows && o.Raccourcis);
            o.ToucheWindows = true; o.Raccourcis = false;
            ClavierJeu.Options o2 = ClavierJeu.LitOptions(ClavierJeu.EcritOptions(o).Replace("\n", "\r\n"));
            Banc.Verifie("options relues (fins de ligne Windows comprises)", true, o2.ToucheWindows && !o2.Raccourcis);
        }
    }
}
