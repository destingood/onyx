import { Square, Volume2 } from "lucide-react";
import { useEffect, useLayoutEffect, useRef } from "react";
import { PillButton } from "@/components/ui/PillButton";
import type { CopilotMessage, Telemetrie } from "@/copilot/core/types";
import { enJeu } from "@/copilot/core/gameAware";
import { cn } from "@/lib/cn";
import { langue, t } from "@/lib/langue";
import { useCopilotePrefs } from "@/store/copilotPrefs";
import { conversationDe, useCopilote } from "@/store/copilotStore";
import { Bloc } from "./ActionCards";

const NIVEAUX = { direct: t("Direct, sans IA"), local: t("IA locale"), cloud: t("IA en ligne") } as const;
const duree = (ms: number) => (ms < 1000 ? t("{0} ms", ms) : t("{0} s", (ms / 1000).toLocaleString(langue, { maximumFractionDigits: 1 })));

/** Qui a répondu, en combien de temps, et ce que le fournisseur a compté. Rien d'estimé. */
export const ligneTelemetrie = (x: Telemetrie): string =>
  [NIVEAUX[x.niveau], x.moteur, duree(x.ms), x.jetons && t("{0} jetons lus, {1} écrits", x.jetons.entree.toLocaleString(langue), x.jetons.sortie.toLocaleString(langue))].filter(Boolean).join(" · ");

function Message({ m }: { m: CopilotMessage }) {
  const montre = useCopilotePrefs((s) => s.telemetrie);
  if (m.role === "joueur")
    return (
      <li className="ml-auto w-fit max-w-[85%] rounded-2xl rounded-br-md bg-accent/12 px-3.5 py-2.5 text-sm break-words whitespace-pre-wrap select-text">
        {m.blocs.map((b) => (b.type === "texte" ? b.texte : "")).join("")}
      </li>
    );
  return (
    <li className="space-y-2.5">
      {m.blocs.map((b, i) => (
        <Bloc key={b.type === "accord" ? b.demande.ticket : i} bloc={b} />
      ))}
      {m.telemetrie?.repli && <p className="text-xs text-alerte">{m.telemetrie.repli}</p>}
      {montre && m.telemetrie && <p className="text-[0.6875rem] text-discret tabular-nums">{ligneTelemetrie(m.telemetrie)}</p>}
    </li>
  );
}

/** Le fil suit la réponse, sauf si le joueur est remonté relire. */
export function Messages({ dernier, className }: { /** Seulement le dernier échange, dans la palette. */ dernier?: boolean; className?: string }) {
  const { etape, occupe, parle, tais, contexte } = useCopilote();
  const conv = useCopilote(conversationDe);
  const liste = useRef<HTMLDivElement>(null);
  const colle = useRef(true);
  const messages = dernier ? conv.messages.slice(-2) : conv.messages;
  const fini = conv.messages.at(-1);

  useLayoutEffect(() => {
    const l = liste.current;
    if (l && colle.current) l.scrollTop = l.scrollHeight;
  }, [conv.messages, etape]);
  useEffect(() => {
    colle.current = true;
  }, [conv.id, conv.messages.length]);

  return (
    <div
      ref={liste}
      onScroll={(e) => {
        const l = e.currentTarget;
        colle.current = l.scrollHeight - l.scrollTop - l.clientHeight < 48;
      }}
      className={cn("relative min-h-0 flex-1 overflow-y-auto", className)}
    >
      <ol className="space-y-4">
        {messages.map((m) => (
          <Message key={m.id} m={m} />
        ))}
      </ol>
      {occupe && etape && (
        <p className="mt-3 flex items-center gap-2 text-xs text-doux">
          <span aria-hidden="true" className={cn("size-1.5 rounded-full bg-accent", !enJeu(contexte) && "animate-pulse")} />
          {etape}
        </p>
      )}
      {parle && (
        <PillButton className="mt-3" onClick={tais}>
          <Volume2 className="size-3.5" aria-hidden="true" />
          {t("Couper la voix")}
          <Square className="size-3 fill-current" aria-hidden="true" />
        </PillButton>
      )}
      {/* Lu une fois, quand la réponse est complète : un lecteur d'écran n'épelle pas le flux. */}
      <p aria-live="polite" className="sr-only">
        {fini?.role === "nix" && !fini.flux ? fini.blocs.map((b) => (b.type === "texte" ? b.texte : b.type === "accord" ? t("Proposition à valider : {0}", b.demande.titre) : "")).join(" ") : ""}
      </p>
    </div>
  );
}
