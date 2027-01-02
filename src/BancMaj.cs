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
            protected override HttpResponseMessage Send(HttpRequestMessage r, CancellationToken c) { return Reponse(++Appels); }
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken c) { return Task.FromResult(Reponse(++Appels)); }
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
            }
            catch (Exception ex) { ko++; Console.WriteLine("  KO mise à jour : " + ex); }
            finally
            {
                Updater.TransportPourTest = null; MajEtatMachine.SansAttente = false;
                MajEtatMachine.Publie = avant; MajEtatMachine.EnJeu = jeuAvant; MajEtatMachine.FinDePartie = finAvant; MajEtatMachine.Oublie();
                try { if (fichier != null && File.Exists(fichier)) File.Delete(fichier); } catch { }   // dossier temporaire
            }
            erreurs += ko;
            if (ko == 0) Console.WriteLine("  Mise à jour : téléchargement, contrôle, report en jeu et pannes vérifiés.");
        }
    }
}
#endif
