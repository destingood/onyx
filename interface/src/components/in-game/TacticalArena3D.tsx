import { AnimatePresence, motion, useReducedMotion } from "framer-motion";
import { Crosshair, GripVertical, MoveHorizontal } from "lucide-react";
import { Component, lazy, type ReactNode, Suspense, useCallback, useEffect, useRef, useState } from "react";
import type { PageEnJeu } from "@/data/pages";
import { DUREE_S, type Echauffement } from "@/hooks/useEchauffement";
import { cn } from "@/lib/cn";
import type { Apercu, Courbe } from "@/lib/filtre";
import { t } from "@/lib/langue";
import type { SonArene } from "@/lib/sonArene";
import type { Viseur } from "@/lib/viseur";
import { Arene2D } from "./Arene2D";
import { Telemetrie } from "./Telemetrie";
import { AMBIANCES, type Mesure, type Qualite, type SceneProps, type Touche } from "./types";
import { ViseurApercu } from "./ViseurApercu";

const Arene3D = lazy(() => import("./Arene3D"));

/** Une erreur WebGL ne doit pas emporter la page : l'arène repasse en 2D. */
class Garde extends Component<{ onEchec: () => void; children: ReactNode }, { casse: boolean }> {
  state = { casse: false };
  static getDerivedStateFromError() {
    return { casse: true };
  }
  componentDidCatch() {
    this.props.onEchec();
  }
  render() {
    return this.state.casse ? null : this.props.children;
  }
}

interface Marque {
  cle: number;
  px: number;
  py: number;
  texte: string;
  fort: boolean;
}

export interface ReglagesArene {
  qualite: Qualite;
  eveille: boolean;
  profil: string;
  viseur: Viseur | null;
  compteur: PageEnJeu["compteur"] | null;
  courbe: Courbe;
  apercu: Apercu;
  compare: boolean;
  son: SonArene | null;
}

interface Props extends ReglagesArene {
  echauffement: Echauffement;
  onEchec3D: () => void;
  onDebut: () => void;
}

export function TacticalArena3D({ qualite, eveille, profil, viseur, compteur, courbe, apercu, compare, son, echauffement, onEchec3D, onDebut }: Props) {
  const calme = Boolean(useReducedMotion());
  const [strafe, setStrafe] = useState(true);
  const [tir, setTir] = useState(true);
  const [mesure, setMesure] = useState<Mesure | null>(null);
  const [partage, setPartage] = useState(0.5);
  const [marques, setMarques] = useState<Marque[]>([]);
  const [dedans, setDedans] = useState(false);
  const cadre = useRef<HTMLDivElement>(null);
  const reticule = useRef<HTMLDivElement>(null);
  const bords = useRef<(HTMLSpanElement | null)[]>([]);
  const cle = useRef(0);
  const { exercice, cibles, restant, tire, suis, depuis } = echauffement;

  useEffect(() => setMesure(null), [qualite]);

  const marque = useCallback((px: number, py: number, texte: string, fort: boolean) => {
    const c = ++cle.current;
    setMarques((l) => [...l.slice(-5), { cle: c, px, py, texte, fort }]);
    setTimeout(() => setMarques((l) => l.filter((m) => m.cle !== c)), 650);
  }, []);

  const onTir = useCallback(
    ({ px, py, id, zone }: Touche) => {
      if (exercice === "suivi") return;
      const pan = (px / (cadre.current?.clientWidth || 1)) * 2 - 1;
      son?.tir();
      const ms = tire(id);
      if (ms !== null) marque(px, py, `HIT ${Math.round(ms)} ms`, true);
      else if (zone) marque(px, py, zone === "tete" ? t("TÊTE") : t("CORPS"), zone === "tete");
      if (ms !== null || zone) son?.touche(pan);
    },
    [exercice, marque, son, tire],
  );

  // Les pas allument le bord d'où vient le son. Écrit en direct : un état React redessinerait l'arène à chaque pas.
  const onPas = useCallback(
    (pan: number, force: number) => {
      if (!son) return;
      son.pas(pan, force);
      [Math.max(0, 0.5 - pan / 2), Math.max(0, 0.5 + pan / 2)].forEach((part, i) =>
        bords.current[i]?.animate([{ opacity: part * force }, { opacity: 0 }], { duration: 420, easing: "ease-out" }),
      );
    },
    [son],
  );

  // Sans 3D, rien ne marche vraiment : le rythme des pas suit l'aller-retour des silhouettes.
  const enDeuxD = qualite === "eco";
  useEffect(() => {
    if (!enDeuxD || !son || !eveille || !strafe || calme) return;
    let n = 0;
    const pas = setInterval(() => onPas(Math.sin(n++ * 1.2) * 0.8, 0.8), 430);
    return () => clearInterval(pas);
  }, [enDeuxD, son, eveille, strafe, calme, onPas]);

  const bouge = (e: React.PointerEvent<HTMLDivElement>) => {
    const r = e.currentTarget.getBoundingClientRect();
    if (reticule.current) reticule.current.style.transform = `translate(${e.clientX - r.left - 80}px, ${e.clientY - r.top - 80}px)`;
  };
  const sort = () => {
    setDedans(false);
    if (reticule.current) reticule.current.style.transform = "";
  };

  const glisse = (e: React.PointerEvent<HTMLDivElement>) => {
    if (!e.currentTarget.hasPointerCapture(e.pointerId) || !cadre.current) return;
    const r = cadre.current.getBoundingClientRect();
    setPartage(Math.min(0.96, Math.max(0.04, (e.clientX - r.left) / r.width)));
  };
  const cran = (e: React.KeyboardEvent) => {
    const d = e.key === "ArrowLeft" ? -0.04 : e.key === "ArrowRight" ? 0.04 : 0;
    if (!d) return;
    e.preventDefault();
    setPartage((p) => Math.min(0.96, Math.max(0.04, p + d)));
  };

  const scene: SceneProps = {
    eveille, calme, exercice, courbe, apercu, depuis, suis, onTir, onPas,
    strafe: strafe && !exercice,
    ambiance: AMBIANCES[profil] ?? AMBIANCES.defaut!,
    cibles: tir || exercice ? cibles : [],
    partage: compare ? partage : 0,
  };
  const plat = <Arene2D {...scene} />;

  return (
    <div
      ref={cadre}
      role="group"
      aria-label={t("Arène d'essai")}
      data-eveille={eveille}
      onPointerEnter={() => setDedans(true)}
      onPointerLeave={sort}
      onPointerMove={bouge}
      onPointerDown={onDebut}
      className={cn("relative h-[clamp(340px,46vh,380px)] overflow-hidden rounded-2xl border border-texte/10 bg-rail select-none", viseur && dedans ? "cursor-none" : "cursor-crosshair")}
    >
      {enDeuxD ? (
        plat
      ) : (
        <Garde key={qualite} onEchec={onEchec3D}>
          <Suspense fallback={plat}>
            <div className="absolute inset-0" data-arene="3d">
              <Arene3D {...scene} qualite={qualite} onMesure={setMesure} onPerdu={onEchec3D} />
            </div>
          </Suspense>
        </Garde>
      )}

      {["left-0 bg-linear-to-r", "right-0 bg-linear-to-l"].map((c, i) => (
        <span
          key={c}
          ref={(el) => {
            bords.current[i] = el;
          }}
          aria-hidden="true"
          className={cn("pointer-events-none absolute inset-y-6 w-16 rounded-full from-accent-vif/80 to-transparent opacity-0", c)}
        />
      ))}

      {viseur && (
        <div ref={reticule} className="pointer-events-none absolute top-0 left-0" style={dedans ? undefined : { top: "calc(50% - 80px)", left: "calc(50% - 80px)" }}>
          <ViseurApercu viseur={viseur} />
        </div>
      )}

      <AnimatePresence>
        {marques.map((m) => (
          <motion.span
            key={m.cle}
            initial={{ opacity: 0, y: 4, scale: 0.8 }}
            animate={{ opacity: 1, y: -18, scale: 1 }}
            exit={{ opacity: 0, y: -30 }}
            transition={{ duration: 0.22 }}
            style={{ left: m.px + 14, top: m.py - 10 }}
            className={cn("pointer-events-none absolute font-mono text-sm font-bold whitespace-nowrap [text-shadow:0_1px_4px_#000]", m.fort ? "text-accent-vif" : "text-texte")}
          >
            {m.texte}
          </motion.span>
        ))}
      </AnimatePresence>

      {compteur && <Telemetrie compteur={compteur} mesure={mesure} pause={!eveille} plat={enDeuxD} />}

      {compare && (
        <>
          <span className="pointer-events-none absolute top-3 rounded-full bg-black/70 px-2.5 py-1 text-xs font-semibold" style={{ right: `calc(${(1 - partage) * 100}% + 14px)` }}>
            {t("Avant")}
          </span>
          <span className="pointer-events-none absolute top-3 rounded-full bg-black/70 px-2.5 py-1 text-xs font-semibold text-accent-vif" style={{ left: `calc(${partage * 100}% + 14px)` }}>
            {t("Après")}
          </span>
          <div
            role="slider"
            tabIndex={0}
            aria-label={t("Limite entre avant et après")}
            aria-valuemin={0}
            aria-valuemax={100}
            aria-valuenow={Math.round(partage * 100)}
            onKeyDown={cran}
            onPointerDown={(e) => {
              e.stopPropagation();
              e.currentTarget.setPointerCapture(e.pointerId);
            }}
            onPointerMove={glisse}
            className="absolute inset-y-0 w-8 -translate-x-1/2 cursor-ew-resize touch-none"
            style={{ left: `${partage * 100}%` }}
          >
            <span aria-hidden="true" className="absolute inset-y-0 left-1/2 w-0.5 -translate-x-1/2 bg-accent-vif" />
            <span aria-hidden="true" className="absolute top-1/2 left-1/2 grid size-8 -translate-1/2 place-items-center rounded-full bg-accent-vif text-encre">
              <GripVertical className="size-4" />
            </span>
          </div>
        </>
      )}

      {exercice && (
        <div className="pointer-events-none absolute inset-x-0 bottom-0 h-1 bg-black/50" aria-hidden="true">
          <motion.div className="h-full origin-left bg-accent-vif" initial={{ scaleX: 1 }} animate={{ scaleX: restant / DUREE_S }} transition={{ duration: 1, ease: "linear" }} />
        </div>
      )}

      <div className="absolute bottom-3 left-1/2 flex -translate-x-1/2 items-center gap-1 rounded-full border border-texte/10 bg-black/75 p-1 text-xs font-semibold whitespace-nowrap" onPointerDown={(e) => e.stopPropagation()}>
        {exercice ? (
          <>
            <span className="px-3 font-mono tabular-nums" role="timer">
              {t("{0} s", restant)}
            </span>
            <button type="button" onClick={echauffement.arrete} className="h-7 rounded-full bg-tuile px-3 hover:text-accent">
              {t("Arrêter")}
            </button>
          </>
        ) : (
          <>
            <span className="flex items-center gap-2 px-3 text-[0.6875rem] tracking-wide text-doux uppercase">
              <span aria-hidden="true" className={cn("size-1.5 rounded-full", eveille ? "bg-ok" : "bg-discret")} />
              {eveille ? t("Aperçu en direct") : t("Aperçu en pause")}
            </span>
            {[
              { on: tir, set: setTir, label: t("Tester le tir"), icon: Crosshair },
              { on: strafe, set: setStrafe, label: "Strafe", icon: MoveHorizontal },
            ].map(({ on, set, label, icon: Icon }) => (
              <button
                key={label}
                type="button"
                aria-pressed={on}
                onClick={() => set(!on)}
                className={cn("inline-flex h-7 items-center gap-1.5 rounded-full px-3 transition-colors", on ? "bg-accent/20 text-accent-vif" : "text-doux hover:text-texte")}
              >
                <Icon className="size-3.5" aria-hidden="true" />
                {label}
              </button>
            ))}
          </>
        )}
      </div>
    </div>
  );
}
