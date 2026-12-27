using System;
using System.Linq;
using BTOptimizer;

namespace BTOptimizer.Tests
{
    /// <summary>Parrainage : le message à copier, et la remise fermée tant que Lucas ne l'a pas fixée.</summary>
    internal static class ParrainageTests
    {
        public static void Tout()
        {
            Banc.Titre("Parrainage");
            Func<OffrePro.Vente> vente = () => new OffrePro.Vente
            {
                OrganizationId = "11111111-2222-3333-4444-555555555555",
                YearlyUrl = "https://buy.polar.sh/polar_cl_an", LifetimeUrl = "https://buy.polar.sh/polar_cl_vie?theme=dark",
                ReferralCode = "AMIONYX", ReferralLabel = "10 %"
            };
            const string code = "AMI-7K3PQ9XH";
            Banc.Verifie("remise ouverte : vente, code et libellé présents", true, Parrainage.Ouvert(vente()));
            OffrePro.Vente v = vente(); v.ReferralLabel = null;
            Banc.Verifie("sans libellé : fermée", true, !Parrainage.Ouvert(v));
            v = vente(); v.ReferralCode = "a b&c=d";
            Banc.Verifie("code hors lettres et chiffres : fermée", true, !Parrainage.Ouvert(v));
            v = vente(); v.YearlyUrl = null;
            Banc.Verifie("vente fermée : remise fermée", true, !Parrainage.Ouvert(v) && !Parrainage.Ouvert(null));

            string ferme = Parrainage.Message(null, code);
            Banc.Verifie("fermée : le message donne l'adresse gratuite, sans remise ni code", true,
                ferme.Contains("https://" + CartePostale.Adresse) && !ferme.Contains("%") && !ferme.Contains(code) && !ferme.Contains("polar"));
            string ouvert = Parrainage.Message(vente(), code);
            Banc.Verifie("ouverte : remise et les deux liens", true, ouvert.Contains("10 %")
                && ouvert.Contains("https://buy.polar.sh/polar_cl_an?discount_code=AMIONYX&reference_id=" + code)
                && ouvert.Contains("https://buy.polar.sh/polar_cl_vie?theme=dark&discount_code=AMIONYX&reference_id=" + code));
            Banc.Verifie("code abîmé : lien sans repère", true, !Parrainage.Message(vente(), "x&y=1").Contains("reference_id"));

            string n = Parrainage.NouveauCode(Enumerable.Range(0, 8).Select(i => (byte)(i * 31)).ToArray());
            Banc.Verifie("code tiré : valide, sans lettre ambiguë", true, Parrainage.CodeValide(n) && !n.Substring(4).Any(c => "01OIL".IndexOf(c) >= 0));
            Banc.Verifie("codes refusés", true, !Parrainage.CodeValide(null) && !Parrainage.CodeValide("AMI-") && !Parrainage.CodeValide("ami-7k3pq9xh"));
            string config = SiteTests.Lit("config/monetisation.json");
            Banc.Verifie("livré fermé : aucune remise décidée à la place de Lucas", true, config.Contains("\"referralCode\": null") && config.Contains("\"referralLabel\": null"));
        }
    }
}
