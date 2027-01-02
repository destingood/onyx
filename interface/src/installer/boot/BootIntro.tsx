import { motion } from "framer-motion";
import { SkipForward, Volume2, VolumeX } from "lucide-react";
import { type CSSProperties, useEffect } from "react";
import { OnyxMark, OnyxWordmark } from "@/components/brand/OnyxMascotLogo";
import { tinte } from "@/components/mascot/son";
import type { BootId } from "@/installer/releasePack/releasePackSchema";
import { t } from "@/lib/langue";
import { useDropStore } from "@/store/dropStore";
import { BOOTS } from "./bootMovies";

const sortie = [0.16, 1, 0.3, 1] as const;
const centre = "absolute top-1/2 left-1/2";

/** Chaque animation ne bouge que `transform` et `opacity` : rien n'est repeint, rien n'est téléchargé. */
function Effet({ id, duree }: { id: BootId; duree: number }) {
  switch (id) {
    case "overclock-pulse":
      return [0, 1, 2].map((i) => (
        <motion.span key={i} className={`${centre} -mt-40 -ml-40 size-80 rounded-full border-2 border-accent`} initial={{ scale: 0.3, opacity: 0 }} animate={{ scale: 2.6, opacity: [0, 0.8, 0] }} transition={{ duration: duree * 0.6, delay: i * duree * 0.16, ease: "easeOut" }} />
      ));
    case "night-shift":
      return (
        <>
          <motion.span className={`${centre} -mt-52 -ml-52 size-104 rounded-full bg-accent/15`} initial={{ y: 260, opacity: 0 }} animate={{ y: 0, opacity: 1 }} transition={{ duration: duree * 0.7, ease: sortie }} />
          <motion.span className={`${centre} mt-36 -ml-[40vw] h-px w-[80vw] bg-accent`} initial={{ scaleX: 0 }} animate={{ scaleX: 1 }} transition={{ duration: duree * 0.55, ease: sortie }} />
        </>
      );
    case "veteran-gold":
      return (
        <motion.span className={`${centre} size-0`} initial={{ rotate: -30 }} animate={{ rotate: 15 }} transition={{ duration: duree, ease: sortie }}>
          {Array.from({ length: 12 }, (_, i) => (
            <span key={i} className="absolute" style={{ transform: `rotate(${i * 30}deg)` }}>
              <motion.span className="absolute -ml-0.5 h-40 w-1 origin-top bg-accent" initial={{ y: 120, scaleY: 0, opacity: 0 }} animate={{ y: 150, scaleY: 1, opacity: [0, 0.9, 0.25] }} transition={{ duration: duree * 0.7, delay: i * 0.03, ease: sortie }} />
            </span>
          ))}
        </motion.span>
      );
    case "aim-ace":
      return [0, 90, 180, 270].map((a) => (
        <span key={a} className={`${centre} size-0`} style={{ transform: `rotate(${a}deg)` }}>
          <motion.span className="absolute -ml-0.5 h-16 w-1 bg-accent" initial={{ y: 420, opacity: 0 }} animate={{ y: 130, opacity: 1 }} transition={{ duration: duree * 0.35, ease: sortie }} />
        </span>
      ));
    default:
      return (
        <>
          <motion.span className={`${centre} -mt-44 -ml-44 size-88 rotate-45 border border-accent/60`} initial={{ scale: 0.5, opacity: 0 }} animate={{ scale: 1, opacity: 1 }} transition={{ duration: duree * 0.6, ease: sortie }} />
          <motion.span className={`${centre} mt-40 -ml-40 h-0.5 w-80 bg-accent`} initial={{ scaleX: 0 }} animate={{ scaleX: 1 }} transition={{ duration: duree * 0.5, delay: duree * 0.25, ease: sortie }} />
        </>
      );
  }
}

/** Deux secondes au plus. Un clic, Espace ou Échap la passe ; muette tant que le joueur n'a pas activé le son. */
export function BootIntro({ id, onDone }: { id: BootId; onDone: () => void }) {
  const { sound, set } = useDropStore();
  const film = BOOTS.find((b) => b.id === id) ?? BOOTS[0]!;
  const duree = film.ms / 1000;

  useEffect(() => {
    const fin = setTimeout(onDone, film.ms);
    const clavier = (e: KeyboardEvent) => {
      if (e.key !== "Escape" && e.key !== " ") return;
      e.preventDefault();
      onDone();
    };
    window.addEventListener("keydown", clavier);
    return () => {
      clearTimeout(fin);
      window.removeEventListener("keydown", clavier);
    };
  }, [film.ms, onDone]);
  useEffect(() => {
    if (useDropStore.getState().sound) tinte();
  }, []);

  const bouton = "flex h-9 items-center gap-2 rounded-full border border-texte/15 bg-carte px-4 text-xs font-semibold text-texte hover:border-accent/50";
  return (
    <motion.div
      role="dialog"
      aria-modal="true"
      aria-label={t("Animation de démarrage")}
      data-boot={id}
      onClick={onDone}
      exit={{ opacity: 0 }}
      transition={{ duration: 0.2 }}
      style={{ "--color-accent": film.teinte, "--color-accent-vif": film.teinte } as CSSProperties}
      className="fixed inset-0 z-50 cursor-pointer overflow-hidden bg-[#070908] text-texte"
    >
      <div aria-hidden="true" className="absolute inset-0">
        <Effet id={id} duree={duree} />
      </div>
      <motion.div className="absolute inset-0 grid place-content-center justify-items-center gap-6" initial={{ scale: 0.86, opacity: 0 }} animate={{ scale: 1, opacity: 1 }} transition={{ duration: duree * 0.4, delay: duree * 0.12, ease: sortie }}>
        <OnyxMark className="size-28" />
        <OnyxWordmark className="h-8" />
      </motion.div>
      <div className="absolute right-5 bottom-5 flex gap-2" onClick={(e) => e.stopPropagation()}>
        <button type="button" aria-pressed={!sound} onClick={() => set({ sound: !sound })} className={bouton}>
          {sound ? <Volume2 className="size-3.5" aria-hidden="true" /> : <VolumeX className="size-3.5" aria-hidden="true" />}
          {sound ? t("Son activé") : t("Muet")}
        </button>
        <button type="button" onClick={onDone} className={bouton}>
          <SkipForward className="size-3.5" aria-hidden="true" />
          {t("Passer")}
        </button>
      </div>
    </motion.div>
  );
}
