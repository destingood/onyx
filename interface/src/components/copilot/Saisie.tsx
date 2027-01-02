import { ArrowUp, ImagePlus, Mic, Square } from "lucide-react";
import { type ClipboardEvent, type DragEvent, useRef, useState } from "react";
import { Switch } from "@/components/ui/Switch";
import { enJeu } from "@/copilot/core/gameAware";
import { trajet } from "@/copilot/core/tierRouter";
import { type Capture, imageDe, prepare } from "@/copilot/io/ScreenshotAnalyzer";
import { type Dictee, dicte, type PanneVoix } from "@/copilot/io/VoiceAdapter";
import { cn } from "@/lib/cn";
import { t } from "@/lib/langue";
import { useCopilote } from "@/store/copilotStore";
import { Croix } from "./ActionCards";

const PANNES: Record<PanneVoix, string> = {
  accord: t("Windows refuse le micro ou la dictée à ONYX. Ça se règle dans Paramètres, Confidentialité, Voix et Microphone."),
  micro: t("Aucun micro n'est utilisable."),
  langue: t("La dictée de Windows n'est pas installée dans cette langue."),
  silence: t("Je n'ai rien entendu. Garde le bouton enfoncé pendant que tu parles."),
  panne: t("La dictée s'est arrêtée. Réessaie, ou écris ta question."),
};
const bouton = "grid size-9 shrink-0 place-items-center rounded-full transition-colors duration-200 disabled:opacity-45";

export function Saisie({ autoFocus }: { autoFocus?: boolean }) {
  const { etat, contexte, occupe, demande, stop } = useCopilote();
  const [texte, setTexte] = useState("");
  const [capture, setCapture] = useState<Capture | null>(null);
  const [accord, setAccord] = useState(false);
  const [souci, setSouci] = useState<string | null>(null);
  const [ecoute, setEcoute] = useState(false);
  const fichier = useRef<HTMLInputElement>(null);
  const dictee = useRef<{ tenu: boolean; en: Dictee | null }>({ tenu: false, en: null });

  // L'IA en ligne qui lirait cette capture, ou null : l'accord se demande à chaque image.
  const pret = (id: string) => etat?.moteurs.find((m) => m.id === id)?.pret ?? false;
  const niveaux = etat ? trajet({ mode: etat.mode, localPret: Boolean(etat.modeleLocal) && pret(etat.moteurLocal), cloudPret: Boolean(etat.modeleCloud) && pret(etat.moteurCloud) }, contexte).niveaux : [];
  const enLigne = niveaux.includes("cloud") ? etat?.moteurs.find((m) => m.id === etat.moteurCloud && !m.local) : undefined;
  const seulementEnLigne = Boolean(enLigne) && !niveaux.includes("local");

  const joins = async (f: File | null) => {
    if (!f) return;
    setSouci(null);
    setAccord(false);
    try {
      setCapture(await prepare(f));
    } catch (e) {
      setSouci(e instanceof Error ? e.message : t("Image impossible à préparer sur ce PC."));
    }
  };
  const envoie = () => {
    const question = texte.trim() || (capture ? t("Que montre cette capture ?") : "");
    if (!question || occupe) return;
    if (capture && seulementEnLigne && !accord) return setSouci(t("Accepte l'envoi de la capture, ou retire-la."));
    void demande(question, capture ? { image: capture, cloud: accord } : undefined);
    setTexte("");
    setCapture(null);
    setAccord(false);
    setSouci(null);
  };

  const presse = () => {
    if (dictee.current.tenu || occupe) return;
    dictee.current = { tenu: true, en: null };
    setSouci(null);
    setEcoute(true);
    const avant = texte.trim();
    const ajoute = (s: string) => setTexte([avant, s].filter(Boolean).join(" "));
    void dicte({
      texte: ajoute,
      fin: (s, panne) => {
        dictee.current = { tenu: false, en: null };
        setEcoute(false);
        if (s) ajoute(s);
        else if (panne) setSouci(PANNES[panne]);
      },
    }).then((d) => {
      // Relâché avant que Windows n'ouvre le micro : il se referme tout de suite.
      if (dictee.current.tenu) dictee.current.en = d;
      else d.arrete();
    });
  };
  const relache = () => {
    if (!dictee.current.tenu) return;
    dictee.current.tenu = false;
    dictee.current.en?.arrete();
  };

  return (
    <form
      onSubmit={(e) => {
        e.preventDefault();
        envoie();
      }}
      onDragOver={(e) => e.preventDefault()}
      onDrop={(e: DragEvent) => {
        e.preventDefault();
        void joins(imageDe(e.dataTransfer));
      }}
      className="shrink-0"
    >
      {capture && (
        <div className="mb-2 flex items-center gap-3 rounded-xl bg-tuile p-2.5">
          <img src={`data:${capture.type};base64,${capture.donnees}`} alt={t("Capture jointe")} className="h-12 w-20 shrink-0 rounded-md object-cover" />
          <div className="min-w-0 flex-1 text-xs text-doux">
            <p className="tabular-nums">{t("{0} × {1}, {2} Ko, réduite sur ce PC", capture.largeur, capture.hauteur, Math.ceil(capture.octets / 1024))}</p>
            {enLigne && <p className="mt-1 text-alerte">{t("J'accepte de l'envoyer à {0}. Vérifie qu'elle ne montre rien de privé.", enLigne.nom)}</p>}
          </div>
          {enLigne && <Switch label={t("Envoyer cette capture à {0}", enLigne.nom)} checked={accord} onChange={setAccord} />}
          <Croix label={t("Retirer la capture")} onClick={() => setCapture(null)} />
        </div>
      )}
      {souci && (
        <p role="alert" className="mb-2 text-xs text-alerte">
          {souci}
        </p>
      )}
      <div className={cn("flex items-end gap-1.5 rounded-2xl border bg-tuile p-1.5 transition-colors focus-within:border-accent/45", ecoute ? "border-accent/60" : "border-texte/[0.09]")}>
        <textarea
          autoFocus={autoFocus}
          rows={1}
          value={texte}
          maxLength={2000}
          aria-label={t("Ta question à NIX")}
          placeholder={ecoute ? t("Je t'écoute…") : enJeu(contexte) ? t("En partie : réponse en deux lignes") : t("Demande à NIX, ou colle une capture")}
          onChange={(e) => setTexte(e.target.value)}
          onPaste={(e: ClipboardEvent) => {
            const f = imageDe(e.clipboardData);
            if (!f) return;
            e.preventDefault();
            void joins(f);
          }}
          onKeyDown={(e) => {
            if (e.key !== "Enter" || e.shiftKey || e.nativeEvent.isComposing) return;
            e.preventDefault();
            envoie();
          }}
          className="field-sizing-content max-h-32 min-h-9 min-w-0 flex-1 resize-none bg-transparent px-2.5 py-2 text-sm leading-5 outline-none placeholder:text-discret"
        />
        <input ref={fichier} type="file" accept="image/png,image/jpeg,image/webp,image/bmp" hidden onChange={(e) => {
          void joins(e.target.files?.[0] ?? null);
          e.target.value = "";
        }} />
        <button type="button" title={t("Joindre une capture")} aria-label={t("Joindre une capture")} onClick={() => fichier.current?.click()} className={cn(bouton, "text-doux hover:bg-fond/60 hover:text-texte")}>
          <ImagePlus className="size-4" aria-hidden="true" />
        </button>
        {etat?.micro && (
          <button
            type="button"
            title={t("Maintenir pour parler")}
            aria-label={t("Maintenir pour parler")}
            aria-pressed={ecoute}
            onPointerDown={(e) => {
              e.currentTarget.setPointerCapture(e.pointerId);
              presse();
            }}
            onPointerUp={relache}
            onPointerCancel={relache}
            onKeyDown={(e) => e.key === " " && !e.repeat && (e.preventDefault(), presse())}
            onKeyUp={(e) => e.key === " " && relache()}
            onBlur={relache}
            className={cn(bouton, ecoute ? "bg-accent text-encre" : "text-doux hover:bg-fond/60 hover:text-texte")}
          >
            <Mic className="size-4" aria-hidden="true" />
          </button>
        )}
        {occupe ? (
          <button type="button" title={t("Arrêter")} aria-label={t("Arrêter")} onClick={stop} className={cn(bouton, "bg-fond/60 text-texte hover:bg-fond")}>
            <Square className="size-3.5 fill-current" aria-hidden="true" />
          </button>
        ) : (
          <button type="submit" title={t("Envoyer")} aria-label={t("Envoyer")} disabled={!texte.trim() && !capture} className={cn(bouton, "bg-accent text-encre hover:bg-accent-vif")}>
            <ArrowUp className="size-4" aria-hidden="true" />
          </button>
        )}
      </div>
    </form>
  );
}
