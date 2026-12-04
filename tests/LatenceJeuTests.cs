using System.Collections.Generic;

namespace BTOptimizer.Tests
{
    /// <summary>
    /// Fonctions actives pendant la partie : QoS du jeu, équilibrage dynamique, profil NVIDIA
    /// (plan et journal), plafond du limiteur du pilote.
    /// </summary>
    internal static class LatenceJeuTests
    {
        public static void Tout()
        {
            Banc.Titre("Latence pendant la partie (QoS, équilibrage, profil NVIDIA)");

            // ---- QoS du jeu
            uint c, e;
            Banc.Verifie("géré par Windows (0/0) : à écrire", true, QosJeu.Cible(0, 0, out c, out e));
            Banc.Verifie("géré par Windows : HighQoS + timer honoré (5/0)", true, c == 5 && e == 0);
            Banc.Verifie("EcoQoS (1/1) : à écrire, l'état passe à 0", true, QosJeu.Cible(1, 1, out c, out e) && c == 5 && e == 0);
            Banc.Verifie("déjà 5/0 : rien à écrire", false, QosJeu.Cible(5, 0, out c, out e));
            Banc.Verifie("bit 0x2 inconnu : gardé tel quel", true,
                QosJeu.Cible(2, 2, out c, out e) && c == 7 && e == 2);
            Banc.Verifie("timer seul interdit, vitesse en EcoQoS : à écrire", true, QosJeu.Cible(5, 1, out c, out e) && e == 0);

            // ---- Équilibrage : pourcentage
            Banc.Verifie("1 s de processeur sur 2 s et 2 processeurs = 25 %", true,
                System.Math.Abs(Equilibrage.Pourcent(10000000, 20000000, 2) - 25.0) < 1e-9);
            Banc.Verifie("intervalle nul : 0 %", true, Equilibrage.Pourcent(100, 0, 8) == 0);

            // ---- Équilibrage : décision
            var s = new Equilibrage.Suivi();
            Banc.Verifie("premier relevé chaud : rien encore", true, Equilibrage.Decide(s, 9, Equilibrage.Normale) == Equilibrage.Action.Rien);
            Banc.Verifie("deuxième relevé chaud : baisser", true, Equilibrage.Decide(s, 9, Equilibrage.Normale) == Equilibrage.Action.Baisser);
            var pointe = new Equilibrage.Suivi();
            Equilibrage.Decide(pointe, 9, Equilibrage.Normale);
            Banc.Verifie("pointe isolée puis calme : rien", true, Equilibrage.Decide(pointe, 1, Equilibrage.Normale) == Equilibrage.Action.Rien);
            Banc.Verifie("pointe isolée : le compteur repart de zéro", true, Equilibrage.Decide(pointe, 9, Equilibrage.Normale) == Equilibrage.Action.Rien);
            var haute = new Equilibrage.Suivi();
            Equilibrage.Decide(haute, 50, 0x80);
            Banc.Verifie("priorité Haute : jamais baissée", true, Equilibrage.Decide(haute, 50, 0x80) == Equilibrage.Action.Rien);
            var dessus = new Equilibrage.Suivi();
            Equilibrage.Decide(dessus, 50, Equilibrage.AuDessus);
            Banc.Verifie("Au-dessus de la normale : baissable", true, Equilibrage.Decide(dessus, 50, Equilibrage.AuDessus) == Equilibrage.Action.Baisser);
            var b = new Equilibrage.Suivi { Baisse = true };
            for (int i = 0; i < Equilibrage.RelevesCalmes - 1; i++) Equilibrage.Decide(b, 0.5, Equilibrage.EnDessous);
            Banc.Verifie("baissé, calme 4 relevés : pas encore rendu", true, b.Calmes == Equilibrage.RelevesCalmes - 1);
            Banc.Verifie("baissé, 5e relevé calme : rendre", true, Equilibrage.Decide(b, 0.5, Equilibrage.EnDessous) == Equilibrage.Action.Rendre);
            var yoyo = new Equilibrage.Suivi { Baisse = true };
            for (int i = 0; i < 4; i++) Equilibrage.Decide(yoyo, 0.5, Equilibrage.EnDessous);
            Equilibrage.Decide(yoyo, 3, Equilibrage.EnDessous);
            Banc.Verifie("baissé, un relevé tiède : le compte des calmes repart", true, yoyo.Calmes == 0);
            Banc.Verifie("suivi null : rien", true, Equilibrage.Decide(null, 99, Equilibrage.Normale) == Equilibrage.Action.Rien);
            Banc.Verifie("Discord jamais baissé (casse ignorée)", true, Equilibrage.JamaisBaisse("Discord"));
            Banc.Verifie("nom vide jamais baissé", true, Equilibrage.JamaisBaisse(""));
            Banc.Verifie("SearchIndexer baissable", false, Equilibrage.JamaisBaisse("SearchIndexer"));

            // ---- Profil NVIDIA : plan
            List<KeyValuePair<uint, uint>> p = NvProfil.Plan(null, null, 0);
            Banc.Verifie("valeurs d'usine, sans plafond : mode faible latence seul", true,
                p.Count == 1 && p[0].Key == NvProfil.PrerenderId && p[0].Value == 1);
            Banc.Verifie("déjà en faible latence, sans plafond : rien", true, NvProfil.Plan(1, null, 0).Count == 0);
            Banc.Verifie("pré-rendu à 3 : ramené à 1", true, NvProfil.Plan(3, null, 0).Count == 1);
            p = NvProfil.Plan(1, 0, 141);
            Banc.Verifie("plafond 141, limiteur coupé : limiteur à 141", true,
                p.Count == 1 && p[0].Key == NvProfil.LimiteurId && p[0].Value == 141);
            Banc.Verifie("limiteur déjà plus bas (120) : laissé", true, NvProfil.Plan(1, 120, 141).Count == 0);
            Banc.Verifie("limiteur plus haut (200) : ramené à 141", true, NvProfil.Plan(1, 200, 141).Count == 1);

            // ---- Profil NVIDIA : journal
            var lignes = new List<NvProfil.Ligne>
            {
                new NvProfil.Ligne { Exe = "Overwatch.exe", Id = NvProfil.PrerenderId, Ancien = null, Nouveau = 1, ProfilCree = false },
                new NvProfil.Ligne { Exe = "a|b.exe", Id = NvProfil.LimiteurId, Ancien = 200, Nouveau = 141, ProfilCree = true }
            };
            List<NvProfil.Ligne> relu = NvProfil.Lit(NvProfil.Ecrit(lignes));
            Banc.Verifie("journal : aller-retour, deux lignes", true, relu.Count == 2);
            Banc.Verifie("journal : « non stocké » conservé", true, relu.Count == 2 && relu[0].Ancien == null && relu[0].Id == NvProfil.PrerenderId);
            Banc.Verifie("journal : ancienne valeur, profil créé, nom nettoyé", true,
                relu.Count == 2 && relu[1].Ancien == 200 && relu[1].Nouveau == 141 && relu[1].ProfilCree && relu[1].Exe == "ab.exe");
            Banc.Verifie("journal abîmé : lignes ignorées", true, NvProfil.Lit("x|zz|-|1|0\nOW.exe|7BA09E|-|1|2\n|7BA09E|-|1|0\r\nOW.exe|7BA09E|-|1|0\r\n").Count == 1);
            Banc.Verifie("déjà écrit (casse ignorée)", true, NvProfil.DejaEcrit(relu, "overwatch.EXE"));
            Banc.Verifie("pas encore écrit", false, NvProfil.DejaEcrit(relu, "FortniteClient-Win64-Shipping.exe"));

            // ---- Plafond du limiteur du pilote
            var ctx = new CoherenceFps.Contexte { HzEcran = 144, VSync = CoherenceFps.VSync.ForceOn, GSync = true, Reflex = false };
            Banc.Verifie("V-Sync forcé + G-SYNC sans Reflex, sans plafond : 141", true, CoherenceFps.PlafondPilote(ctx) == 141);
            ctx.Plafond = 200;
            Banc.Verifie("plafond du jeu trop haut : 141", true, CoherenceFps.PlafondPilote(ctx) == 141);
            ctx.Plafond = 120;
            Banc.Verifie("plafond du jeu déjà bas : rien", true, CoherenceFps.PlafondPilote(ctx) == 0);
            ctx.Plafond = 0; ctx.Reflex = true;
            Banc.Verifie("avec Reflex : rien (le pilote plafonne déjà)", true, CoherenceFps.PlafondPilote(ctx) == 0);
            ctx.Reflex = null; ctx.VSync = CoherenceFps.VSync.Application;
            Banc.Verifie("V-Sync laissé à l'application : rien", true, CoherenceFps.PlafondPilote(ctx) == 0);
            ctx.VSync = CoherenceFps.VSync.ForceOn; ctx.GSync = false;
            Banc.Verifie("sans G-SYNC : rien", true, CoherenceFps.PlafondPilote(ctx) == 0);
            Banc.Verifie("contexte absent : rien", true, CoherenceFps.PlafondPilote(null) == 0);

            // ---- Journal du Mode Jeu : la priorité « intouchée » survit à l'aller-retour
            var q = new List<Efficacite.Entree> { new Efficacite.Entree { Pid = 9, DebutTicks = 5, Nom = "jeu", Priorite = QosJeu.PrioriteIntouchee, Controle = 0, Etat = 0 } };
            List<Efficacite.Entree> qr = Efficacite.Lit(Efficacite.Ecrit(q));
            Banc.Verifie("entrée QoS : priorité −1 relue telle quelle", true, qr.Count == 1 && qr[0].Priorite == QosJeu.PrioriteIntouchee);
        }
    }
}
