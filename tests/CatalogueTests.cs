using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace BTOptimizer.Tests
{
    /// <summary>
    /// Catalogue des réglages, lu dans le SOURCE (Tweaks.cs dépend du registre et ne se compile
    /// pas dans le banc) : identifiants uniques, et réglages sans gain mesuré annoncés comme tels.
    /// </summary>
    internal static class CatalogueTests
    {
        public static void Tout()
        {
            Banc.Titre("Catalogue des réglages");
            string src = Source();
            Banc.Verifie("src/Tweaks.cs trouvé", true, src != null);
            if (src == null) return;

            var vus = new HashSet<string>();
            var doublons = new List<string>();
            foreach (Match m in Regex.Matches(src, "\\bId = \"([^\"]+)\""))
                if (!vus.Add(m.Groups[1].Value)) doublons.Add(m.Groups[1].Value);
            Banc.Verifie("identifiants uniques" + (doublons.Count > 0 ? " (doublon : " + string.Join(", ", doublons) + ")" : ""),
                true, doublons.Count == 0);

            VenusDeGitHub(src);

            foreach (string id in new[] { "sysresp", "netthrottle", "tcp_bbr2" })
            {
                Match d = Regex.Match(src, "\\bId = \"" + id + "\"[\\s\\S]*?\\bDesc = \"((?:[^\"\\\\]|\\\\.)*)\"");
                Banc.Verifie(id + " : effet non démontré annoncé", true, d.Success && d.Groups[1].Value.Contains("non démontré"));
            }

            // Décision de Lucas du 24/11/2026 : l'état minimal du processeur à 100 % est coché par tous les
            // presets. Sur batterie, 5 % : un portable débranché ne chauffe pas pour rien.
            string min = BlocDe(src, "proc_min_100");
            Banc.Verifie("proc_min_100 : coché par Recommandé et eSport", true,
                min.Contains("Recommended = true") && min.Contains("Esport = true"));
            Banc.Verifie("proc_min_100 : 100 % sur secteur, 5 % sur batterie", true, min.Contains(", 100, 5)"));
            Banc.Verifie("proc_min_100 : ne s'annonce plus « jamais coché »", false, min.Contains("JAMAIS"));
            Banc.Verifie("proc_min_100 : coût annoncé, gain non démontré", true,
                min.Contains("non démontré") && min.Contains("chaleur"));
            string materiel = Source("Hardware.cs") ?? "";
            Banc.Verifie("mode Auto : seuls les C-States restent manuels", true,
                materiel.Contains("NeverAuto = { \"cpu_idle_disable\" };"));
            Banc.Verifie("mode Auto : proc_min_100 toujours écarté sur portable", true,
                Regex.IsMatch(materiel, @"if \(hw\.IsLaptop\)\s*\{\s*ids\.Remove\(""proc_min_100""\);"));

            // Décision de Lucas du 24/11/2026 : ce qui a marché sur son PC entre dans tous les presets.
            string msi = BlocDe(src, "audio_msi");
            Banc.Verifie("audio_msi : coché par Recommandé et eSport", true,
                msi.Contains("Recommended = true") && msi.Contains("Esport = true"));
            Banc.Verifie("audio_msi : risque de perte de son toujours annoncé", true,
                msi.Contains("Risque = Risque.Fonction") && msi.Contains("SANS SON"));
            Banc.Verifie("audio_msi : dit qu'il est vérifié sur un seul PC et comment revenir", true,
                msi.Contains("un seul PC") && msi.Contains("-revert ids=audio_msi"));
            Banc.Verifie("audio_msi : ne s'annonce plus hors des presets", false,
                msi.Contains("Ne prends ce réglage que si") || (Source("IrqTuning.cs") ?? "").Contains("Jamais dans un preset"));
            string mpo = BlocDe(src, "mpo_off");
            Banc.Verifie("mpo_off : dans aucun preset", false,
                mpo.Contains("Esport = true") || mpo.Contains("Recommended = true"));
            Banc.Verifie("mpo_off : effet sur la latence annoncé comme non tranché", true,
                mpo.Contains("Preuve = NiveauPreuve.NonMesure") && mpo.Contains("non tranché"));
            string coeur = BlocDe(src, "gpu_coeur_dedie");
            Banc.Verifie("gpu_coeur_dedie : coché par Recommandé et eSport, effet au redémarrage", true,
                coeur.Contains("Recommended = true") && coeur.Contains("Esport = true") && coeur.Contains("Reboot = true"));
            Banc.Verifie("gpu_coeur_dedie : gain de latence annoncé comme non mesuré", true,
                coeur.Contains("Preuve = NiveauPreuve.NonMesure") && coeur.Contains("non mesuré"));

            // Mesure du 25/11/2026 sur le PC de test : sans veille, la durée des interruptions n'a pas baissé,
            // le processeur est passé de 49 à 171 W et un cœur seul a calculé 9 % moins vite.
            string veille = BlocDe(src, "cpu_idle_disable");
            Banc.Verifie("cpu_idle_disable : ne promet plus une latence d'interruption minimale", false,
                veille.Contains("latence d'interruption minimale"));
            Banc.Verifie("cpu_idle_disable : gain annoncé comme non démontré, coût mesuré cité", true,
                veille.Contains("Preuve = NiveauPreuve.NonMesure") && veille.Contains("non démontré") && veille.Contains("171 W"));
            Banc.Verifie("cpu_idle_disable : toujours annoncé « jamais coché automatiquement »", true,
                veille.Contains("JAMAIS"));

            // Décision de Lucas du 26/11/2026 : le turbo reste en mode efficace (3), ONYX ne le passe plus
            // en agressif de lui-même. Mesure du jour sur le PC de test : d'agressif à efficace, la
            // fréquence au repos n'a pas bougé (96-97 % du maximum).
            foreach (string id in new[] { "cpu_boost_aggressive", "cpu_perf_boost_aggressive" })
            {
                string turbo = BlocDe(src, id);
                Banc.Verifie(id + " : dans aucun preset", false,
                    turbo.Contains("Esport = true") || turbo.Contains("Recommended = true"));
                Banc.Verifie(id + " : gain annoncé comme non démontré, à activer soi-même", true,
                    turbo.Contains("non démontré") && turbo.Contains("soi-même"));
                Banc.Verifie(id + " : « Rétablir » remet le mode efficace (3)", true, turbo.Contains(", 3, 3)"));
            }

            // 26/12/2026 : alimentation. Aucune mesure publiée en jeu, donc hors préréglages.
            string auChoixAlim = Regex.Match(Source("Hardware.cs") ?? "", @"AuChoix =\s*\{[^}]*\}").Value;
            foreach (string id in new[] { "power_mode_max", "nvme_veille_off", "sata_veille_off" })
            {
                string bloc = BlocDe(src, id);
                Banc.Verifie(id + " : rangé dans Alimentation, gain non mesuré", true,
                    bloc.Contains("Category = Cat.Alim") && bloc.Contains("Preuve = NiveauPreuve.NonMesure"));
                Banc.Verifie(id + " : dans aucun préréglage", true, bloc != "" && !bloc.Contains("Recommended = true")
                    && !bloc.Contains("Esport = true") && auChoixAlim.Contains("\"" + id + "\""));
                Banc.Verifie(id + " : relu et réversible", true, Regex.IsMatch(bloc, @"\bCheck\s*= ") && Regex.IsMatch(bloc, @"\bRevert\s*= "));
            }
            string modeMax = BlocDe(src, "power_mode_max");
            Banc.Verifie("power_mode_max : dit qu'il lui faut le plan Équilibré et ce qu'il fait à proc_min_100", true,
                modeMax.Contains("plan Équilibré") && modeMax.Contains("état minimal du processeur"));
            foreach (string id in new[] { "nvme_veille_off", "sata_veille_off" })
                Banc.Verifie(id + " : « Rétablir » remet la valeur d'usine du plan actif", true,
                    BlocDe(src, id).Contains("Sys.RestorePowerDefault("));

            // 25/12/2026 : préréglages « plus de FPS, moins de latence ».
            string profils = BlocDe(src, "profils_jeux_auto");
            Banc.Verifie("profils_jeux_auto : dans Recommandé et eSport", true,
                profils.Contains("Recommended = true") && profils.Contains("Esport = true"));
            Banc.Verifie("profils_jeux_auto : gain non mesuré, annulation par Revert()", true,
                profils.Contains("Preuve = NiveauPreuve.NonMesure") && profils.Contains("RevertRequis()"));
            string x3d = BlocDe(src, "x3d_plan_equilibre");
            Banc.Verifie("x3d_plan_equilibre : dans Recommandé et eSport, gain non mesuré", true,
                x3d.Contains("Recommended = true") && x3d.Contains("Esport = true") && x3d.Contains("Preuve = NiveauPreuve.NonMesure"));
            Banc.Verifie("x3d_plan_equilibre : au catalogue des seuls X3D à deux CCD", true,
                Regex.IsMatch(src, @"if \(X3DDeuxCcd\.Value\)\s*list\.Add\(new Tweak\s*\{\s*Id = ""x3d_plan_equilibre"""));
            Banc.Verifie("x3d_plan_equilibre : avant les réglages écrits dans le plan actif", true,
                src.IndexOf("\"x3d_plan_equilibre\"") > 0 && src.IndexOf("\"x3d_plan_equilibre\"") < src.IndexOf("Sys.SetPowerValue("));
            Banc.Verifie("Benchmark : pas de conflit avec le plan Équilibré du X3D", true,
                (Source("Hardware.cs") ?? "").Contains("ConstatsMateriel.ConflitsX3D"));
            Banc.Verifie("cpu_unpark_cores : « Rétablir » remet la valeur par défaut du plan, pas 10 % en dur", true,
                BlocDe(src, "cpu_unpark_cores").Contains("Sys.RestorePowerDefault("));
            foreach (string ecran in new[] { "Fps500Form.cs", "LatencyGuideForm.cs", "OverclockForm.cs" })
                Banc.Verifie(ecran + " : ne pousse plus Performances ultimes sur un X3D à deux CCD", true,
                    (Source(ecran) ?? "").Contains("Catalog.PlanEquilibreConseille"));

            // « Rétablir » du profil NVIDIA : valeur d'usine du mode d'alimentation = 5
            // (PREFERRED_PSTATE_DEFAULT = OPTIMAL_POWER, « Normal », NvApiDriverSettings.h), pas 0 (Adaptatif).
            string nv = Source("NvProfile.cs") ?? "";
            Banc.Verifie("profil NVIDIA Défaut : mode d'alimentation remis à 5 (usine)", true,
                Regex.IsMatch(nv, @"kind == Kind\.Defaut\) sb\.Append\(Setting\(""Power management mode"", IdPowerMode, PowerModeUsine\)\)")
                && nv.Contains("PowerModeUsine = 5;"));

            Surete(src);
        }

        /// <summary>Risque et preuve de chaque réglage, et filet contre une écriture non journalisée « Sûre ».</summary>
        private static void Surete(string src)
        {
            // Model.cs est compilé dans le banc : la règle « Sûr » se vérifie sur le vrai type.
            Banc.Verifie("Sûr : risque aucun + mesuré", true, new Tweak { Preuve = NiveauPreuve.Mesure }.Sur);
            Banc.Verifie("Sûr : risque aucun + sans objet", true, new Tweak { Preuve = NiveauPreuve.SansObjet }.Sur);
            Banc.Verifie("Sûr : non mesuré exclu", false, new Tweak().Sur);
            Banc.Verifie("Sûr : sécurité exclue", false, new Tweak { Risque = Risque.Securite, Preuve = NiveauPreuve.Mesure }.Sur);
            Banc.Verifie("Sûr : annulation non garantie exclue", false,
                new Tweak { Risque = Risque.AnnulationNonGarantie, Preuve = NiveauPreuve.Mesure }.Sur);

            foreach (string id in new[] { "spectre_off", "vbs_off" })
                Banc.Verifie(id + " : Risque.Securite", true, BlocDe(src, id).Contains("Risque = Risque.Securite"));
            Banc.Verifie("hpet_cleanup : annulation non garantie", true,
                BlocDe(src, "hpet_cleanup").Contains("Risque.AnnulationNonGarantie"));

            foreach (string id in new[] { "audio_msi", "windowed_flip", "frame_cap" })
                Banc.Verifie(id + " : gain mesuré", true, BlocDe(src, id).Contains("Preuve = NiveauPreuve.Mesure"));
            foreach (string id in new[] { "gpu_msi", "msi_usb", "msi_storage", "msi_network" })
            {
                Banc.Verifie(id + " : dépend du PC", true, BlocDe(src, id).Contains("Preuve = NiveauPreuve.DependDuPc"));
                // Sans journal, l'origine est inconnue : « Rétablir » ne doit pas supprimer la valeur du pilote.
                Banc.Verifie(id + " : Rétablir sans journal ne supprime rien", true,
                    BlocDe(src, id).Contains("Revert = () => { }") && !BlocDe(src, id).Contains("false, null)"));
            }
            foreach (string id in new[] { "timer_global", "distribuer_minuteurs", "irq_priorite_gpu", "w32ps", "fso_disable",
                                          "nagle", "netthrottle", "sysresp", "tcp_bbr2" })
                Banc.Verifie(id + " : non mesuré explicite", true, BlocDe(src, id).Contains("Preuve = NiveauPreuve.NonMesure"));

            // Règle posée en fin de Catalog.All() : Confidentialité et Souris sans enjeu de performance,
            // sans jamais écraser une preuve déjà posée.
            Banc.Verifie("fin de Catalog.All() : SansObjet pour Confidentialité et Souris", true,
                Regex.IsMatch(src, @"Cat\.Privacy[\s\S]{0,200}Cat\.Souris[\s\S]{0,200}NiveauPreuve\.SansObjet")
                && Regex.IsMatch(src, @"Preuve == NiveauPreuve\.NonMesure"));

            // Filet : tout bloc qui appelle Sys.Run/RunThrow, NvProfile., FrameCap. ou Native. porte un risque autre que Aucun.
            int vus = 0;
            foreach (var (id, bloc) in Blocs(src))
            {
                vus++;
                if (Regex.IsMatch(bloc, @"Sys\.Run(Throw)?\(|NvProfile\.|FrameCap\.|Native\."))
                    Banc.Verifie(id + " : écriture non journalisée hors « Sûr »", true,
                        Regex.IsMatch(bloc, @"Risque = Risque\.(Securite|Fonction|AnnulationNonGarantie)"));
            }
            Banc.Verifie("filet : 210 blocs lus", true, vus >= 210);

            ListeSure(src);
        }

        /// <summary>
        /// Liste « Sûr » figée : un réglage qui y entre ou en sort doit faire échouer le banc (décision
        /// à prendre exprès). Recalculée depuis le source comme Model.Sur : risque Aucun et preuve autre
        /// que NonMesure, avec la règle de fin de Catalog.All() (Confidentialité, Souris → SansObjet).
        /// </summary>
        private static void ListeSure(string src)
        {
            var sur = new List<string>();
            foreach (var (id, bloc) in Blocs(src))
            {
                Match r = Regex.Match(bloc, @"\bRisque = Risque\.(\w+)");
                if (r.Success && r.Groups[1].Value != "Aucun") continue;
                Match p = Regex.Match(bloc, @"\bPreuve = NiveauPreuve\.(\w+)");
                string preuve = p.Success ? p.Groups[1].Value : "NonMesure";
                Match c = Regex.Match(bloc, @"\bCategory = Cat\.(\w+)");
                if (preuve == "NonMesure" && c.Success && (c.Groups[1].Value == "Privacy" || c.Groups[1].Value == "Souris"))
                    preuve = "SansObjet";
                if (preuve != "NonMesure" && !AvisReglages.EstHorsAuto(id)) sur.Add(id);
            }
            sur.Sort(StringComparer.Ordinal);
            const string attendu = "advertising_id_off consumer_features_off etw_diagtrack_off explorer_ads_off feedback_off "
                + "filter_toggle_keys_off gpu_msi inking_personalization_off keyboard_delay lang_list_access_off "
                + "lockscreen_tips_off mouse_markc_curve msi_network msi_usb search_highlights_off search_history_off "
                + "sticky_keys_off suggested_content_off tailored_experiences_off telemetry_policy typing_insights_off "
                + "usb_device_power windowed_flip";
            Banc.Egal("liste « Sûr » figée (23 réglages)", attendu, string.Join(" ", sur));
        }

        /// <summary>Réglages repris de dépôts GitHub (winutil, Win11Debloat) le 25/12/2026.</summary>
        private static void VenusDeGitHub(string src)
        {
            var cles = new Dictionary<string, string[]>
            {
                { "notepad_ai_off", new[] { @"SOFTWARE\Policies\WindowsNotepad", "DisableAIFeatures" } },
                { "paint_ai_off", new[] { @"CurrentVersion\Policies\Paint", "PaintIa" } },
                { "click_to_do_off", new[] { @"Windows\WindowsAI", "DisableClickToDo" } },
                { "chrome_ia_off", new[] { "GenAiDefaultSettings", "GenAILocalFoundationalModelSettings" } },
                { "edge_allege", new[] { @"Policies\Microsoft\Edge", "EdgeAllege" } },
                { "brave_allege", new[] { @"Policies\BraveSoftware\Brave", "BraveAIChatEnabled" } },
                { "device_apps_off", new[] { @"Windows\Device Metadata", "PreventDeviceMetadataFromNetwork" } },
                { "logon_blur_off", new[] { "DisableAcrylicBackgroundOnLogon" } },
                { "verbose_status", new[] { "VerboseStatus" } },
                { "bsod_details", new[] { @"Control\CrashControl", "DisplayParameters" } },
                { "alttab_fenetres", new[] { "MultiTaskingAltTabFilter" } },
                { "explorer_type_dossier", new[] { "FolderType", "NotSpecified" } },
                { "explorer_sans_accueil", new[] { "System.IsPinnedToNameSpaceTree" } },
                { "taskbar_dernier_clic", new[] { "LastActiveClick" } },
                { "task_view_button_off", new[] { "ShowTaskViewButton" } },
            };
            foreach (var c in cles)
            {
                string bloc = BlocDe(src, c.Key);
                Banc.Verifie(c.Key + " : écrit la valeur documentée", true, bloc != "" && Array.TrueForAll(c.Value, bloc.Contains));
                Banc.Verifie(c.Key + " : dans aucun préréglage (décision de Lucas)", false,
                    bloc.Contains("Recommended = true") || bloc.Contains("Esport = true"));
                Banc.Verifie(c.Key + " : sauvegardé, relu et réversible", true, bloc.Contains("BackupKeys = ")
                    && Regex.IsMatch(bloc, @"\bCheck\s*= ") && Regex.IsMatch(bloc, @"\bRevert\s*= "));
            }
            // Le préréglage Benchmark part de TOUT le catalogue : il doit écarter ces réglages par leur nom.
            string mat = Source("Hardware.cs") ?? "";
            string auChoix = Regex.Match(mat, @"AuChoix =\s*\{[^}]*\}").Value;
            foreach (string id in cles.Keys)
                Banc.Verifie(id + " : hors du préréglage Benchmark", true, auChoix.Contains("\"" + id + "\""));
            Banc.Verifie("Benchmark : écarte les réglages au choix", true,
                mat.Substring(Math.Max(0, mat.IndexOf("BenchmarkIds(List<Tweak> all, HwProfile hw)", StringComparison.Ordinal)))
                   .Contains("foreach (string id in AuChoix) ids.Remove(id);"));
            // Obsolètes ou réservées aux comptes Entra (learn.microsoft.com/deployedge) : écrites pour rien.
            foreach (string morte in new[] { "CryptoWalletEnabled", "EdgeFollowEnabled", "GamerModeEnabled", "WebWidgetAllowed" })
                Banc.Verifie("Edge : stratégie sans effet écartée (" + morte + ")", false, src.Contains("\"" + morte + "\""));
            Banc.Verifie("edge_allege : dit la limite avec un compte Microsoft", true, BlocDe(src, "edge_allege").Contains("compte Microsoft"));
        }

        /// <summary>Un préréglage ne doit ni se contredire, ni baisser une protection, ni couper un lanceur de jeux.</summary>
        internal static void Prereglages()
        {
            string src = Source() ?? "", mat = Source("Hardware.cs") ?? "";
            string auChoix = Regex.Match(mat, @"AuChoix =\s*\{[^}]*\}").Value;
            string agressif = Regex.Match(mat, @"AggroExtras =\s*\{[^}]*\}").Value;
            Banc.Verifie("listes AuChoix et AggroExtras lisibles", true, auChoix != "" && agressif != "");

            foreach (string id in new[] { "ipv6_restore", "teredo_client", "store_auto_update_off", "wu_reboot_off",
                                          "driver_search_off", "low_disk_warning_off", "no_lock_screen", "clipboard_history_off" })
                Banc.Verifie(id + " : au choix, hors de Benchmark", true, auChoix.Contains("\"" + id + "\""));

            // Recommandé et eSport : rien que nos propres avis disent inutile, rien d'utile oublié (26/12/2026).
            string[] vides = { "nagle", "timer_global", "sysresp", "games_task", "mmcss_no_lazy", "w32ps", "dns_priority",
                               "paging_executive", "audio_proaudio_mmcss" };
            foreach (string id in vides)
                Banc.Verifie(id + " : avis « aucun effet montré »", true,
                    AvisReglages.De(id) != null && AvisReglages.De(id).Verdict == VerdictAvis.SansEffetMontre);
            foreach (var (id, bloc) in Blocs(src))
            {
                AvisReglage a = AvisReglages.De(id);
                if (a == null || (a.Verdict != VerdictAvis.SansEffetMontre && a.Verdict != VerdictAvis.PeutNuire)) continue;
                Banc.Verifie(id + " : sans effet montré, donc ni Recommandé ni eSport", false,
                    Regex.IsMatch(bloc, @"(Recommended|Esport) = (true|!)"));
            }
            Banc.Verifie("filtre de netteté : un goût, pas une performance", false,
                Regex.IsMatch(BlocDe(src, "nvidia_sharpen_old"), @"(Recommended|Esport) = true"));
            foreach (string id in new[] { "windowed_flip", "hpet_cleanup", "sticky_keys_off", "edge_startup_boost_off", "restart_apps_off", "do_bg_bandwidth" })
                Banc.Verifie(id + " : dans Recommandé et dans eSport", true,
                    BlocDe(src, id).Contains("Recommended = true") && BlocDe(src, id).Contains("Esport = true"));
            Banc.Verifie("w32ps : ne promet plus rien", true, BlocDe(src, "w32ps").Contains("même partage"));
            Banc.Verifie("rsc_off : plus de millisecondes promises", false, BlocDe(src, "rsc_off").Contains("quelques ms"));
            // Le contrôle avant tournoi ne réclame que ce que les préréglages de ce PC posent.
            string tournoi = Source("TournamentForm.cs") ?? "";
            Banc.Verifie("tournoi : ne réclame plus un réglage sans effet", false, tournoi.Contains("\"sysresp\""));
            Banc.Verifie("tournoi : suit les préréglages de ce PC", true, tournoi.Contains("keyIds.Contains(t.Id) && (t.Recommended || t.Esport)"));

            // Choix assumés pour un joueur (pilote maîtrisé, bande passante) : signalés, pas cachés.
            var admis = new HashSet<string> { "wu_driver_exclude", "do_bg_bandwidth" };
            var ecritures = new Dictionary<string, KeyValuePair<string, string>>();
            foreach (var (id, bloc) in Blocs(src))
            {
                bool choix = auChoix.Contains("\"" + id + "\"");
                if (choix)
                    Banc.Verifie(id + " : au choix, donc dans aucun préréglage", false, agressif.Contains("\"" + id + "\"")
                        || bloc.Contains("Recommended = true") || bloc.Contains("Esport = true"));
                if (choix || AvisReglages.EstHorsAuto(id) || id == "spectre_off" || id == "vbs_off") continue;

                if (bloc.Contains("Risque = Risque.Securite") && !admis.Contains(id))
                    Banc.Verifie(id + " : baisse une protection, donc hors des préréglages", true, false);

                // Deux réglages d'un même préréglage n'écrivent jamais deux valeurs différentes au même endroit.
                foreach (KeyValuePair<string, string> e in Ecritures(bloc))
                {
                    if (ecritures.TryGetValue(e.Key, out var autre) && autre.Value != e.Value)
                        Banc.Verifie(id + " contredit " + autre.Key + " sur " + e.Key, false, true);
                    else ecritures[e.Key] = new KeyValuePair<string, string>(id, e.Value);
                }
            }
            Banc.Verifie("écritures du catalogue comparées", true, ecritures.Count > 100);

            // Sans journal, « Rétablir » écrivait 1 : il coupait les tunnels d'un PC qui n'avait rien.
            Banc.Verifie("ipv6_restore : Rétablir ne coupe pas les tunnels d'un PC sain", true,
                BlocDe(src, "ipv6_restore").Contains("Revert = () => { }"));
            Banc.Verifie("llmnr_off : réduit une surface d'attaque, pas une protection", false,
                BlocDe(src, "llmnr_off").Contains("Risque.Securite"));
            Banc.Verifie("tcp_ctcp : plus de gain promis", false, Regex.IsMatch(BlocDe(src, "tcp_ctcp"), "plus rapide|plus réactifs"));
            Banc.Verifie("ipv6_tunnels_off : dit ce que perd le multijoueur Xbox", true, BlocDe(src, "ipv6_tunnels_off").Contains("Xbox"));
            Banc.Verifie("tcp_bbr2 : nomme Steam et Battle.net", true,
                BlocDe(src, "tcp_bbr2").Contains("Steam") && BlocDe(src, "tcp_bbr2").Contains("Battle.net"));

            string net = Source("NetAllFix.cs") ?? "";
            Banc.Verifie("réparation réseau : n'active plus BBR2", false, net.Contains("\"tcp_bbr2\""));
            Banc.Verifie("réparation réseau : annonce le résultat, pas la demande", false,
                net.Contains("sel.Count + ") || Regex.IsMatch(net, @"^\s*Engine\.Run\(", RegexOptions.Multiline));
            Banc.Verifie("restaurer une sauvegarde .reg : compte les échecs", true,
                (Source("Sys.cs") ?? "").Contains("fichier(s) importé(s), "));
            string boutique = Source("ShopFix.cs") ?? "";
            Banc.Verifie("réparation des boutiques : reconnaît BBR2 et remet CUBIC", true,
                boutique.Contains("items.Add(CheckBbr2());") && boutique.Contains("CongestionProviderIs(\"bbr2\")") && boutique.Contains("congestionprovider=cubic"));
        }

        /// <summary>Ce qu'un réglage écrit quand on l'applique : emplacement → valeur.</summary>
        private static Dictionary<string, string> Ecritures(string bloc)
        {
            var r = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            int a = bloc.IndexOf("Apply", StringComparison.Ordinal), z = bloc.IndexOf("Revert", StringComparison.Ordinal);
            if (a < 0 || z < a) return r;
            string applique = bloc.Substring(a, z - a);
            foreach (Match m in Regex.Matches(applique, @"Sys\.(Set|Del)(Machine|User)\((@""[^""]+""|\w+), ""([^""]*)""(?:, ([^,]+),)?"))
                r[m.Groups[2].Value + " " + m.Groups[3].Value.Replace("Tcpip6Key", "@\"SYSTEM\\CurrentControlSet\\Services\\Tcpip6\\Parameters\"")
                  + " " + m.Groups[4].Value] = m.Groups[1].Value == "Del" ? "(absente)" : m.Groups[5].Value;
            foreach (Match m in Regex.Matches(applique, @"netsh\.exe""\), ""([^""=]+(?:=[^""= ]+ )?\w+)=(\w+)"""))
                r["netsh " + m.Groups[1].Value] = m.Groups[2].Value;
            return r;
        }

        /// <summary>Texte d'un réglage : de « Id = "&lt;id&gt;" » jusqu'au « }); » suivant.</summary>
        internal static string BlocDe(string src, string id)
        {
            Match m = Regex.Match(src, "\\bId = \"" + Regex.Escape(id) + "\"[\\s\\S]*?\\}\\);");
            return m.Success ? m.Value : "";
        }

        private static IEnumerable<(string Id, string Bloc)> Blocs(string src)
        {
            foreach (Match m in Regex.Matches(src, "\\bId = \"([^\"]+)\"[\\s\\S]*?\\}\\);"))
                yield return (m.Groups[1].Value, m.Value);
        }

        internal static string Source(string nom = "Tweaks.cs")
        {
            string f = Chemin(nom);
            return f == null ? null : File.ReadAllText(f);
        }

        internal static string Chemin(string nom)
        {
            for (DirectoryInfo d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            {
                string f = Path.Combine(d.FullName, "src", nom);
                if (File.Exists(f)) return f;
            }
            return null;
        }
    }
}
