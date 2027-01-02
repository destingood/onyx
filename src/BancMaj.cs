#if BTTEST
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace BTOptimizer
{
    /// <summary>
    /// Harnais : le vrai téléchargement d'ONYX, face à un serveur simulé (aucun accès réseau, rien n'est lancé).
    /// Le fichier d'essai est un bloc d'octets sans signification, effacé à la fin.
    /// </summary>
    internal static class BancMaj
    {
        private sealed class FauxServeur : HttpMessageHandler
        {
            public Func<int, HttpResponseMessage> Reponse; public int Appels;
            /// <summary>Premier octet demandé (en-tête Range) ; 0 pour le fichier entier.</summary>
            public long Debut;
            protected override HttpResponseMessage Send(HttpRequestMessage r, CancellationToken c)
            {
                Debut = 0;
                if (r.Headers.Range != null) foreach (RangeItemHeaderValue p in r.Headers.Range.Ranges) Debut = p.From ?? 0;
                return Reponse(++Appels);
            }
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken c) { return Task.FromResult(Send(r, c)); }
        }

        /// <summary>Flux qui déclenche un événement (pause, coupure) à un octet précis.</summary>
        private sealed class FluxPiege : MemoryStream
        {
            private readonly long _a; private Action _geste;
            public FluxPiege(byte[] b, long a, Action geste) : base(b) { _a = a; _geste = geste; }
            public override int Read(byte[] t, int o, int n)
            {
                if (_geste != null && Position >= _a) { Action g = _geste; _geste = null; g(); }
                return base.Read(t, o, n);
            }
            public override Task<int> ReadAsync(byte[] t, int o, int n, CancellationToken c)
            {
                int lu = Read(t, o, n);
                return c.IsCancellationRequested ? Task.FromCanceled<int>(c) : Task.FromResult(lu);
            }
        }

        private static HttpResponseMessage Piege(byte[] b, long a, Action geste) { return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new FluxPiege(b, a, geste)) }; }

        private static HttpResponseMessage Suite(byte[] b, long debut)
        {
            var c = new ByteArrayContent(b, (int)debut, b.Length - (int)debut);
            c.Headers.ContentRange = new ContentRangeHeaderValue(debut, b.Length - 1, b.Length);
            return new HttpResponseMessage(HttpStatusCode.PartialContent) { Content = c };
        }

        private static HttpResponseMessage Corps(byte[] b) { return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(b) }; }

        public static void Joue(ref int erreurs)
        {
            byte[] bon = new byte[3000000]; new Random(7).NextBytes(bon);
            byte[] faux = (byte[])bon.Clone(); faux[1234] ^= 1;
            string empreinte = Convert.ToHexString(SHA256.HashData(bon)).ToLowerInvariant();
            Func<string, Updater.Release> release = sha => new Updater.Release
            {
                Tag = "v99.98", Ver = new Version(99, 98), AssetName = "ONYX-essai-harnais.exe", Size = bon.Length, Sha256 = sha,
                AssetUrl = "https://github.com/essai/essai/releases/download/v99.98/ONYX-essai-harnais.exe"
            };
            var photos = new List<string>();
            int dernier = -1; bool recule = false, enJeu = false;
            Action<Dictionary<string, object>> avant = MajEtatMachine.Publie; Func<bool> jeuAvant = MajEtatMachine.EnJeu; Action<string> finAvant = MajEtatMachine.FinDePartie;
            string fichier = null; int fins = 0, ko = 0;
            Action<string, bool> verifie = (quoi, ok) => { if (ok) return; ko++; Console.WriteLine("  KO mise à jour : " + quoi); };
            Func<Updater.Release, bool, FauxServeur, string> lance = (rel, fond, serveur) =>
            {
                photos.Clear(); dernier = -1;
                Updater.TransportPourTest = () => serveur;
                string e, f = MajEtatMachine.TelechargeVersion(rel, fond, out e);
                return f == null ? "échec|" + MajEtatMachine.Etat()["state"] + "|" + MajEtatMachine.Etat()["errorCode"] : f;
            };
            MajEtatMachine.Publie = p =>
            {
                string s = (string)p["state"]; int pc = (int)p["percent"];
                if (photos.Count == 0 || photos[photos.Count - 1] != s) photos.Add(s);
                if (s == "downloading") { if (pc < dernier) recule = true; dernier = pc; }
            };
            MajEtatMachine.EnJeu = () => enJeu; MajEtatMachine.FinDePartie = v => fins++; MajEtatMachine.SansAttente = true;
            // Une vraie recherche lancée par une fenêtre du harnais peut encore tourner : le téléchargement d'essai serait refusé.
            for (var attente = Stopwatch.StartNew(); (string)MajEtatMachine.Etat()["state"] == "checking" && attente.ElapsedMilliseconds < 30000;) Thread.Sleep(50);
            try
            {
                string r = lance(release(null), false, new FauxServeur { Reponse = n => Corps(bon) });
                verifie("sans empreinte publiée, refus avant tout téléchargement (" + r + ")", r == "échec|error|empreinte");

                var s1 = new FauxServeur { Reponse = n => Corps(faux) };
                r = lance(release(empreinte), false, s1);
                verifie("un octet changé : fichier refusé, sans nouvel essai (" + r + ", " + s1.Appels + " appel(s))", r == "échec|error|empreinte" && s1.Appels == 1);

                var s2 = new FauxServeur { Reponse = n => { if (n < 3) throw new HttpRequestException("coupé"); return Corps(bon); } };
                fichier = lance(release(empreinte), false, s2);
                verifie("connexion coupée deux fois puis rétablie (" + fichier + ")", File.Exists(fichier) && s2.Appels == 3);
                verifie("étapes : " + string.Join(" ", photos), string.Join(" ", photos) == "downloading verifying ready");
                verifie("le pourcentage ne recule pas", !recule);
                verifie("100 % à l'arrivée", (int)MajEtatMachine.Etat()["percent"] == 100);

                Updater.Release rel;
                enJeu = true;
                verifie("installation refusée pendant une partie", MajEtatMachine.PourInstaller(out rel) == null && (string)MajEtatMachine.Etat()["state"] == "deferred-in-game");
                enJeu = false; MajEtatMachine.Regarde();
                verifie("annonce unique à la fin de la partie", fins == 1 && (string)MajEtatMachine.Etat()["state"] == "ready");

                File.Delete(fichier);
                r = lance(release(empreinte), false, new FauxServeur { Reponse = n => new HttpResponseMessage(HttpStatusCode.ProxyAuthenticationRequired) });
                verifie("proxy qui refuse (" + r + ")", r == "échec|error|proxy");
                r = lance(release(empreinte), true, new FauxServeur { Reponse = n => { throw new HttpRequestException("coupé"); } });
                verifie("échec en arrière-plan : discret (" + r + ")", r == "échec|available|");
                verifie("rien n'est lançable après un échec", MajEtatMachine.PourInstaller(out rel) == null);
                Updater.Release geante = release(empreinte); geante.Size = long.MaxValue / 8;
                r = lance(geante, false, new FauxServeur { Reponse = n => Corps(bon) });
                verifie("disque trop petit : refus avant téléchargement (" + r + ")", r == "échec|error|espace");

                PauseEtReprise(bon, release(empreinte), lance, verifie, () => recule);
                Manifestes(verifie);
            }
            catch (Exception ex) { ko++; Console.WriteLine("  KO mise à jour : " + ex); }
            finally
            {
                Updater.TransportPourTest = null; MajEtatMachine.SansAttente = false;
                MajEtatMachine.Publie = avant; MajEtatMachine.EnJeu = jeuAvant; MajEtatMachine.FinDePartie = finAvant; MajEtatMachine.Oublie();
                try { if (fichier != null && File.Exists(fichier)) File.Delete(fichier); } catch { }   // dossier temporaire
            }
            erreurs += ko;
            if (ko == 0) Console.WriteLine("  Mise à jour : téléchargement, contrôle, pause, reprise, retour arrière, report en jeu et pannes vérifiés.");
        }

        private static void PauseEtReprise(byte[] bon, Updater.Release rel, Func<Updater.Release, bool, FauxServeur, string> lance, Action<string, bool> verifie, Func<bool> recule)
        {
            Func<string, object> photo = c => MajEtatMachine.Etat()[c];
            var coupe = new FauxServeur { Reponse = n => Piege(bon, 1000000, MajEtatMachine.Pause) };
            string r = lance(rel, false, coupe);
            long recu = (long)photo("transferredBytes");
            verifie("pause : les octets reçus sont gardés (" + r + ", " + recu + ")", r == "échec|paused|" && recu >= 1000000 && recu < bon.Length);
            verifie("rien n'est installable en pause", MajEtatMachine.PourInstaller(out Updater.Release _) == null);
            verifie("l'arrière-plan ne relance pas un téléchargement mis en pause", lance(rel, true, new FauxServeur { Reponse = n => Corps(bon) }) == "échec|paused|");

            FauxServeur suite = null;
            suite = new FauxServeur { Reponse = n => Suite(bon, suite.Debut) };
            string f = lance(rel, false, suite);
            verifie("reprise à l'octet où elle s'était arrêtée (" + suite.Debut + ")", File.Exists(f) && suite.Debut == recu && new FileInfo(f).Length == bon.Length);
            verifie("le pourcentage ne recule pas à la reprise", !recule());
            File.Delete(f);

            lance(rel, false, new FauxServeur { Reponse = n => Piege(bon, 1000000, MajEtatMachine.Pause) });
            MajEtatMachine.Annule();
            verifie("annuler depuis la pause efface ce qui était reçu", (string)photo("state") == "available" && Updater.DejaRecu(rel) == 0 && (long)photo("transferredBytes") == 0);

            FauxServeur reseau = null;
            reseau = new FauxServeur { Reponse = n => n == 1 ? Piege(bon, 2000000, () => { throw new IOException("coupé"); }) : Suite(bon, reseau.Debut) };
            f = lance(rel, false, reseau);
            verifie("coupure à 2 Mo : la suite seulement est redemandée (" + reseau.Debut + ")", File.Exists(f) && reseau.Appels == 2 && reseau.Debut >= 2000000);
            File.Delete(f);

            lance(rel, false, new FauxServeur { Reponse = n => Piege(bon, 1000000, MajEtatMachine.Pause) });
            f = lance(rel, false, new FauxServeur { Reponse = n => Corps(bon) });
            verifie("serveur sans reprise : fichier entier, toujours bon", File.Exists(f) && new FileInfo(f).Length == bon.Length);
            File.Delete(f);

            var avant = new Updater.Release { Tag = "v1.02", Ver = new Version(1, 2), AssetName = rel.AssetName, AssetUrl = rel.AssetUrl, Size = rel.Size, Sha256 = rel.Sha256 };
            f = lance(avant, false, new FauxServeur { Reponse = n => Corps(bon) });
            verifie("retour à la version précédente : signalé comme tel", File.Exists(f) && (bool)photo("rollback") && (string)photo("latestVersion") == "1.02");
            File.Delete(f);
            lance(avant, false, new FauxServeur { Reponse = n => Piege(bon, 1000000, MajEtatMachine.Annule) });
            verifie("retour annulé : l'ancienne version n'est pas proposée comme une nouveauté", (string)photo("state") == "idle" && !(bool)photo("rollback") && photo("latestVersion") == null);
        }

        private static void Manifestes(Action<string, bool> verifie)
        {
            Updater.Release m = Updater.ParseManifest("{\"version\":\"99.98\",\"url\":\"https://github.com/a/b.exe\",\"size\":18000000,\"fullBytes\":142000000,\"files\":37,\"pack\":{\"schemaVersion\":1},"
                + "\"previous\":{\"version\":\"1.02\",\"url\":\"https://github.com/a/c.exe\",\"sha256\":\"" + new string('a', 64) + "\"}}");
            verifie("manifeste : taille complète, fichiers, habillage et version précédente", m != null && m.Complet == 142000000 && m.Fichiers == 37 && m.Pack == "{\"schemaVersion\":1}" && m.Avant != null && m.Avant.Tag == "1.02");
            m = Updater.ParseManifest("{\"version\":\"99.98\",\"fullBytes\":-5,\"files\":\"beaucoup\",\"pack\":{\"x\":\"" + new string('x', 9000) + "\"}}");
            verifie("manifeste : chiffres absurdes et habillage trop long ignorés", m != null && m.Complet == null && m.Fichiers == null && m.Pack == null);

            Func<string, string, string> publiee = (tag, plus) => "{\"tag_name\":\"" + tag + "\"," + plus + "\"assets\":[{\"name\":\"release-pack.json\",\"browser_download_url\":\"https://github.com/a/release-pack.json\"},"
                + "{\"name\":\"ONYX-Setup-1.0.0.0.exe\",\"browser_download_url\":\"https://github.com/a/ONYX-Setup-1.0.0.0.exe\",\"size\":9,\"digest\":\"sha256:" + new string('a', 64) + "\"}]}";
            Updater.Release g = Updater.ParseRelease(publiee("v99.98", ""));
            verifie("release GitHub : habillage repéré à côté de l'installateur", g != null && g.UrlPack == "https://github.com/a/release-pack.json" && g.AssetName == "ONYX-Setup-1.0.0.0.exe");
            string liste = "[" + publiee("v16.40", "") + "," + publiee("v16.35", "\"prerelease\":true,") + "," + publiee("v16.34", "") + "," + publiee("v16.33", "") + "]";
            Updater.Release a = Updater.ParseReleaseAvant(liste, new Version(16, 36));
            verifie("version précédente dans la liste publiée", a != null && a.Tag == "v16.34");

            Updater.TransportPourTest = () => new FauxServeur { Reponse = n => Corps(System.Text.Encoding.UTF8.GetBytes("{\"schemaVersion\":1}")) };
            verifie("habillage lu", Updater.LitPack(g) == "{\"schemaVersion\":1}");
            Updater.TransportPourTest = () => new FauxServeur { Reponse = n => Corps(new byte[9000]) };
            verifie("habillage trop long : ignoré", Updater.LitPack(g) == null);
            g.UrlPack = "http://github.com/a/release-pack.json";
            verifie("habillage sans HTTPS : ignoré", Updater.LitPack(g) == null);

            string pack = "{\"media\":{\"heroPosterUrl\":\"https://github.com/a/p.webp\",\"heroVideoUrl\":\"https://ailleurs.example/v.webm\"}}", type;
            Updater.TransportPourTest = () => new FauxServeur { Reponse = n => Corps(new byte[2000]) };
            verifie("média de l'habillage servi par ONYX", Updater.LitMedia(pack, "heroPosterUrl", out type) != null && type == "image/webp");
            verifie("média d'un autre site : ignoré", Updater.LitMedia(pack, "heroVideoUrl", out type) == null);
            Updater.TransportPourTest = () => new FauxServeur { Reponse = n => Corps(new byte[3000000]) };
            verifie("média trop lourd : ignoré", Updater.LitMedia(pack, "heroPosterUrl", out type) == null);
        }
    }
}
#endif
